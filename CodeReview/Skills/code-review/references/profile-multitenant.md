# Profile: Multitenant Platform (Clean Architecture + DDD Pragmático)

Perfil más estricto. Aplica a proyectos con arquitectura Clean Architecture, DDD, y multi-tenancy.

Hereda todos los criterios de `base-csharp.md`.

---

## Principios No Negociables

| Principio | Descripción | Violación = RECHAZO |
|-----------|-------------|---------------------|
| Regla de Dependencia | Dependencias apuntan hacia adentro | Domain referencia Infrastructure |
| Inmutabilidad de Domain | Domain no conoce tecnologías | HttpClient, EF, Dapper en Domain |
| Tenant Obligatorio | Todo dato está asociado a un tenant | Query sin filtro de tenant |
| Inversión de Control | Depender de abstracciones | Referencias a implementaciones concretas |

---

## Arquitectura de Referencia

```
Presentation ──→ Application ──→ Domain ←── Infrastructure
                                   ↑
                         (SIN dependencias externas)
```

### Dependencias Permitidas

| Desde | Hacia | Permitido |
|-------|-------|-----------|
| Presentation | Application | ✅ Sí |
| Presentation | Domain | ⚠️ Solo vía Application |
| Application | Domain | ✅ Sí |
| Application | Infrastructure | ✅ Vía interfaces (IoC) |
| Domain | Application | ❌ NO |
| Domain | Infrastructure | ❌ NO |
| Infrastructure | Domain | ✅ Implementa interfaces |

---

## Anti-Patrones Bloqueantes (RECHAZO INMEDIATO)

### 1. Domain con Dependencias Externas

```csharp
// ❌ RECHAZO
using System.Data.SqlClient;
using System.Net.Http;
using Dapper;

// En .csproj de Domain NO debe haber PackageReference a:
// EntityFramework, Dapper, HttpClient, SqlClient, Newtonsoft.Json
```

### 2. Modelo Anémico en Domain (Entidades Nuevas)

```csharp
// ❌ RECHAZO - Entidad sin comportamiento
public class Order
{
    public int Id { get; set; }      // Setter público
    public string Status { get; set; }
    // Sin métodos de negocio
}

// ✅ CORRECTO
public class Order
{
    public int Id { get; private set; }
    public OrderStatus Status { get; private set; }
    
    public void Cancel()
    {
        if (Status == OrderStatus.Shipped)
            throw new DomainException("Cannot cancel shipped order");
        Status = OrderStatus.Cancelled;
    }
}
```

### 3. Olvido del Tenant

```csharp
// ❌ RECHAZO - Query sin tenant
"SELECT * FROM hotels"
"SELECT * FROM orders WHERE id = @Id"

// ✅ CORRECTO
"SELECT * FROM hotels WHERE tenant_id = @TenantId"
"SELECT * FROM orders WHERE id = @Id AND tenant_id = @TenantId"
```

### 4. God Class / God Service

Clase con > 15 métodos públicos o > 500 líneas mezclando responsabilidades.

```csharp
// ❌ RECHAZO
public class FlightService  // 2000 líneas, 30 métodos
{
    public void SearchFlights() { }
    public void BookFlight() { }
    public void SendEmail() { }       // ← Responsabilidad separada
    public void GenerateInvoice() { } // ← Responsabilidad separada
}
```

### 5. Dependencia Circular

```csharp
// ❌ RECHAZO
// Project A → Project B → Project A
```

### 6. Repository en Controller

```csharp
// ❌ RECHAZO - Salta Application layer
public class FlightsController
{
    private readonly IFlightRepository _repository;  // ← Debe usar Application Service
}

// ✅ CORRECTO
public class FlightsController
{
    private readonly IFlightSearchService _searchService;
}
```

### 7. Service Locator en ActionFilters

```csharp
// ❌ RECHAZO
public class MyFilter : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var service = context.HttpContext.RequestServices.GetService<IMyService>();
    }
}

// ✅ CORRECTO - TypeFilter con Constructor Injection
[TypeFilter(typeof(MyFilter))]
public sealed class MyFilter : IActionFilter
{
    private readonly IMyService _service;
    public MyFilter(IMyService service) => _service = service;
}
```

### 8. Validación Dispersa

```csharp
// ❌ RECHAZO - Validación duplicada en Controller y Service
public IActionResult Create(Request request)
{
    if (string.IsNullOrEmpty(request.Name)) return BadRequest();  // Duplicado
}

// ✅ CORRECTO - FluentValidation centralizado en Application
public sealed class RequestValidator : AbstractValidator<RequestDto>
{
    public RequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty();
    }
}

// Controller usa inyección directa
public class Controller(IValidator<RequestDto> validator)
{
    public IActionResult Create(RequestDto request)
    {
        var result = validator.Validate(request);
        if (!result.IsValid) return BadRequest(result.Errors);
    }
}
```

### 9. Mezclar Excepciones y Result Pattern

```csharp
// ❌ RECHAZO - Inconsistente
public Result<Order> Process(Input input)
{
    if (input == null) throw new ArgumentNullException();  // Excepción
    if (input.IsInvalid) return Result.Failure(error);    // Result
}

// ✅ CORRECTO - Consistente
public Result<Order> Process(Input input)
{
    if (input == null) return Error.Validation("INPUT_NULL", "Input required");
    if (input.IsInvalid) return Error.Validation("INPUT_INVALID", "...");
    return Result.Success(order);
}
```

**Regla:** Result Pattern para errores esperados/negocio. Excepciones para errores inesperados/programáticos.

---

## Casos de Pragmatismo Aceptados

### 1. DTOs y ViewModels con Setters Públicos

**Justificación:** Binding de MVC y serialización requieren setters públicos.

```csharp
// ✅ ACEPTADO - DTO en Application
public class FlightSearchRequestDto
{
    public string? TripMode { get; set; }
    public string Origin { get; set; } = string.Empty;
}

// ✅ ACEPTADO - ViewModel en Presentation
public class ResultsViewModel
{
    public SearchParams? Params { get; set; }
    public bool IsAgencyLogged { get; set; }
}
```

**Restricción:** NO aplica a entidades de Domain.

### 2. Modelos de Configuración con Setters Públicos

**Justificación:** Options Pattern requiere propiedades seteables.

```csharp
// ✅ ACEPTADO
public class HotelApiOptions
{
    public string BaseUrl { get; set; } = "https://api.example.com";
    public int TimeoutSeconds { get; set; } = 30;
}
```

### 3. DTOs de Integración Legacy con Setters Públicos

**Justificación:** Modelos que son DTOs para APIs externas legacy, no entidades de dominio con comportamiento.

```csharp
// ✅ ACEPTADO - DTO de integración (documentar en PR)
public class ExternalApiRequest
{
    public int Mode { get; set; } = 1;
    public string Param { get; set; } = string.Empty;
}
```

**Nota:** Caso especial que requiere documentación. Nuevas entidades de dominio DEBEN usar setters privados.

### 4. Repositorios In-Memory para Testing

```csharp
// ✅ ACEPTADO - Implementación para desarrollo/testing
public class InMemoryHotelRepository : IHotelRepository
{
    private readonly Dictionary<string, Hotel> _hotels = new();
}
```

---

## Métricas y Umbrales

### Cobertura de Código

| Capa | Líneas | Branches | Notas |
|------|--------|----------|-------|
| Domain | ≥ 90% | ≥ 80% | Obligatorio, lógica pura |
| Application | ≥ 75% | ≥ 65% | Orquestación testeable |
| Infrastructure | ≥ 60% | ≥ 50% | Excluir integraciones externas |
| Presentation | ≥ 50% | ≥ 40% | Via integration tests |

### Límites de Complejidad

| Métrica | Límite |
|---------|--------|
| Métodos por clase | ≤ 15 |
| Líneas por método | ≤ 50 |
| Parámetros por método | ≤ 5 |
| Nesting depth | ≤ 4 |
| Cyclomatic complexity | ≤ 10 |

---

## Checklists por Capa

### Domain Layer

- [ ] Propiedades con setters privados o init-only
- [ ] Validación en constructores y métodos
- [ ] Métodos expresan comportamiento de negocio
- [ ] NO hay using de System.Data, HttpClient, Dapper, etc.
- [ ] Excepciones de dominio específicas
- [ ] Value Objects para conceptos inmutables

### Application Layer

- [ ] Orquesta casos de uso sin lógica de negocio compleja
- [ ] Usa constructor injection
- [ ] Transforma DTOs a entidades
- [ ] NO contiene SQL ni acceso directo a BD
- [ ] Validators de FluentValidation en `Application/Validators/`
- [ ] Servicios que pueden fallar retornan `Result<T>`
- [ ] Errores usan códigos del catálogo `ErrorCodes`

### Infrastructure Layer

- [ ] Implementa interfaces definidas en Domain
- [ ] Usa Typed Clients para HTTP (no HttpClient directo)
- [ ] Incluye resilience policies donde aplica
- [ ] NO contiene lógica de negocio
- [ ] Todas las queries incluyen filtro de tenant

### Presentation Layer

- [ ] Delega lógica a Application Services
- [ ] Usa ModelBinders para transformación de entrada
- [ ] Usa ViewModels (no expone entidades directamente)
- [ ] ActionFilters usan `TypeFilter` + constructor injection
- [ ] TenantContext obtenido via ActionFilter dedicado
- [ ] Validación con FluentValidation (inyección directa)

### Tests

| Cambio | Tests Requeridos |
|--------|------------------|
| Nuevo Validator | ✅ Tests unitarios para cada regla |
| Nuevo Service (Application) | ✅ Tests unitarios con mocks |
| Lógica de Domain | ✅ Tests unitarios |
| Nuevo Controller/Action | ⚠️ Recomendado (integration) |
| Bug fix | ✅ Test que reproduce el bug |

---

## Patrones de Nombrado

| Capa | Tipo | Patrón | Ejemplo |
|------|------|--------|---------|
| Domain | Entidad | Singular, PascalCase | `Hotel`, `Flight` |
| Domain | Interfaz Repo | `I{Entity}Repository` | `IHotelRepository` |
| Application | DTO Request | `{Entity}{Action}RequestDto` | `FlightSearchRequestDto` |
| Application | Service | `{UseCase}Service` | `FlightSearchService` |
| Infrastructure | Repositorio | `{Storage}{Entity}Repository` | `SqlHotelRepository` |
| Infrastructure | Cliente HTTP | `{Api}Client` | `HotelApiClient` |
| Presentation | Controller | `{Entity}Controller` | `FlightsController` |
| Presentation | ViewModel | `{View}ViewModel` | `ResultsViewModel` |

### Estructura de Namespaces

```
{BoundedContext}.{Layer}[.{SubModule}]

Ejemplos:
├── Flights.Domain.Models.Search
├── Flights.Application.Services
├── Flights.Infrastructure.Clients
├── Flights.Presentation.Web.Controllers
├── Shared.Abstractions.Cache
```

---

## Decisión Rápida (< 30 segundos)

```
¿CAMBIA DOMAIN?
    ├── SÍ → ¿using System.Data/HttpClient? → SÍ = ❌ RECHAZAR
    │              │
    │              NO → ¿Setters públicos en entidad? → SÍ → ¿Es DTO legacy documentado?
    │                                                              │
    │                                                    SÍ = ✅   NO = ❌
    │
    └── NO → ¿CAMBIA CONTROLLER?
                  ├── SÍ → ¿Inyecta IRepository directo? → SÍ = ❌ RECHAZAR
                  │              │
                  │              NO → ✅ OK
                  │
                  └── NO → ¿CAMBIA INFRASTRUCTURE?
                                ├── SÍ → ¿Query sin tenant? → SÍ = ❌ RECHAZAR
                                │              │
                                │              NO → ✅ OK
                                │
                                └── NO → ✅ APROBAR
```
