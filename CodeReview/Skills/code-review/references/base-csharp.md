# Base C# Review Criteria

Applies to ALL C# projects regardless of profile.

## Security (BLOCKER)

### SQL Injection
```csharp
// ❌ BLOCKER: String concatenation in SQL
$"SELECT * FROM Users WHERE Id = {userId}"
cmd.CommandText = "SELECT * FROM Users WHERE Name = '" + name + "'";

// ✅ Parameterized queries
"SELECT * FROM Users WHERE Id = @Id"
```

### Secrets Exposure

**Context:** Hardcoded secrets in source code are a security risk. However, secrets in configuration files (`appsettings*.json`, `web.config`) are acceptable ONLY for development/test environments.

```csharp
// ❌ BLOCKER: Hardcoded secrets in source code (.cs files)
var apiKey = "sk-1234567890abcdef";
var connectionString = "Server=prod;Password=secret123";
var jwtSecret = "my-super-secret-key-12345";

// ✅ Configuration/secrets management
_configuration["ApiKey"]
_configuration.GetConnectionString("Default")

// ⚠️ ALLOWED: Secrets in appsettings.json for development/test ONLY
// appsettings.Development.json or appsettings.json (default values)
{
  "ConnectionStrings": {
    "Default": "Server=localhost;Database=DevDb;Integrated Security=true;"
  },
  "Email": {
    "ApiKey": ""  // Empty or test value, NEVER production
  }
}

// ❌ BLOCKER: Production secrets in appsettings.json
{
  "ConnectionStrings": {
    "Default": "Server=prod-server.company.com;Password=RealProdPassword123;"
  },
  "PaymentGateway": {
    "ApiKey": "sk_live_51H..."  // Real production API key
  }
}
```

**Rules by File Type:**
| File | Secrets Allowed |
|------|-----------------|
| `.cs` (source code) | ❌ NEVER - use configuration |
| `appsettings.json` | ⚠️ Empty values or development/test only |
| `appsettings.Development.json` | ⚠️ Development secrets allowed |
| `appsettings.Production.json` | ❌ NEVER - use Key Vault / environment variables |
| `web.config` (IIS) | ⚠️ Development/test only, not production |
| `appsettings*.local.json` | ⚠️ Development only (should be in .gitignore) |

**For production, use:**
- Azure Key Vault
- AWS Secrets Manager
- Environment variables
- User Secrets (development only - do not commit)

### Path Traversal
```csharp
// ❌ BLOCKER: Unvalidated path input
var path = Path.Combine(basePath, userInput);
File.ReadAllText(userInput);

// ✅ Validate and sanitize
Path.GetFullPath(path).StartsWith(allowedBasePath)
```

## Async/Await (BLOCKER)

### Deadlocks
```csharp
// ❌ BLOCKER: .Result or .Wait() on async code
var result = SomeAsyncMethod().Result;
SomeAsyncMethod().Wait();
task.GetAwaiter().GetResult(); // in non-console apps

// ✅ Async all the way
var result = await SomeAsyncMethod();
```

### Fire and Forget
```csharp
// ❌ BLOCKER: Unawaited async calls (exceptions lost)
SomeAsyncMethod(); // no await
_ = SomeAsyncMethod(); // intentional but dangerous

// ✅ Proper handling
await SomeAsyncMethod();
// or with explicit error handling for background work
_ = Task.Run(async () => { try { await X(); } catch { _logger.LogError(...); } });
```

### Async Void
```csharp
// ❌ BLOCKER: async void (except event handlers)
public async void ProcessData() { }

// ✅ async Task
public async Task ProcessDataAsync() { }
```

## Null Safety (BLOCKER/IMPROVEMENT)

### NullReferenceException Risks
```csharp
// ❌ BLOCKER: Unguarded null dereference
var name = user.Address.City.Name; // any could be null

// ✅ Null checks or null-conditional
var name = user?.Address?.City?.Name;
if (user?.Address is not null) { }
```

### FirstOrDefault Without Check
```csharp
// ❌ IMPROVEMENT: Assuming result exists
var item = list.FirstOrDefault();
item.DoSomething(); // NullReferenceException if empty

// ✅ Check result
var item = list.FirstOrDefault();
if (item is not null) { item.DoSomething(); }
// or
var item = list.First(); // throws if empty (explicit)
```

## Type Safety / Generics (BLOCKER)

### Invalid Cast Between Closed Generic Types
```csharp
// ❌ BLOCKER: Casting between sibling generic types via (object) — always throws InvalidCastException
// Result<object> and Result<AgencyDto> both inherit from Result, but are siblings (no inheritance between them)
// C# generics are invariant: Result<object> is NOT castable to Result<T>
return (TResponse)(object)Result<object>.Failure(error);
// Also applies to any generic: List<object> → List<int>, Task<object> → Task<string>, etc.

// ✅ Use reflection to invoke the static method on the concrete closed generic type
var failureMethod = typeof(TResponse)
    .GetMethod("Failure", BindingFlags.Public | BindingFlags.Static);
return (TResponse)failureMethod!.Invoke(null, new object[] { error })!;

// ✅ Or use Activator.CreateInstance if the constructor is known
return (TResponse)Activator.CreateInstance(typeof(TResponse), default(T), false, error)!;

// ✅ Or use static abstract interface members (.NET 7+) for compile-time safety
public interface IResult<TSelf> where TSelf : Result
{
    static abstract TSelf CreateFailure(Error error);
}
```

**Detection heuristic:** Look for the pattern `(TGenericParam)(object)SomeGenericType<object>.Method(...)` or `(TGenericParam)(object)new SomeGenericType<object>(...)` in generic classes/methods. This pattern attempts to bypass the type system via boxing/unboxing and will fail at runtime because closed generic types like `Foo<object>` and `Foo<Bar>` are unrelated types — casting between them through `object` does not work. This is especially common in MediatR pipeline behaviors (`IPipelineBehavior<TRequest, TResponse>`) where the behavior needs to construct a `Result<T>` failure without knowing `T` at compile time. The bug can be masked if a wrong generic constraint prevents the code path from being reached (e.g., `where TRequest : Result` instead of `where TResponse : Result`), only to surface when the constraint is corrected.

## Exception Handling (BLOCKER/IMPROVEMENT)

### Empty Catch
```csharp
// ❌ BLOCKER: Swallowing exceptions silently
catch { }
catch (Exception) { }
catch (Exception ex) { } // unused ex

// ✅ At minimum log
catch (Exception ex)
{
    _logger.LogWarning(ex, "Context about what failed");
    // handle or rethrow
}
```

### Catch-All Without Discrimination
```csharp
// ❌ IMPROVEMENT: Catching everything equally
catch (Exception ex) { return null; }

// ✅ Specific handling
catch (HttpRequestException ex) { /* retry logic */ }
catch (ValidationException ex) { /* return bad request */ }
catch (Exception ex) { _logger.LogError(ex, "..."); throw; }
```

### Throwing Inside Finally
```csharp
// ❌ BLOCKER: Can mask original exception
finally { throw new Exception("cleanup failed"); }

// ✅ Log but don't throw
finally { try { Cleanup(); } catch (Exception ex) { _logger.LogWarning(ex, "..."); } }
```

## Resource Management (BLOCKER)

### IDisposable Not Disposed
```csharp
// ❌ BLOCKER: Memory/handle leak
var stream = new FileStream(path, FileMode.Open);
var connection = new SqlConnection(connStr);
connection.Open();
// never disposed

// ✅ using statement
using var stream = new FileStream(path, FileMode.Open);
using var connection = new SqlConnection(connStr);
// or using block
using (var stream = new FileStream(...)) { }
```

### HttpClient Instantiation
```csharp
// ❌ BLOCKER: Socket exhaustion
using var client = new HttpClient(); // in a loop or per-request

// ✅ IHttpClientFactory or singleton
_httpClientFactory.CreateClient("named");
```

## Performance (IMPROVEMENT)

### LINQ in Loops
```csharp
// ❌ IMPROVEMENT: Multiple enumeration
foreach (var x in items)
{
    if (items.Count() > 10) { } // enumerates again
    var y = items.Where(...).First(); // enumerates again
}

// ✅ Materialize once
var itemList = items.ToList();
var count = itemList.Count;
```

### String Concatenation in Loops
```csharp
// ❌ IMPROVEMENT: O(n²) allocations
var result = "";
foreach (var s in strings) { result += s; }

// ✅ StringBuilder
var sb = new StringBuilder();
foreach (var s in strings) { sb.Append(s); }
```

### Boxing in Hot Paths
```csharp
// ❌ IMPROVEMENT: Unnecessary boxing
object boxed = 42; // int boxed
list.Add(myStruct); // if List<object>

// ✅ Use generics
List<int> list = new();
```

## Code Quality (IMPROVEMENT/MINOR)

### Magic Numbers/Strings
```csharp
// ❌ IMPROVEMENT: Unexplained values
if (status == 3) { }
if (role == "adm") { }
Thread.Sleep(30000);

// ✅ Named constants
if (status == OrderStatus.Completed) { }
if (role == Roles.Administrator) { }
await Task.Delay(TimeSpan.FromSeconds(30));
```

### Long Methods
```csharp
// ❌ MINOR: Methods > 50 lines
// Hard to test, understand, maintain

// ✅ Extract methods with clear names
```

### Deep Nesting
```csharp
// ❌ MINOR: > 3 levels of nesting
if (a) { if (b) { if (c) { if (d) { } } } }

// ✅ Early returns, extract methods
if (!a) return;
if (!b) return;
ProcessC();
```

### Unused Code
```csharp
// ❌ MINOR: Dead code
private void NeverCalled() { }
var unused = Calculate(); // never used
// commented-out code blocks

// ✅ Remove it
```

## Project Configuration (IMPROVEMENT)

### Duplicated Properties When Directory.Build.props Exists
```xml
<!-- ❌ IMPROVEMENT: csproj duplicates what's already in Directory.Build.props -->
<!-- If Directory.Build.props defines Authors, Company, StyleCop, etc. -->
<PropertyGroup>
  <Authors>Contoso Ltd</Authors> <!-- Already in props -->
  <Company>Contoso Ltd</Company> <!-- Already in props -->
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors> <!-- Already in props -->
    <DocumentationFile>bin\...\$(AssemblyName).xml</DocumentationFile> <!-- Already in props -->
</PropertyGroup>
<ItemGroup>
    <AdditionalFiles Include="../../stylecop.json" />  <!-- Already in props -->
    <PackageReference Include="StyleCop.Analyzers" />   <!-- Already in props -->
</ItemGroup>

<!-- ✅ Only project-specific properties; everything else inherited -->
<PropertyGroup>
    <PackageId>PT.MyProject</PackageId>
    <TargetFrameworks>netstandard2.0</TargetFrameworks>
</PropertyGroup>
```

**Detection:** When a `Directory.Build.props` file exists in the solution or repo root, check that individual `.csproj` files don't re-declare properties or items already defined there. Common duplicates: `Authors`, `Company`, `Version`, `CodeAnalysisRuleSet`, `TreatWarningsAsErrors`, `NoWarn`, `DocumentationFile`, `StyleCop.Analyzers` PackageReference, `AdditionalFiles` for stylecop.json.

**Exceptions:** A csproj may legitimately override a props value (e.g., `TreatWarningsAsErrors=false` for a legacy project). The override itself is fine; the issue is re-declaring the same value the props already sets.

### Inconsistent Relative Paths for Shared Files
```xml
<!-- ❌ IMPROVEMENT: Relative paths break in CI or when building from different directories -->
<CodeAnalysisRuleSet>..\..\ruleset.ruleset</CodeAnalysisRuleSet>
<AdditionalFiles Include="../../stylecop.json" />

<!-- ✅ Use MSBuildThisFileDirectory for reliable resolution -->
<CodeAnalysisRuleSet>$(MSBuildThisFileDirectory)..\ruleset.ruleset</CodeAnalysisRuleSet>
<AdditionalFiles Include="$(MSBuildThisFileDirectory)..\stylecop.json" />
```

**Detection:** Look for relative paths (`..\..\`, `../../`) in `.csproj` or `.props` files that reference shared resources (ruleset, stylecop.json, etc.). These should use `$(MSBuildThisFileDirectory)` to ensure correct resolution regardless of build working directory.

## Naming Conventions (MINOR)

| Element | Convention | Example |
|---------|------------|---------|
| Class/Record | PascalCase | `UserService` |
| Interface | IPascalCase | `IUserRepository` |
| Method | PascalCase | `GetUserById` |
| Async Method | PascalCaseAsync | `GetUserByIdAsync` |
| Property | PascalCase | `FirstName` |
| Private field | _camelCase | `_userRepository` |
| Parameter | camelCase | `userId` |
| Constant | PascalCase | `MaxRetryCount` |
| Local variable | camelCase | `currentUser` |

## Documentation (MINOR)

### Public APIs Should Have XML Docs
```csharp
// ❌ MINOR: Public method without documentation
public Result<User> GetUser(int id) { }

// ✅ XML documentation
/// <summary>
/// Retrieves a user by their unique identifier.
/// </summary>
/// <param name="id">The user's unique identifier.</param>
/// <returns>Result containing the user or error.</returns>
public Result<User> GetUser(int id) { }
```
