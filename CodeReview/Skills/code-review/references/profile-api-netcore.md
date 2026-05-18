# Profile: .NET Core API

Applies to standalone API projects without full Clean Architecture layers.

Inherits all criteria from `base-csharp.md`.

## API Design (BLOCKER/IMPROVEMENT)

### Missing Input Validation
```csharp
// ❌ BLOCKER: No validation on API input
[HttpPost]
public IActionResult Create(CreateUserRequest request)
{
    _service.Create(request); // trusting input blindly
}

// ✅ Validate input
[HttpPost]
public IActionResult Create(CreateUserRequest request)
{
    if (!ModelState.IsValid) return BadRequest(ModelState);
    // or FluentValidation
    var result = _validator.Validate(request);
    if (!result.IsValid) return BadRequest(result.Errors);
}
```

### Exposing Internal Errors
```csharp
// ❌ BLOCKER: Stack trace in production response
catch (Exception ex)
{
    return StatusCode(500, ex.ToString());
}

// ✅ Generic error with correlation ID
catch (Exception ex)
{
    var errorId = Guid.NewGuid();
    _logger.LogError(ex, "Error {ErrorId}", errorId);
    return StatusCode(500, new { ErrorId = errorId, Message = "Internal error" });
}
```

### Missing Authentication/Authorization
```csharp
// ❌ BLOCKER: Sensitive endpoint without protection
[HttpDelete("{id}")]
public IActionResult Delete(int id) { }

// ✅ Explicit authorization
[HttpDelete("{id}")]
[Authorize(Policy = "AdminOnly")]
public IActionResult Delete(int id) { }
```

### Inconsistent Response Types
```csharp
// ❌ IMPROVEMENT: Mixed return types
[HttpGet("{id}")]
public IActionResult Get(int id)
{
    var user = _repo.Get(id);
    if (user == null) return NotFound(); // no body
    return Ok(user); // has body
}

// ✅ Consistent response structure
[HttpGet("{id}")]
[ProducesResponseType<User>(200)]
[ProducesResponseType<ProblemDetails>(404)]
public IActionResult Get(int id)
{
    var user = _repo.Get(id);
    if (user == null) 
        return NotFound(new ProblemDetails { Title = "User not found" });
    return Ok(user);
}
```

## MediatR Pipeline Behaviors (BLOCKER/IMPROVEMENT)

### ValidationBehavior: Wrong Generic Constraint
```csharp
// ❌ BLOCKER: Constraint on TRequest instead of TResponse — validators will never execute
// Queries (GetUserByIdQuery) do NOT inherit from Result, so MediatR skips this behavior entirely
public sealed class ValidationBehavior<TRequest, TResponse>(...)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : Result   // ← Wrong: queries don't inherit from Result

// ✅ Constraint on TResponse — Result<T> inherits from Result
public sealed class ValidationBehavior<TRequest, TResponse>(...)
    : IPipelineBehavior<TRequest, TResponse>
    where TResponse : Result  // ← Correct: Result<AgencyDto> inherits from Result
```

### ValidationBehavior: Invalid Result Construction on Failure
```csharp
// ❌ BLOCKER: Constructing Result<object> and casting to Result<T> — throws InvalidCastException
// This bug is often masked by a wrong constraint (see above) that prevents validators from running
if (failures.Count != 0)
{
    return (TResponse)(object)Result<object>.Failure(error);
    // Result<object> is NOT castable to Result<AgencyDto> (invariant generics)
}

// ✅ Use reflection to invoke Failure() on the concrete TResponse type
if (failures.Count != 0)
{
    var failureMethod = typeof(TResponse)
        .GetMethod("Failure", BindingFlags.Public | BindingFlags.Static);
    return (TResponse)failureMethod!.Invoke(null, new object[] { error })!;
}
```

**Why this matters:** These two bugs can compound — a wrong constraint masks an invalid cast. When the constraint is fixed, the cast bug surfaces. Always verify BOTH: (1) the constraint targets `TResponse`, and (2) the failure result is constructed for the concrete `TResponse` type, not via `Result<object>`.

## REST Conventions (IMPROVEMENT)

### Wrong HTTP Verbs
```csharp
// ❌ IMPROVEMENT: POST for read operation
[HttpPost("users/search")]
public IActionResult SearchUsers(SearchRequest request) { }

// ✅ GET with query parameters for searches
[HttpGet("users")]
public IActionResult SearchUsers([FromQuery] SearchRequest request) { }

// Note: POST is acceptable for complex searches that exceed URL length limits
```

### Non-Standard Status Codes
```csharp
// ❌ IMPROVEMENT: Wrong status codes
return Ok(null);           // Should be 204 NoContent
return Ok("Created");      // Should be 201 Created
return BadRequest();       // For auth failures (should be 401/403)

// ✅ Appropriate status codes
return NoContent();
return CreatedAtAction(nameof(Get), new { id }, created);
return Unauthorized();
```

### Missing Versioning
```csharp
// ❌ IMPROVEMENT: No version in API (breaking changes affect all clients)
[Route("api/users")]

// ✅ Version in route
[Route("api/v1/users")]
[ApiVersion("1.0")]
```

## Performance (BLOCKER/IMPROVEMENT)

### N+1 Queries
```csharp
// ❌ BLOCKER: Loading related data in loop
var orders = await _orderRepo.GetAllAsync();
foreach (var order in orders)
{
    order.Customer = await _customerRepo.GetByIdAsync(order.CustomerId); // N queries
}

// ✅ Eager load or batch
var orders = await _orderRepo.GetAllWithCustomersAsync(); // Single query with JOIN
```

### Missing Pagination
```csharp
// ❌ BLOCKER: Returning unbounded results
[HttpGet]
public IActionResult GetAll() => Ok(_repo.GetAll()); // Could be millions

// ✅ Paginated by default
[HttpGet]
public IActionResult GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
{
    pageSize = Math.Min(pageSize, 100); // Cap maximum
    return Ok(_repo.GetPaged(page, pageSize));
}
```

### Sync Over Async
```csharp
// ❌ BLOCKER: Blocking thread in async context
[HttpGet("{id}")]
public IActionResult Get(int id)
{
    var result = _service.GetAsync(id).Result; // Deadlock risk
}

// ✅ Async all the way
[HttpGet("{id}")]
public async Task<IActionResult> GetAsync(int id)
{
    var result = await _service.GetAsync(id);
}
```

## Security (BLOCKER)

### Missing CORS Configuration
```csharp
// ❌ BLOCKER: Allow all origins in production
builder.Services.AddCors(options =>
    options.AddPolicy("AllowAll", p => p.AllowAnyOrigin()));

// ✅ Explicit origins
builder.Services.AddCors(options =>
    options.AddPolicy("Production", p => 
        p.WithOrigins("https://app.example.com")));
```

### Sensitive Data in Logs
```csharp
// ❌ BLOCKER: Logging PII/secrets
_logger.LogInformation("User login: {Email} {Password}", email, password);

// ✅ Mask sensitive data
_logger.LogInformation("User login: {UserId}", user.Id);
```

### Missing Rate Limiting
```csharp
// ❌ IMPROVEMENT: No rate limiting on public endpoint
[HttpPost("login")]
[AllowAnonymous]
public IActionResult Login(LoginRequest request) { }

// ✅ Rate limit sensitive endpoints
[HttpPost("login")]
[AllowAnonymous]
[EnableRateLimiting("login")]
public IActionResult Login(LoginRequest request) { }
```

## Documentation (IMPROVEMENT)

### Missing OpenAPI Attributes
```csharp
// ❌ IMPROVEMENT: Undocumented endpoint
[HttpPost]
public IActionResult Create(CreateRequest request) { }

// ✅ Documented for Swagger
/// <summary>
/// Creates a new resource.
/// </summary>
[HttpPost]
[ProducesResponseType<ResourceResponse>(201)]
[ProducesResponseType<ProblemDetails>(400)]
[ProducesResponseType<ProblemDetails>(409)]
public IActionResult Create(CreateRequest request) { }
```

## Testing Requirements

| Endpoint Type | Integration Test Required |
|---------------|---------------------------|
| Public endpoints | Yes |
| Authenticated endpoints | Yes |
| Admin endpoints | Yes |
| Health checks | No |
