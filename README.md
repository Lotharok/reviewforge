# Code Review Service

API that automates code reviews using LLM CLIs (Claude, OpenCode, Qwen, Gemini) for Git projects. Currently supports Azure DevOps; GitHub, GitLab and Bitbucket are planned.

## Features

- ✅ **Automatic reviews** with local LLMs via CLI
- ✅ **Azure DevOps** integration (GitHub, GitLab, Bitbucket planned — see `IGitProvider`)
- ✅ **Multiple LLMs** (Claude Code, OpenCode, Qwen, Gemini)
- ✅ **Selectable provider and model** per request
- ✅ **Controlled iterations** (max 3 per branch for developers)
- ✅ **Detailed reports** with severity (blockers, improvements, minor)
- ✅ **Acknowledged findings** — document why a finding won't be fixed; LLM evaluates the justification
- ✅ **Progressive pressure** — unfixed improvements escalate across iterations
- ✅ **Admin approvals** — admins can permanently approve findings, bypassing LLM evaluation
- ✅ **Notifications** via email and Rocket.Chat
- ✅ **Background jobs** with Hangfire + SQLite
- ✅ **REST API** with OpenAPI/Scalar documentation

## Arquitectura

```
POST /api/reviews
    ↓
Validate API Key (SQLite)
    ↓
Check iteration limit (max 3 for developers)
    ↓
Enqueue job (Hangfire + SQLite)
    ↓ (background worker, 1 thread)
Clone from Git provider (depth 1, feature branch only)
    ↓
git diff {targetBranch}..{featureBranch}
    ↓
Build prompt (skill references + profile + diff)
    ↓
LLM CLI -p --print  (prompt via stdin)
    ↓
Parse report → Save to disk (iteration-specific file + latest.md copy)
    ↓
Send email (developer + owner) + Chat DM (developer)
    ↓
Cleanup working directory
```

## Stack

- ASP.NET Core (.NET 10)
- Dapper + SQLite
- Hangfire (background processing, SQLite storage, dashboard en `/hangfire`)
- Serilog (console + file logging, 5-day retention)
- Microsoft.AspNetCore.OpenApi + Scalar (API docs, disponible en Development)

## Prerrequisitos

1. **.NET 10 SDK/Runtime** — https://dotnet.microsoft.com/download
2. **git** instalado y en el PATH
3. **Al menos un LLM CLI** instalado y autenticado:
   - **Claude Code**: `claude -p "test" --print` debe funcionar
   - **OpenCode**: `opencode --version`
   - **Qwen**: `qwen --version`
   - **Gemini**: `gemini --version`
4. Acceso de red a tu Git provider (Azure DevOps, GitHub, GitLab, etc.)

Para Docker, los prerrequisitos 1-3 se resuelven dentro del contenedor.

## Instalación

### 1. Estructura de directorios

Crear la siguiente estructura:

```
/opt/codereview/           ← Linux
C:\codereview\             ← Windows
├── app\          ← Published binaries
├── data\         ← SQLite database (app + Hangfire)
├── reports\      ← Generated reports + insights (configurable retention)
│   └── insights\ ← Generated insights reports (insights_{scope}_{from}_{to}.md)
├── skills\       ← Review criteria organized
│   ├── code-review\
│   │   ├── SKILL.md
│   │   ├── references\   ← Base and profile criteria
│   │   ├── assets\       ← Output templates
│   │   └── prompts\      ← Editable templates
│   └── insights\
│       ├── SKILL.md
│       ├── references\   ← Team/developer criteria
│       └── assets\
├── workdir\      ← Temporary work (auto-cleanup)
└── logs\         ← Serilog logs (5-day retention)
```

### 2. Configuración

The project uses two configuration files:

- **`appsettings.json`** - Base configuration with generic values (committed to repository)
- **`appsettings.Development.json`** - Development-specific configuration (DO NOT commit)

Para desarrollo local, crea `appsettings.Development.json` y configura:

```json
{
  "Database": {
    "Path": "C:\\codereview\\data\\codereview.db"
  },
  "Reports": {
    "Directory": "C:\\codereview\\reports"
  },
  "Skills": {
    "Directory": "C:\\codereview\\skills"
  },
  "Git": {
    "WorkDirectory": "C:\\codereview\\workdir"
  },
  "GitProviders": {
    "AzureDevOps": {
      "BaseUrl": "https://dev.azure.com",
      "Organization": "tu-organizacion",
      "Username": "tu-usuario",
      "Pat": "tu-personal-access-token"
    }
  },
  "Email": {
    "ApiUrl": "https://tu-mail-api.com/api",
    "FromEmail": "noreply@tudominio.com",
    "FromName": "Code Review Bot",
    "OwnerEmail": "admin@tudominio.com"
  },
  "Admin": {
    "MasterKey": "genera-una-clave-segura-aqui",
    "AdminEmail": "admin@tudominio.com"
  },
  "RocketChat": {
    "BaseUrl": "https://tu-rocketchat.com",
    "AuthToken": "tu-auth-token",
    "UserId": "tu-user-id",
    "OwnerUsername": "tu-username",
    "Channels": []
  }
}
```

> **Note**: For production, values can be overridden using system environment variables (e.g., `GitProviders__AzureDevOps__Pat`) or via `appsettings.Production.json`.

### 3. Publish and Run

```bash
# Build
dotnet publish -c Release -o /opt/codereview/app

# Run
dotnet /opt/codereview/app/CodeReview.dll

# Or with specific URLs
dotnet /opt/codereview/app/CodeReview.dll --urls "http://0.0.0.0:5050"
```

### 4. Create First API Key

```bash
curl -X POST http://localhost:5050/api/admin/keys \
-H "X-Admin-Key: tu-master-key" \
-H "Content-Type: application/json" \
-d '{
  "userName": "Juan Perez",
  "userEmail": "juan@example.com",
  "chatHandle": "juan.perez"
}'
```

Save the returned API key - **it's shown only once**.

## Usage

### Submit a review

```bash
curl -X POST http://localhost:5050/api/reviews \
  -H "X-API-Key: cr_xxx..." \
  -H "Content-Type: application/json" \
  -d '{
    "project": "MiProyecto",
    "repository": "MiRepositorio",
    "branch": "feature/JIRA-123",
    "targetBranch": "develop",
    "profile": "api-netcore"
  }'
```

### Check status

```bash
curl http://localhost:5050/api/reviews/{jobId}
```

### Give feedback

```bash
curl -X POST http://localhost:5050/api/reviews/{jobId}/feedback \
  -H "X-API-Key: cr_xxx..." \
  -H "Content-Type: application/json" \
  -d '{
    "rating": "positive",
    "comment": "Muy util, encontro varios bugs!"
  }'
```

### View markdown report

```bash
curl http://localhost:5050/api/reviews/{jobId}/report \
  -H "X-API-Key: cr_xxx..."
```

### View my statistics

```bash
curl http://localhost:5050/api/reviews/my/stats \
  -H "X-API-Key: cr_xxx..."
```

### Shutdown service (admin)

```bash
curl -X POST http://localhost:5050/api/admin/shutdown \
  -H "X-Admin-Key: tu-master-key"
```

The shutdown endpoint returns immediately with 202 Accepted and starts graceful shutdown in background:
- Rejects new requests with 503 Service Unavailable
- Waits for running jobs to complete (max 2 minutes)
- Flushes logs and cleanly closes connections

## API Endpoints

### Reviews (requires `X-API-Key` header)

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/reviews` | Submit new review request |
| GET | `/api/reviews` | List my reviews (supports `?repository=&branch=&page=&pageSize=`) |
| GET | `/api/reviews/{jobId}` | Get job status and details |
| GET | `/api/reviews/{jobId}/report` | Download markdown report |
| GET | `/api/reviews/my/stats` | View my statistics |
| POST | `/api/reviews/{jobId}/feedback` | Submit feedback (`positive`/`negative`) |
| GET | `/api/reviews/{jobId}/acknowledge` | List active acknowledged findings for the branch |
| POST | `/api/reviews/{jobId}/acknowledge` | Add acknowledged findings (append — does not remove existing) |
| DELETE | `/api/reviews/{jobId}/acknowledge/{ackId}` | Remove a specific acknowledged finding |

### Admin (requires `X-Admin-Key` header)

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/admin/keys` | Create new developer API key |
| GET | `/api/admin/keys` | List all active API keys |
| DELETE | `/api/admin/keys/{keyId}` | Deactivate an API key |
| POST | `/api/admin/reviews` | Submit review on behalf of a developer |
| GET | `/api/admin/reviews` | List all reviews (supports filters) |
| GET | `/api/admin/reviews/{jobId}` | Get any job by ID (admin view) |
| GET | `/api/admin/reviews/{jobId}/acknowledge` | Full acknowledgment history for a branch (active + superseded) |
| POST | `/api/admin/reviews/{jobId}/acknowledge` | Admin-approve findings (permanent, bypasses LLM evaluation) |
| DELETE | `/api/admin/reviews/{jobId}/acknowledge/{ackId}` | Remove any acknowledgment including admin-approved |
| POST | `/api/admin/insights` | Generate team or developer insights |
| POST | `/api/admin/shutdown` | Initiate graceful shutdown |

### Other

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/hangfire` | Background jobs dashboard |
| GET | `/openapi` | OpenAPI/Swagger documentation (Development only) |
| GET | `/health` | Health check endpoint |

### Request/Response Examples

#### Submit a review
```bash
curl -X POST http://localhost:5050/api/reviews \
  -H "X-API-Key: cr_xxx..." \
  -H "Content-Type: application/json" \
  -d '{
    "project": "MyProject",
    "repository": "MyRepo",
    "branch": "feature/JIRA-123",
    "targetBranch": "develop",
    "profile": "api-netcore"
  }'
```

**Response (202 Accepted):**
```json
{
  "jobId": "job_abc123",
  "status": "Queued",
  "project": "MyProject",
  "repository": "MyRepo",
  "branch": "feature/JIRA-123",
  "targetBranch": "develop",
  "profile": "api-netcore",
  "requestedAt": "2024-01-15T10:30:00Z",
  "isFormal": true,
  "provider": "Claude",
  "model": null
}
```

#### Get job status
```bash
curl http://localhost:5050/api/reviews/{jobId} \
  -H "X-API-Key: cr_xxx..."
```

**Response:**
```json
{
  "jobId": "job_abc123",
  "status": "Completed",
  "project": "MyProject",
  "repository": "MyRepo",
  "branch": "feature/JIRA-123",
  "targetBranch": "develop",
  "profile": "api-netcore",
  "requestedAt": "2024-01-15T10:30:00Z",
  "completedAt": "2024-01-15T10:32:00Z",
  "errorMessage": null,
  "blockerCount": 0,
  "improvementCount": 3,
  "minorCount": 1,
  "decision": "Aprobado",
  "iteration": 1,
  "isFormal": true,
  "provider": "Claude",
  "model": "claude-sonnet-4-6"
}
```

#### List my reviews
```bash
curl "http://localhost:5050/api/reviews?repository=MyRepo&page=1&pageSize=20" \
  -H "X-API-Key: cr_xxx..."
```

#### View my statistics
```bash
curl http://localhost:5050/api/reviews/my/stats \
  -H "X-API-Key: cr_xxx..."
```

**Response:**
```json
{
  "userName": "Juan Perez",
  "userEmail": "juan@example.com",
  "totalReviews": 15,
  "approved": 12,
  "requiresChanges": 2,
  "requiresDiscussion": 1,
  "approvalRate": 80.0,
  "avgBlockers": 0.3,
  "avgImprovements": 2.1,
  "avgMinor": 1.0,
  "branchesAtIterationLimit": 0,
  "totalFeedbackGiven": 10,
  "positiveFeedback": 8,
  "negativeFeedback": 2
}
```

#### Submit feedback
```bash
curl -X POST http://localhost:5050/api/reviews/{jobId}/feedback \
  -H "X-API-Key: cr_xxx..." \
  -H "Content-Type: application/json" \
  -d '{
    "rating": "positive",
    "comment": "Muy util, encontro varios bugs!"
  }'
```

#### Admin: Create API key
```bash
curl -X POST http://localhost:5050/api/admin/keys \
  -H "X-Admin-Key: tu-master-key" \
  -H "Content-Type: application/json" \
  -d '{
    "userName": "Juan Perez",
    "userEmail": "juan@example.com",
    "chatHandle": "juan.perez"
  }'
```

#### Admin: Generate insights
```bash
curl -X POST http://localhost:5050/api/admin/insights \
  -H "X-Admin-Key: tu-master-key" \
  -H "Content-Type: application/json" \
  -d '{
    "scope": "team",
    "fromDate": "2024-01-01",
    "toDate": "2024-01-31"
  }'
```

#### Admin: Graceful shutdown
```bash
curl -X POST http://localhost:5050/api/admin/shutdown \
  -H "X-Admin-Key: tu-master-key"
```

Returns 202 immediately. The service:
- Rejects new requests with 503
- Waits for running jobs (max 2 minutes)
- Flushes logs and closes cleanly

## Acknowledged Findings

Some findings won't be fixed — business decisions, team conventions, scope limitations. Instead of ignoring them silently, developers document the reason. The LLM evaluates the justification in the next iteration.

### Workflow

```
Iteration 1  →  Findings reported normally (no pressure)
Iteration 2  →  Unfixed findings marked ⚠️ PENDIENTE — fix or acknowledge
Iteration 3  →  Still unfixed and not acknowledged → escalates to 🔴 Bloqueante
```

### Developer: acknowledge a finding

```bash
# Add one or more acknowledged findings (append — does not remove existing)
curl -X POST http://localhost:5050/api/reviews/{jobId}/acknowledge \
  -H "X-API-Key: cr_xxx..." \
  -H "Content-Type: application/json" \
  -d '{
    "findings": [
      {
        "findingTitle": "CleanupOldReports no limpia los archivos de insights",
        "reason": "Decision de negocio: los insights tienen retencion indefinida por compliance",
        "category": "Mejoras Recomendadas"
      }
    ]
  }'

# List active acknowledgments for the branch
curl http://localhost:5050/api/reviews/{jobId}/acknowledge \
  -H "X-API-Key: cr_xxx..."

# Remove one (use the id from the GET response)
curl -X DELETE http://localhost:5050/api/reviews/{jobId}/acknowledge/{ackId} \
  -H "X-API-Key: cr_xxx..."
```

### LLM justification evaluation

When the developer acknowledges a finding, the LLM evaluates the reason in the next iteration:

| Result | Indicator | When |
|--------|-----------|------|
| Valid | `✅ Justificacion valida` | Specific reason: business decision, out of scope, approved by tech lead |
| Weak | `⚠️ Justificacion debil` | Vague: "no hay tiempo", "ya estaba asi" — team review recommended |
| Insufficient | `❌ Justificacion insuficiente` | No justification — escalates to 🔴 Bloqueante |

Acknowledged findings appear in a separate `⚪ Hallazgos Reconocidos` section and are not counted in blockers/improvements/minor totals.

### Admin: permanently approve a finding

Admin approvals bypass LLM evaluation entirely and cannot be removed by developers.

```bash
# Approve findings as admin (permanent)
curl -X POST http://localhost:5050/api/admin/reviews/{jobId}/acknowledge \
  -H "X-Admin-Key: tu-master-key" \
  -H "Content-Type: application/json" \
  -d '{
    "findings": [
      {
        "findingTitle": "Uso de stored procedures legacy",
        "reason": "Arquitectura aprobada por el CTO para el modulo de pagos"
      }
    ]
  }'

# View full acknowledgment history for a branch (active + superseded)
curl http://localhost:5050/api/admin/reviews/{jobId}/acknowledge \
  -H "X-Admin-Key: tu-master-key"
```

## Git Providers Configuration

### Azure DevOps (Cloud)

```json
{
  "Git": { "Provider": "AzureDevOps" },
  "GitProviders": {
    "AzureDevOps": {
      "BaseUrl": "https://dev.azure.com",
      "Organization": "my-organization",
      "Username": "user@company.com",
      "Pat": "personal-access-token"
    }
  }
}
```

### Azure DevOps Server (On-Premise)

```json
{
  "Git": { "Provider": "AzureDevOps" },
  "GitProviders": {
    "AzureDevOps": {
      "BaseUrl": "https://tfs.company.local",
      "DefaultCollection": "DefaultCollection",
      "Username": "DOMAIN\\user",
      "Pat": "personal-access-token"
    }
  }
}
```

> **Note**: GitHub, GitLab, and Bitbucket support is planned. See the `IGitProvider` interface in `CodeReview/Services/GitProviders/` for the extension point.

## Review Profiles

The system supports specialized profiles:

- `multitenant` - Multi-tenant systems
- `api-netcore` - .NET Core APIs
- `shared-library` - Shared libraries
- `vue-frontend` - Vue.js frontends
- `vue-library` - Vue libraries
- `vue-webcomponent` - Vue Web Components
- `legacy` - Legacy code without specific profile

If not specified, the system uses "auto" mode and the LLM infers the profile from the code diff.

## Selecting LLM Provider and Model

Each review request can specify which LLM to use:

```json
{
  "project": "MyProject",
  "repository": "MyRepo",
  "branch": "feature/JIRA-123",
  "provider": "OpenCode",
  "model": "opencode-go/qwen3.6-plus"
}
```

Available providers: `Claude`, `OpenCode`, `Qwen`, `Gemini`. If omitted, defaults to `Claude`.

## Environment Variables (Docker-friendly)

All configuration can be overridden with environment variables:

```bash
export Database__Path=/data/codereview.db
export Git__Provider=AzureDevOps
export GitProviders__AzureDevOps__Pat=xxx
export Admin__MasterKey=mi-clave-segura
```

## Deployment

### IIS (Windows)

1. Install [.NET Hosting Bundle](https://dotnet.microsoft.com/download/dotnet/10.0)
2. Create Application Pool with Identity having write permissions on `data/`, `reports/`, `workdir/`, `logs/`
3. Configure site pointing to `app/CodeReview.dll`

### Docker

Dockerfile and docker-compose support is planned. All configuration can be overridden via environment variables for containerized deployments.

## Troubleshooting

### Error: "git clone failed"

- Verify Git provider credentials
- Verify network access to repository
- Check logs in `logs/` or console

### Error: "LLM CLI not found"

- Verify installation: `claude --version`
- Check system PATH
- For Claude: `claude login` if authentication required

### Jobs stuck in "Processing"

- Check Hangfire dashboard at `/hangfire`
- Verify timeout in `Git:TimeoutMinutes`
- Check Hangfire logs in SQLite

## Security

- 🔒 **API Keys** hashed with SHA-256 (never stored in plain text)
- 🔒 **PATs** and tokens in configuration (use environment variables in production)
- 🔒 **Master Key** for admin endpoints (change default in production)
- 🔒 **HTTPS** recommended for production

## License

MIT License

## Contributing

1. Fork the repo
2. Create branch (`feature/my-feature`)
3. Commit changes (`git commit -m 'Add feature'`)
4. Push (`git push origin feature/my-feature`)
5. Open Pull Request

---

**Made with ❤️ for the development community**
