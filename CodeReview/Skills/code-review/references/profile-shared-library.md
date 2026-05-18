# Profile: Shared Library

Applies to `.Core`, `.Shared`, `.Common` projects consumed by multiple applications.

Inherits all criteria from `base-csharp.md`.

## Compatibility (BLOCKER)

### Breaking Changes Without Major Version
```csharp
// ❌ BLOCKER: Breaking change in minor/patch version

// v1.2.0 - Original
public void Process(string input) { }

// v1.3.0 - BREAKING: Removed parameter
public void Process() { }

// v1.3.0 - BREAKING: Changed return type
public int Process(string input) { }

// v1.3.0 - BREAKING: Made method non-virtual
public void Process(string input) { } // was virtual

// ✅ Non-breaking additions
// v1.3.0 - OK: New overload
public void Process(string input) { }
public void Process(string input, CancellationToken ct) { }

// v1.3.0 - OK: Optional parameter
public void Process(string input, bool validate = true) { }
```

### Removing Public Members
```csharp
// ❌ BLOCKER: Removing public API
// Was in v1.x
public class UserHelper
{
    public static string FormatName(string first, string last) { }
}
// Removed in v2.0 without deprecation cycle

// ✅ Deprecation cycle
[Obsolete("Use NameFormatter.Format() instead. Will be removed in v3.0")]
public static string FormatName(string first, string last) => 
    NameFormatter.Format(first, last);
```

### Changing Default Behavior
```csharp
// ❌ BLOCKER: Silent behavior change
// v1.x: returned null on not found
// v2.x: throws exception on not found (silent breaking change)

// ✅ Explicit opt-in for new behavior
public T? Get(string key) { } // Original - returns null
public T GetOrThrow(string key) { } // New - explicit throwing version
```

## Dependencies (BLOCKER/IMPROVEMENT)

### Heavy Dependencies
```csharp
// ❌ BLOCKER: Pulling large frameworks into shared library
<PackageReference Include="Microsoft.AspNetCore.App" />
<PackageReference Include="Microsoft.EntityFrameworkCore" />

// ✅ Minimal dependencies
// Only what's strictly necessary
<PackageReference Include="Microsoft.Extensions.Logging.Abstractions" />
```

### Version Conflicts
```csharp
// ❌ IMPROVEMENT: Pinning to specific version causes conflicts
<PackageReference Include="Newtonsoft.Json" Version="13.0.1" />

// ✅ Version ranges where appropriate
<PackageReference Include="Newtonsoft.Json" Version="[12.0, 14.0)" />
// Or use central package management
```

### Framework-Specific Code Without Abstraction
```csharp
// ❌ IMPROVEMENT: Tight coupling to specific framework
public class CacheHelper
{
    private readonly IMemoryCache _cache; // ASP.NET Core specific
}

// ✅ Abstract interface
public interface ICacheProvider
{
    T? Get<T>(string key);
    void Set<T>(string key, T value, TimeSpan expiration);
}
```

## API Design (BLOCKER/IMPROVEMENT)

### Inconsistent Naming
```csharp
// ❌ IMPROVEMENT: Inconsistent patterns
public void GetUser() { }      // Get
public void FetchOrder() { }   // Fetch
public void RetrieveProduct() { } // Retrieve
public void LoadCustomer() { } // Load

// ✅ Consistent naming across library
public void GetUser() { }
public void GetOrder() { }
public void GetProduct() { }
public void GetCustomer() { }
```

### Missing Nullability Annotations
```csharp
// ❌ IMPROVEMENT: Ambiguous null contract
public User GetUser(string id) { } // Can return null? Throws?

// ✅ Explicit with nullable reference types
#nullable enable
public User? GetUser(string id) { }        // May return null
public User GetUserOrThrow(string id) { }  // Never null, throws
```

### Throwing From Constructor
```csharp
// ❌ IMPROVEMENT: Exception from constructor (hard to handle)
public class ConfigReader
{
    public ConfigReader(string path)
    {
        if (!File.Exists(path)) 
            throw new FileNotFoundException(); // Throws during construction
    }
}

// ✅ Factory method pattern
public class ConfigReader
{
    private ConfigReader(string content) { }
    
    public static Result<ConfigReader> Create(string path)
    {
        if (!File.Exists(path))
            return Result.Failure<ConfigReader>(Errors.FileNotFound);
        return Result.Success(new ConfigReader(File.ReadAllText(path)));
    }
}
```

## Documentation (BLOCKER)

### Missing Public API Documentation
```csharp
// ❌ BLOCKER: Public method without docs (consumers need to guess)
public static string Slugify(string input, SlugifyOptions options) { }

// ✅ Full documentation
/// <summary>
/// Converts a string to URL-friendly slug format.
/// </summary>
/// <param name="input">The string to convert.</param>
/// <param name="options">Slugify configuration options.</param>
/// <returns>URL-safe slug string.</returns>
/// <exception cref="ArgumentNullException">Thrown when input is null.</exception>
/// <example>
/// <code>
/// var slug = StringHelper.Slugify("Hello World!", new SlugifyOptions());
/// // Returns: "hello-world"
/// </code>
/// </example>
public static string Slugify(string input, SlugifyOptions options) { }
```

### Missing README/Usage Examples
```
// ❌ BLOCKER: No documentation on how to use the library
MyLibrary/
├── src/
└── (no README, no examples)

// ✅ Usage documentation
MyLibrary/
├── src/
├── README.md (installation, quick start)
└── docs/
    └── examples.md
```

## Thread Safety (BLOCKER)

### Shared Mutable State
```csharp
// ❌ BLOCKER: Static mutable state without synchronization
public static class Counter
{
    private static int _count = 0;
    public static void Increment() => _count++; // Race condition
}

// ✅ Thread-safe implementation
public static class Counter
{
    private static int _count = 0;
    public static void Increment() => Interlocked.Increment(ref _count);
}
```

### Non-Thread-Safe Collections
```csharp
// ❌ BLOCKER: Dictionary accessed from multiple threads
private static readonly Dictionary<string, object> _cache = new();

// ✅ Concurrent collection
private static readonly ConcurrentDictionary<string, object> _cache = new();
```

## Testing Requirements

| Component | Unit Tests | Documentation |
|-----------|------------|---------------|
| Public methods | Required (100%) | Required |
| Internal helpers | Required (90%) | Optional |
| Breaking changes | Migration guide required | Required |

### Coverage Thresholds (Higher for Shared Code)
- Line coverage: 98%
- Branch coverage: 90%
