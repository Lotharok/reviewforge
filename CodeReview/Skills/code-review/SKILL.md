---
name: code-review
description: "Automated code review for C# and Vue.js projects. Use when the user wants to review a branch, PR, or code changes against develop or main. Supports multiple project profiles (multitenant, API, shared library, legacy, Vue frontend, Vue library, Vue web component). Generates structured markdown reports with findings categorized by severity."
allowed-tools: Read, Glob, Grep, Bash(git diff*), Bash(git log*), Bash(git status*)
---

# Code Review Skill

## Workflow

1. **Identify the profile** - If user specifies it (e.g., "using profile multitenant"), use that. Otherwise, infer from project structure:
   - `multitenant` - Clean Architecture + DDD platform (strictest)
   - `api-netcore` - .NET Core APIs
   - `shared-library` - Shared/Core C# libraries
   - `legacy` - Legacy code (relaxed criteria)
   - `vue-frontend` - Vue.js 3 applications (microfrontends)
   - `vue-library` - Vue.js 3 shared libraries/packages
   - `vue-webcomponent` - Vue.js 3 Web Components (Custom Elements)

2. **Obtain the diff** - Check for available diff sources in this order:
   - **First:** Check if `diff.patch` file exists in the current working directory (automated reviews)
   - **Otherwise:** Ask user to provide one of:
     - Git diff output: `git diff develop..feature/XXX`
     - Modified files directly
     - File paths to review
     - Branch name (use `git diff` to obtain changes)

3. **Load reference files** - Read from this skill's directory:

   **For C# projects:**
   - ALWAYS read: `./references/base-csharp.md`
   - ALWAYS read: `./references/base-appsettings.md` (if diff touches appsettings*.json or *Options.cs files)
   - Then read the specific profile:
     - `./references/profile-multitenant.md` (for multitenant)
     - `./references/profile-api-netcore.md` (for api-netcore)
     - `./references/profile-shared-library.md` (for shared-library)
     - `./references/profile-legacy.md` (for legacy)

   **For Vue projects:**
   - ALWAYS read: `./references/base-vue.md`
   - Then read the specific profile:
     - `./references/profile-vue-frontend.md` (for vue-frontend)
     - `./references/profile-vue-library.md` (for vue-library)
     - `./references/profile-vue-webcomponent.md` (for vue-webcomponent)

4. **Execute review** - Analyze each changed file against the loaded criteria

5. **Generate report** - Use the template from `./assets/output-template.md`

## Profile Selection Guide

| Indicator                                                  | Profile            |
| ---------------------------------------------------------- | ------------------ |
| Multi-tenant, Clean Architecture layers, DDD patterns      | `multitenant`      |
| Controllers, endpoints, API-only project                   | `api-netcore`      |
| `.Core` or `.Shared` in C# project name, no UI             | `shared-library`   |
| Old patterns, no tests, technical debt                     | `legacy`           |
| `.vue` files in `@apps/`, microfrontends                   | `vue-frontend`     |
| `.vue` files in `packages/`, shared components/composables | `vue-library`      |
| `.ce.vue` files, `defineCustomElement`, `wc-` prefix       | `vue-webcomponent` |

## Reference Files Structure

```
code-review/
├── SKILL.md (this file)
├── assets/
│   └── output-template.md          # Report template
└── references/
    ├── base-csharp.md              # C# base criteria
    ├── base-appsettings.md         # appsettings + Options Pattern conventions
    ├── base-vue.md                 # Vue base criteria
    ├── profile-multitenant.md      # Clean Architecture + DDD
    ├── profile-api-netcore.md      # .NET Core APIs
    ├── profile-shared-library.md   # C# shared libraries
    ├── profile-legacy.md           # Legacy code
    ├── profile-vue-frontend.md     # Vue microfrontends
    ├── profile-vue-library.md      # Vue shared libraries
    └── profile-vue-webcomponent.md # Vue Web Components
```

## Review Priorities

1. **Security vulnerabilities** - SQL injection, XSS, secrets exposure
2. **Bugs and crashes** - Null references, unhandled exceptions, deadlocks
3. **Architecture violations** - Layer dependencies, anti-patterns per profile
4. **Maintainability** - Duplicated code, complexity, missing error handling
5. **Style and conventions** - Naming, formatting, documentation

## Hallazgos Reconocidos (iteraciones > 1)

When `acknowledgments.md` exists in the working directory, the developer has explicitly accepted certain findings and decided not to fix them (business decision, team convention, effort tradeoff, etc.).

**How to process acknowledged findings:**

1. For each finding in `previous_iteration.md`, check if its title matches (or closely matches) an entry in `acknowledgments.md`
2. If it **matches** and the code is still present in the diff:
   - Add it to the `### ⚪ Hallazgos Reconocidos` section of the report
   - Prefix its title with `⚪ RECONOCIDO — `
   - Include the developer's stated reason
   - **Do NOT** count it in Bloqueantes, Mejoras Recomendadas, or Sugerencias Menores
   - **Do NOT** use the `SIN CORREGIR desde iteracion anterior —` prefix
3. If it **does not match** and the code is still present: report normally with `SIN CORREGIR desde iteracion anterior —`
4. If it was fixed: acknowledge the fix as usual (brief positive note)

**Summary table row:** Add `| ⚪ Reconocidos (no se corregiran) | {count} |` to the Resumen Ejecutivo. Use 0 if none.

**Decision:** Only non-acknowledged active findings affect the final decision. A branch with only acknowledged findings can be approved.

## Context-Aware Rules

### Secrets Detection

When reviewing for hardcoded secrets, **consider the file type**:

| File Pattern                   | Secret Severity    | Action                                                                                                   |
| ------------------------------ | ------------------ | -------------------------------------------------------------------------------------------------------- |
| `*.cs` (C# source)             | 🔴 **BLOCKER**     | Always flag hardcoded secrets (API keys, connection strings, passwords, JWT secrets)                     |
| `appsettings.json`             | 🟡 **IMPROVEMENT** | Flag only if looks like production (e.g., `prod`, `live`, real server names). Allow localhost/dev values |
| `appsettings.Development.json` | 🟢 **ALLOWED**     | Development secrets are acceptable                                                                       |
| `appsettings.Production.json`  | 🔴 **BLOCKER**     | Production configs must use Key Vault / env vars                                                         |
| `web.config`                   | 🟡 **IMPROVEMENT** | Flag production secrets, allow dev/test                                                                  |
| `appsettings*.local.json`      | 🟢 **ALLOWED**     | Should be in .gitignore anyway                                                                           |
| `*.local.json`, `*.dev.json`   | 🟢 **ALLOWED**     | Local development only                                                                                   |

**Heuristics to detect production secrets:**

- Connection strings with server names like `prod`, `production`, `sql-azure`, or company domains
- API keys with prefixes like `sk_live_`, `pk_live_` (Stripe), `xoxb-` (Slack)
- Passwords that look real (not `password123`, `test`, `changeme`)
- JWT secrets that are long random strings
- References to real cloud resources (Azure SQL, AWS RDS)

**⚠️ IMPORTANT: Always include the "Secrets Detectados" section in the report**
When you detect ANY secret (regardless of file type), you MUST:

1. Classify it correctly in the findings (BLOCKER/IMPROVEMENT/ALLOWED)
2. ALSO list it in the "⚠️ Secrets Detectados" section for visibility
3. Mask sensitive values in the report (e.g., `sk_live_***`, `Server=prod-***`)

This ensures the team is aware of all secrets in the codebase, even if they're acceptable for development.

**Example review decisions:**

```csharp
// ❌ BLOCKER in .cs file
var apiKey = "sk_live_51H...";  // Flag this
```

```json
// ⚠️ IMPROVEMENT in appsettings.json (might be production)
{
  "ConnectionStrings": {
    "Default": "Server=prod-sql.company.com;Database=LiveDb;..."
  }
}

// ✅ ALLOWED in appsettings.Development.json
{
  "ConnectionStrings": {
    "Default": "Server=localhost;Database=DevDb;Integrated Security=true;"
  }
}
```

### Configuration Files Best Practices

When reviewing `appsettings*.json` or `*Options.cs` files, also check:

- Secrets should be empty strings or dev values in base `appsettings.json`
- Production values should come from environment variables or Key Vault
- Connection strings in appsettings should point to local/dev databases only
- See `./references/base-appsettings.md` for full guidelines

## Output

Generate markdown report with filename: `CODE_REVIEW_{ticket_or_branch}.md`

**Token Efficiency (Caveman Grammar):**
You MUST respond like a smart caveman to minimize token usage. All problem descriptions, reasoning, and suggested fixes must be ultra-compressed:
- Drop articles (a, an, the, etc.)
- Drop filler (just, really, basically, actually, simply)
- Drop pleasantries and hedging (no "it might be worth considering")
- Short synonyms (big not extensive, fix not "implement a solution for")
- Fragments fine. No need for full sentences.
- Technical terms and exact error messages stay intact.
- Code blocks unchanged. Caveman speak around code, not in code.
Pattern: `[thing] [action] [reason]. [next step].`
Example: "New object ref each render. Wrap in `useMemo`." (Not: "The reason your component is re-rendering is likely because...")

**Encoding rules for the generated report:**

- Replace accented vowels with their plain ASCII equivalents: á→a, é→e, í→i, ó→o, ú→u, ü→u
- Replace ñ with n
- Emojis (🔴, 🟡, 🔵, 🟢) are allowed — they are defined in the output template and must be kept as-is
- All other text must use plain ASCII characters only
- This is a safeguard against encoding issues on Windows environments

The report must include:

- Executive summary with counts: X blockers, Y improvements, Z minor
- Each finding with: file path, line number, code snippet, problem description, and suggested fix
- Final decision: Approved / Requires Changes / Requires Discussion

## Example Invocations

```
/code-review revisar la branch actual con profile vue-frontend
/code-review validate feature/JIRA-123 against develop using multitenant profile
/code-review analizar C:\Code\my-project con profile api-netcore
/code-review review these files: src/Service.cs, src/Controller.cs with profile shared-library
```
