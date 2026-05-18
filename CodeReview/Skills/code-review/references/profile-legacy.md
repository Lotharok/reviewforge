# Profile: Legacy Code

Applies to older codebases with technical debt where full modernization is not feasible.

Inherits **security and bug-related** criteria from `base-csharp.md`. Architecture/style criteria are relaxed.

## Philosophy

Legacy code reviews focus on:
1. **Not making it worse** - Don't add new technical debt
2. **Security** - Still enforced strictly
3. **Stability** - Don't break existing functionality
4. **Incremental improvement** - Boy Scout Rule (leave it better than you found it)

## Still Enforced (BLOCKER)

### All Security Issues
All security criteria from `base-csharp.md` remain blockers:
- SQL injection
- Secrets exposure
- Path traversal
- XSS vulnerabilities

### Critical Bugs
- Deadlocks: `.Result` or `.Wait()` called directly on a Task **without** `Task.Run()` wrapping — BLOCKER in net48 due to SynchronizationContext deadlock risk
- Resource leaks (undisposed `IDisposable`)
- Null reference risks in new code
- Empty catch blocks (in new code)

> **net48 async bridge — WARNING (not blocker):**
> The pattern `Task.Run(async () => { result = await service.MethodAsync(); }).GetAwaiter().GetResult()`
> is the accepted way to call async code from a sync context in .NET Framework (net48) where
> the entire call chain cannot be made async. The `Task.Run()` wrapper escapes the
> SynchronizationContext, preventing the deadlock that bare `.Result` would cause.
> Flag as **WARNING** with a note suggesting full async propagation if/when the caller is refactored,
> but **do not block** the PR.
>
> ```csharp
> // ✅ Accepted in net48 — WARNING only (not blocker)
> FlightResponse responseFlight = null;
> Task.Run(async () =>
> {
>     responseFlight = await service.GetQuoteAsync(searchRequest);
> }).GetAwaiter().GetResult();
>
> // ❌ BLOCKER — bare .Result without Task.Run(), deadlock risk in net48
> var result = service.GetQuoteAsync(searchRequest).Result;
> ```

### Making It Worse
```csharp
// ❌ BLOCKER: Adding more technical debt
// Existing: 3 God classes
// PR adds: 1 more God class with 2000 lines

// ✅ At minimum maintain current state
// Or better: extract one responsibility while touching the file
```

## Relaxed Criteria (IMPROVEMENT instead of BLOCKER)

### Public Setters
```csharp
// In multitenant profile: BLOCKER
// In legacy: IMPROVEMENT (for new entities only)
public class LegacyOrder
{
    public int Id { get; set; }  // OK in legacy
}
```

### Missing Abstractions
```csharp
// In multitenant profile: BLOCKER
// In legacy: IMPROVEMENT
public class OrderService
{
    private readonly SqlConnection _connection; // Concrete dependency OK in legacy
}
```

### Anemic Domain Models
```csharp
// In multitenant profile: Requires justification
// In legacy: Accepted pattern
public class Order
{
    public int Id { get; set; }
    public string Status { get; set; }
    // No behavior - OK in legacy
}
```

## Encouraged Improvements (MINOR)

### Add Tests for Changed Code
```csharp
// When modifying legacy code, add test coverage for the change
// Don't require full coverage of the class

// ❌ MINOR: Changing behavior without test
public void CalculateTotal() { /* modified logic */ }

// ✅ Add targeted test
[Fact]
public void CalculateTotal_WithDiscount_AppliesCorrectly() { }
```

### Extract When Touching
```csharp
// When modifying a large method, extract the part you're changing

// Before: 200-line method, you need to modify lines 150-160
// ✅ Extract lines 140-170 to new testable method
private decimal CalculateDiscount(Order order) { /* your changes here */ }
```

### Add Logging to Modified Code
```csharp
// When touching code, add observability

// ❌ Changed without logging
public void ProcessOrder(Order order)
{
    // modified logic - no visibility
}

// ✅ Add logging
public void ProcessOrder(Order order)
{
    _logger.LogDebug("Processing order {OrderId}", order.Id);
    // modified logic
    _logger.LogInformation("Order {OrderId} processed, total: {Total}", order.Id, total);
}
```

## Anti-Patterns to Watch (IMPROVEMENT)

### Copy-Paste Modifications
```csharp
// ❌ IMPROVEMENT: Copying method to modify
// Existing: ProcessOrderV1()
// Added: ProcessOrderV2() // copy with small changes

// ✅ Modify original or extract common logic
```

### Increasing Complexity
```csharp
// ❌ IMPROVEMENT: Adding more conditions to already complex code
if (a && b && c && d && e && f && NOW_G_TOO) { }

// ✅ Refactor or extract
if (IsValidOrder(order)) { }
```

### Ignoring Existing Patterns
```csharp
// ❌ IMPROVEMENT: New code ignores project conventions
// Project uses: repository pattern
// New code: direct SQL in controller

// ✅ Follow existing patterns even if not ideal
// Use the repository like rest of codebase
```

## Documentation Requirements

### Change Documentation
```csharp
// ❌ MINOR: Undocumented change in legacy code
// Changed behavior with no explanation

// ✅ Comment explaining the change and why
// 2024-06: Changed discount calculation per JIRA-1234
// Previous behavior: flat 10% discount
// New behavior: tiered discount based on order total
```

## Testing Requirements (Relaxed)

| Scenario | Requirement |
|----------|-------------|
| New code added to legacy project | Unit tests recommended |
| Bug fix | Regression test required |
| Modifying existing method | Test the modified behavior |
| Touching untested code | Not required to add full coverage |

### Coverage Thresholds (Legacy)
- No minimum coverage required for existing code
- New code should aim for 80% coverage
- Modified code paths should have tests

## Red Flags (Require Discussion)

These patterns in a legacy PR should trigger a conversation:

1. **Large refactoring without tests** - Risk of regression
2. **Changing shared utilities** - Impact on other consumers
3. **Performance "improvements"** without benchmarks
4. **Removing code** without understanding why it exists
5. **"Cleanup" PRs** that touch many files
