# Base: Convenciones de Configuración (appsettings + Options Pattern)

Aplica a TODOS los proyectos C# que usen `appsettings.json` y el Options Pattern de ASP.NET Core.

---

## Taxonomía de Secciones en appsettings.json

Las secciones se organizan en tres categorías:

| Categoría | Propósito | Ejemplos |
|-----------|-----------|----------|
| **Infraestructura** | Cómo se conecta y opera la app | `ConnectionStrings`, `Redis`, `Cache`, `Serilog`, `Observability` |
| **Cross-cutting** | Comportamiento transversal del framework | `Security`, `Cors`, `Identity`, `Localization`, `Compression` |
| **Funcionalidad** | Configuración de negocio por feature | `Checkout`, `Reservation`, `Search`, `Widget` |

---

## Estructura de Sección (BLOCKER)

### Sección Top-Level por Funcionalidad

```json
// ❌ BLOCKER: Secciones anidadas dentro de otras secciones funcionales
{
  "Flights": {
    "Checkout": { "HashKey": "..." },
    "Reservation": { "Uri": "..." }
  }
}

// ❌ BLOCKER: Nombres que mezclan tecnología con funcionalidad
{
  "HttpReservationConfiguration": { "Uri": "...", "TimeoutSeconds": 60 }
}

// ✅ CORRECTO: Sección top-level por funcionalidad
{
  "Checkout": { "HashKey": "..." },
  "Reservation": { "Uri": "...", "TimeoutSeconds": 60 }
}
```

**Regla:** Cada funcionalidad tiene su propia sección de primer nivel. No anidar features dentro de otras features.

### Consistencia de Nombres

```json
// ❌ BLOCKER: Nombre de sección no coincide con Options class
// Sección: "HttpReservationConfiguration"
// Clase: ReservationOptions { SectionName = "Reservation"; }

// ❌ BLOCKER: Nombre incluye sufijo "Options" o "Configuration" o "Settings"
{
  "ReservationOptions": { },
  "CheckoutSettings": { },
  "CacheConfiguration": { }
}

// ✅ CORRECTO: Nombre limpio = nombre de la clase sin sufijo
{
  "Reservation": { },
  "Checkout": { },
  "Cache": { }
}
```

**Regla:** `SectionName` = nombre del concepto en PascalCase. La clase se llama `{Concepto}Options`, la sección se llama `{Concepto}`.

---

## Clase Options (BLOCKER/IMPROVEMENT)

### SectionName Obligatorio

```csharp
// ❌ BLOCKER: Options sin SectionName
public class ReservationOptions
{
    public string Uri { get; set; } = string.Empty;
}

// ✅ CORRECTO: SectionName como constante
public class ReservationOptions
{
    public const string SectionName = "Reservation";

    public string Uri { get; set; } = string.Empty;
}
```

### Valores Default Obligatorios

```csharp
// ❌ BLOCKER: Propiedades sin default (NullReferenceException si falta en appsettings)
public class CheckoutOptions
{
    public string HashKey { get; set; }
    public string UrlCheckoutStepthree { get; set; }
    public int TimeoutSeconds { get; set; }
}

// ✅ CORRECTO: Valores default seguros (fail-safe)
public class CheckoutOptions
{
    public const string SectionName = "Checkout";

    public string HashKey { get; set; } = string.Empty;
    public string? UrlCheckoutStepthree { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 60;
}
```

**Regla:** Toda propiedad de tipo referencia debe tener default (`string.Empty`, `new()`, `Array.Empty<T>()`). Tipos valor tienen default implícito pero se recomienda hacerlo explícito cuando el default de 0/false no es útil.

### Mapeo 1:1 Sección-Clase

```csharp
// ❌ BLOCKER: Una clase Options que mapea a múltiples secciones
public class AppConfig
{
    // Mezcla Redis + Cache + Security = God Options
    public string RedisHost { get; set; } = string.Empty;
    public int CacheMinutes { get; set; } = 60;
    public string CspPolicy { get; set; } = string.Empty;
}

// ✅ CORRECTO: Una clase por sección
public class RedisOptions
{
    public const string SectionName = "Redis";
    public RedisInstanceOptions Session { get; set; } = new();
    public RedisInstanceOptions Cache { get; set; } = new();
}

public class SecurityOptions
{
    public const string SectionName = "Security";
    public string ContentSecurityPolicy { get; set; } = "...";
}
```

### Sin Lógica en Options

```csharp
// ❌ IMPROVEMENT: Lógica de negocio en Options class
public class CacheOptions
{
    public const string SectionName = "Cache";
    public int ExpirationMinutes { get; set; } = 60;

    public TimeSpan GetExpiration() => TimeSpan.FromMinutes(ExpirationMinutes);
    public bool IsExpired(DateTime created) => DateTime.UtcNow - created > GetExpiration();
}

// ✅ CORRECTO: Solo POCO, sin métodos de negocio
public class CacheOptions
{
    public const string SectionName = "Cache";
    public int ExpirationMinutes { get; set; } = 60;
}
```

**Regla:** Las clases Options son POCOs puros. Lógica derivada pertenece al servicio que consume la configuración.

---

## Ubicación de Archivos (IMPROVEMENT)

### Options Compartidas

```
// ❌ IMPROVEMENT: Options compartida en proyecto de producto
Flights.Application/Options/CdnOptions.cs    ← Usada por Hotels y Home también

// ✅ CORRECTO: Options compartida en Shared.Abstractions
Shared.Abstractions/Options/CdnOptions.cs
Shared.Abstractions/Options/ServiceInfoOptions.cs
Shared.Abstractions/Options/ObservabilityOptions.cs
```

### Options Específicas de Producto

```
// ❌ IMPROVEMENT: Options de producto en Shared
Shared.Abstractions/Options/FlightReservationOptions.cs  ← Solo la usa Flights

// ✅ CORRECTO: Options de producto en su Application layer
Flights.Application/Options/ReservationOptions.cs
Hotels.Application/Options/HotelApiOptions.cs
```

### Tabla de Ubicación

| Tipo | Ubicación | Ejemplo |
|------|-----------|---------|
| Infraestructura compartida | `Shared.{Infra}.Infrastructure/Options/` | `RedisOptions`, `RedisInstanceOptions` |
| Cross-cutting compartido | `Shared.Abstractions/Options/` o `Shared.Web/Options/` | `CdnOptions`, `SecurityOptions`, `CorsOptions` |
| Funcionalidad compartida | `Shared.Abstractions/Options/` | `CheckoutOptions`, `ObservabilityOptions` |
| Funcionalidad de producto | `{Producto}.Application/Options/` | `ReservationOptions`, `HotelApiOptions` |
| Configuración web-only | `Shared.Web/Options/` | `CompressionOptions`, `StaticFilesOptions` |

---

## Binding y Registro DI (BLOCKER/IMPROVEMENT)

### Binding Correcto

```csharp
// ❌ BLOCKER: Hardcoded section name (desincronizado de SectionName)
services.Configure<SecurityOptions>(configuration.GetSection("SecurityConfig"));

// ❌ IMPROVEMENT: GetSection sin usar SectionName constant
services.Configure<SecurityOptions>(configuration.GetSection("Security"));

// ✅ CORRECTO: Usar SectionName constant
services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.SectionName));

// ✅ CORRECTO: Bind manual cuando se necesita el valor en startup
var options = configuration.GetSection(CompressionOptions.SectionName)
    .Get<CompressionOptions>() ?? new CompressionOptions();
```

### Elegir el Tipo de Inyección Correcto

```csharp
// ❌ IMPROVEMENT: IOptions<T> cuando la config puede cambiar en runtime
public class MyService(IOptions<SecurityOptions> options) { }

// ❌ BLOCKER: IOptionsMonitor<T> inyectado en Singleton sin manejo de cambios
public class MySingleton(IOptionsMonitor<SecurityOptions> options)
{
    public void Process() => DoWork(options.CurrentValue); // Race condition
}

// ✅ CORRECTO: Elegir según lifetime
// Singleton que no cambia → IOptions<T>
public class MySingleton(IOptions<CdnOptions> options) { }

// Scoped/Transient que puede cambiar → IOptionsSnapshot<T>
public class MyScopedService(IOptionsSnapshot<SecurityOptions> options) { }

// Singleton que reacciona a cambios → IOptionsMonitor<T> con OnChange
public class MySingleton : IDisposable
{
    private readonly IDisposable? _changeListener;
    private SecurityOptions _current;

    public MySingleton(IOptionsMonitor<SecurityOptions> monitor)
    {
        _current = monitor.CurrentValue;
        _changeListener = monitor.OnChange(updated => _current = updated);
    }

    public void Dispose() => _changeListener?.Dispose();
}
```

| Interfaz | Lifetime | Uso |
|----------|----------|-----|
| `IOptions<T>` | Singleton | Config estática, leída una vez al inicio |
| `IOptionsSnapshot<T>` | Scoped | Config que se re-evalúa por request |
| `IOptionsMonitor<T>` | Singleton | Config que notifica cambios en runtime |

---

## Fuente de Configuración: appsettings vs DB (BLOCKER)

### No Mezclar Fuentes en una Misma Clase

```csharp
// ❌ BLOCKER: Una Options class que mezcla appsettings y DB
public class PaymentOptions
{
    // Viene de appsettings.json
    public string GatewayUrl { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 30;

    // Viene de DB (HierarchicalOptionsSnapshot)
    public string MerchantId { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

// ✅ CORRECTO: Separar por fuente
// appsettings.json → IOptions<PaymentGatewayOptions>
public class PaymentGatewayOptions
{
    public const string SectionName = "PaymentGateway";
    public string GatewayUrl { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 30;
}

// DB (multi-tenant) → IOptionsSnapshot<PaymentTenantOptions> via HierarchicalOptionsSnapshot
public class PaymentTenantOptions
{
    public string MerchantId { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}
```

### Matriz de Decisión

| Criterio | appsettings | DB (Hierarchical) |
|----------|:-----------:|:------------------:|
| Cambia por **ambiente** (dev/staging/prod) | X | |
| Cambia por **tenant/agencia** | | X |
| Requiere **deploy** para cambiar | X | |
| Cambia en **runtime** sin restart | | X |
| **Infraestructura** (URLs, timeouts, keys) | X | |
| **Reglas de negocio** (comisiones, BINs, MSI) | | X |

---

## Seguridad en Configuración (BLOCKER)

### Secrets en appsettings.json

```json
// ❌ BLOCKER: Secrets en appsettings.json (committeados en git)
{
  "PaymentGateway": {
    "ApiKey": "sk_live_51H...",
    "ApiSecret": "whsec_..."
  },
  "ActiveDirectory": {
    "AdminPassword": "!j&fRzCbsy#9k*sn"
  }
}

// ✅ CORRECTO: Secrets en variables de entorno, User Secrets, o vault
{
  "PaymentGateway": {
    "ApiKey": "",
    "ApiSecret": ""
  }
}
// Valor real via: Environment variables, Azure Key Vault, AWS Secrets Manager, User Secrets (dev)
```

**Regla:** `appsettings.json` NUNCA debe contener passwords, API keys, tokens, o connection strings de producción. Solo valores por defecto vacíos o de desarrollo.

### Connection Strings

```json
// ❌ BLOCKER: Connection string de producción en appsettings.json
{
  "ConnectionStrings": {
    "Default": "Server=prod-db.company.com;Password=RealProdPassword123;"
  }
}

// ✅ CORRECTO: Solo dev/local, producción via environment
{
  "ConnectionStrings": {
    "Default": "Server=localhost;Database=Dev;Integrated Security=true;"
  }
}
```

---

## Feature Flags (IMPROVEMENT)

### Sección Dedicada para Toggles

```json
// ❌ IMPROVEMENT: Feature flags dispersos en secciones funcionales
{
  "Checkout": {
    "EnableB2BPaymentOptions": true,
    "EnableInstallments": false,
    "HashKey": "...",
    "TimeoutSeconds": 60
  }
}

// ✅ CORRECTO: Separar toggles de configuración
{
  "FeatureFlags": {
    "Checkout": {
      "EnableB2BPaymentOptions": true,
      "EnableInstallments": false
    },
    "Search": {
      "EnableFlexDates": true
    }
  },
  "Checkout": {
    "HashKey": "...",
    "TimeoutSeconds": 60
  }
}
```

**Regla:** Separar **qué está habilitado** (`FeatureFlags`) de **cómo está configurado** (sección funcional). Feature flags son binarios (on/off), configuración es paramétrica.

---

## Consistencia entre Proyectos (IMPROVEMENT)

### Secciones Compartidas Idénticas

```json
// ❌ IMPROVEMENT: Misma sección con estructura diferente entre productos
// Flights/appsettings.json
{ "Cache": { "L1": { "Enabled": true, "ExpirationMinutes": 60 } } }

// Hotels/appsettings.json
{ "Cache": { "Enabled": true, "DefaultExpiration": 60 } }  // Diferente forma

// ✅ CORRECTO: Misma estructura porque comparten la misma Options class
// Flights/appsettings.json
{ "Cache": { "L1": { "Enabled": true, "DefaultAbsoluteExpirationMinutes": 60 } } }

// Hotels/appsettings.json
{ "Cache": { "L1": { "Enabled": true, "DefaultAbsoluteExpirationMinutes": 60 } } }
```

**Regla:** Si dos productos comparten la misma clase `*Options`, las secciones JSON deben tener la misma estructura. Solo los valores cambian.

### Sub-secciones para Agrupación Interna

```json
// ❌ IMPROVEMENT: Propiedades planas cuando hay agrupación lógica
{
  "Identity": {
    "CookieName": ".af-ctx",
    "LoginPath": "/account/login",
    "MaxFailedAttempts": 5,
    "LockoutMinutes": 15,
    "RequireDigit": true
  }
}

// ✅ CORRECTO: Sub-secciones con agrupación semántica
{
  "Identity": {
    "Cookie": {
      "Name": ".af-ctx",
      "LoginPath": "/account/login"
    },
    "Lockout": {
      "MaxFailedAttempts": 5,
      "LockoutMinutes": 15
    },
    "Password": {
      "RequireDigit": true
    }
  }
}
```

**Regla:** Agrupar en sub-objetos cuando hay > 3 propiedades relacionadas. Cada sub-objeto mapea a una sub-clase o clase Options anidada.

---

## Patrones de Nombrado

### Propiedades en appsettings.json

| Tipo | Convención | Ejemplo |
|------|------------|---------|
| Booleano | `Enable{Feature}` o `Is{Condition}` | `"Enabled": true`, `"EnableHsts": true` |
| Duración | `{Concepto}{Unidad}` | `"TimeoutSeconds": 60`, `"ExpireHours": 24` |
| URL | `{Concepto}Url` o `BaseUrl` | `"BaseUrl": "https://..."`, `"GatewayUrl": "..."` |
| Conteo/Límite | `Max{Concepto}` o `{Concepto}Limit` | `"MaxRetries": 3`, `"PermitLimit": 5` |
| Colección | Plural | `"AllowedOrigins": [...]`, `"SupportedCultures": [...]` |
| Nombre/ID | `{Concepto}Name` o `{Concepto}Id` | `"PolicyName": "Default"`, `"TerminalId": "..."` |

### Clases Options

| Tipo | Convención | Ejemplo |
|------|------------|---------|
| Clase principal | `{Concepto}Options` | `SecurityOptions`, `RedisOptions` |
| Sub-clase (nesting) | `{SubConcepto}Options` | `RedisInstanceOptions`, `RateLimitPolicyOptions` |
| SectionName | PascalCase, sin sufijo | `"Security"`, `"Redis"`, `"Cache"` |

---

## Checklist de Revisión

### appsettings.json

- [ ] Secciones de funcionalidad en top-level (no anidadas bajo producto)
- [ ] Nombre de sección = `SectionName` de la clase Options correspondiente
- [ ] Sin sufijo "Options", "Configuration", "Settings" en nombre de sección
- [ ] Sin secrets (passwords, API keys, tokens) en el archivo
- [ ] Connection strings son de desarrollo/test, no producción
- [ ] Feature flags en sección `FeatureFlags` separada (si aplica)
- [ ] Estructura idéntica entre productos para secciones compartidas
- [ ] Sub-objetos para agrupaciones de > 3 propiedades relacionadas

### Clase Options

- [ ] `const string SectionName` definido
- [ ] Nombre: `{Concepto}Options` (PascalCase, sufijo Options)
- [ ] Todas las propiedades con valores default seguros
- [ ] Sin lógica ni métodos de negocio (solo POCO)
- [ ] Mapeo 1:1 con sección JSON
- [ ] No mezcla fuentes (appsettings vs DB) en misma clase
- [ ] XML doc comments en propiedades públicas (CS1591)
- [ ] `[Required]` en propiedades obligatorias (validación de startup)

### Registro DI

- [ ] Usa `SectionName` constant en `GetSection()` (no strings mágicos)
- [ ] `IOptions<T>` para config estática / Singleton
- [ ] `IOptionsSnapshot<T>` para config scoped que puede cambiar
- [ ] `IOptionsMonitor<T>` para Singletons que reaccionan a cambios
- [ ] Binding con `?? new()` como fallback cuando se usa `.Get<T>()`

### Ubicación

- [ ] Options compartida (multi-producto) → `Shared.Abstractions/Options/` o `Shared.Web/Options/`
- [ ] Options de infraestructura → `Shared.{Infra}.Infrastructure/Options/`
- [ ] Options de producto → `{Producto}.Application/Options/`

---

## Decisión Rápida

```
¿NUEVA SECCIÓN EN appsettings.json?
    ├── ¿Tiene secrets? → SÍ = ❌ RECHAZAR (usar vault/env vars)
    │
    ├── ¿Nombre tiene sufijo Options/Config/Settings? → SÍ = ❌ RENOMBRAR
    │
    ├── ¿Existe clase Options con SectionName? → NO = ❌ CREAR ANTES
    │
    ├── ¿Cambia por tenant? → SÍ = NO va en appsettings → Va a DB (Hierarchical)
    │
    └── ¿Es feature flag (on/off)? → SÍ = Mover a sección FeatureFlags

¿NUEVA CLASE OPTIONS?
    ├── ¿Tiene SectionName? → NO = ❌ RECHAZAR
    │
    ├── ¿Tiene defaults en todas las props? → NO = ❌ RECHAZAR
    │
    ├── ¿Mezcla appsettings + DB? → SÍ = ❌ SEPARAR en dos clases
    │
    ├── ¿Es compartida entre productos? → SÍ = Shared.Abstractions/Options/
    │                                      NO = {Producto}.Application/Options/
    │
    └── ¿Tiene lógica/métodos? → SÍ = ❌ MOVER lógica al servicio consumidor
```
