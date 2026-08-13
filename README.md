# JobFinder

JobFinder is a self-hosted .NET 10 worker that discovers recent LinkedIn job posts and job listings, analyzes them with a local Ollama model, scores them against an editable candidate profile, stores them in SQLite, and sends the best opportunities to one authorized Telegram user.

The current profile is tuned for remote Mid-level C#/.NET backend opportunities in Brazil and international roles open to Brazilian candidates. All role, experience, skill, query, scoring, schedule, and notification settings are editable without changing the core pipeline.

> [!IMPORTANT]
> The LinkedIn integration uses the community-maintained [LinkedIn MCP Server](https://github.com/stickerdaniel/linkedin-mcp-server), which automates a real authenticated browser session. It is not an official LinkedIn API and may be affected by LinkedIn layout changes, authentication checkpoints, rate limits, or terms of service. Use it responsibly with your own account.

## What the application does

```text
LinkedIn posts + LinkedIn Jobs
        ↓
MCP browser automation and deterministic C# parsing
        ↓
Age filtering, fingerprinting, deduplication, and SQLite persistence
        ↓
Optional external-link enrichment with SSRF protection
        ↓
Factual structured analysis with Ollama
        ↓
Deterministic C# scoring against config/profile.json
        ↓
Seniority/eligibility/score policy
        ↓
Up to N Telegram notifications, ordered by score and freshness
```

Key capabilities:

- Searches both LinkedIn Posts and LinkedIn Jobs with configurable queries.
- Uses a persistent LinkedIn browser session managed by the MCP container.
- Deduplicates opportunities across queries and daily executions.
- Keeps pending opportunities in SQLite so they can be processed later.
- Uses Ollama only for factual extraction; eligibility and scoring remain deterministic C# rules.
- Rejects explicit Senior roles when the candidate maximum is Mid.
- Sends compact Telegram cards with source, company, summary, application method, links, and Save/Dismiss actions.
- Sends at most one LinkedIn-authentication alert every 24 hours when the MCP session expires.
- Runs manually, from VS Code tasks, or on a daily production schedule.
- Includes bounded retries for MCP, Ollama, and Telegram operations.
- Runs on ARM64 and AMD64 through multi-architecture container images.

## Repository layout

```text
JobFinder/
├── config/
│   ├── profile.json                 # Active candidate profile
│   └── profile.example.json         # Safe template
├── docs/
│   ├── linkedin-mcp/                # Sanitized MCP contract fixtures and analysis
│   ├── reports/                     # Historical implementation reports
│   └── production-runbook.md        # Operations guide for the current server
├── scripts/
│   └── linkedin-login-thorin.sh     # Assisted production login flow
├── src/
│   ├── JobFinder.Domain/            # Pure domain models
│   ├── JobFinder.Application/       # Use cases, policies, scoring, and abstractions
│   ├── JobFinder.Infrastructure/    # MCP, Ollama, EF Core, web, and Telegram adapters
│   └── JobFinder.Worker/            # Host, configuration, migrations, and scheduler
├── tests/JobFinder.UnitTests/       # Unit and integration-style tests
├── .vscode/tasks.json               # Ready-to-run local workflows
├── compose.yaml                     # JobFinder + LinkedIn MCP production stack
├── Dockerfile                       # Multi-stage .NET production image
└── JobFinder.slnx
```

## Requirements

For local development:

- [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Docker](https://docs.docker.com/get-docker/)
- [Ollama](https://ollama.com/) with `gemma4:e2b-it-qat`, or another configured model
- A LinkedIn account for the MCP browser session
- A Telegram bot created with [BotFather](https://t.me/BotFather), if notifications are enabled
- VS Code is optional; all tasks also have terminal equivalents

Check the essential tools:

```bash
dotnet --version
docker version
ollama --version
```

## Quick start for local development

### 1. Restore and test the solution

```bash
git clone <YOUR_REPOSITORY_URL>
cd JobFinder

dotnet restore JobFinder.slnx
dotnet test JobFinder.slnx
```

The automated test suite does not require a real LinkedIn session, Telegram bot, or Ollama server. MCP parser tests use the sanitized fixtures under `docs/linkedin-mcp/`; persistence tests use a real in-memory SQLite connection.

### 2. Start Ollama

Start Ollama using your normal installation and make sure the configured model exists:

```bash
ollama pull gemma4:e2b-it-qat
ollama list
```

The local endpoint expected by `appsettings.json` is:

```text
http://127.0.0.1:11434
```

To use another model, update `AI:Ollama:Model` in `src/JobFinder.Worker/appsettings.json` or override it with an environment variable:

```bash
AI__Ollama__Model=your-model dotnet run --project src/JobFinder.Worker
```

### 3. Create the local LinkedIn MCP session

Create a persistent authentication directory and launch the temporary login viewer:

```bash
mkdir -p ~/.linkedin-mcp

docker run -it --rm \
  -v ~/.linkedin-mcp:/home/pwuser/.linkedin-mcp \
  -p 127.0.0.1:6080:6080 \
  stickerdaniel/linkedin-mcp-server:latest \
  --login --login-viewer
```

Open the complete loopback URL printed by the command, sign in to LinkedIn, complete any 2FA/captcha, and wait until the terminal confirms that the profile was saved.

Start the MCP HTTP server:

```bash
docker run -d --rm \
  --name linkedin-mcp-local \
  -v ~/.linkedin-mcp:/home/pwuser/.linkedin-mcp \
  -p 127.0.0.1:8080:8080 \
  stickerdaniel/linkedin-mcp-server:latest \
  --transport streamable-http \
  --host 0.0.0.0 \
  --port 8080 \
  --path /mcp \
  --timeout 15000 \
  --tool-timeout 300
```

The local application expects `http://127.0.0.1:8080/mcp`.

Useful MCP commands:

```bash
docker logs -f linkedin-mcp-local
docker stop linkedin-mcp-local
```

Run the login command again only when the stored session expires. The MCP reports this explicitly as `No valid LinkedIn session is available in Docker`.

### 4. Configure Telegram with .NET User Secrets

Never place a bot token in `appsettings*.json`, `.env`, the Dockerfile, or a Git commit.

```bash
dotnet user-secrets set "Telegram:BotToken" "<YOUR_BOT_TOKEN>" \
  --project src/JobFinder.Worker

dotnet user-secrets set "Telegram:AllowedUserId" "<YOUR_TELEGRAM_USER_ID>" \
  --project src/JobFinder.Worker

dotnet user-secrets list --project src/JobFinder.Worker
```

`appsettings.Development.json` enables Telegram. Only the configured user ID can execute `/start` or use callback buttons.

To verify the receiver without running discovery:

```bash
DOTNET_ENVIRONMENT=Development \
Telegram__Enabled=true \
Processing__RunOnStartup=false \
RunDiscoveryOnStartup=false \
dotnet run --project src/JobFinder.Worker
```

Send `/start` to your bot. Stop the worker with `Ctrl+C` after the response arrives.

### 5. Customize the candidate profile

Edit `config/profile.json`:

```json
{
  "target": {
    "roles": ["Backend Developer", ".NET Developer"],
    "seniorities": ["mid"]
  },
  "experience": {
    "years": 3
  },
  "skills": {
    "strong": ["C#", ".NET", "ASP.NET Core"],
    "experienced": ["Docker", "Azure", "PostgreSQL"],
    "familiar": ["Angular", "React"]
  },
  "preferences": {
    "remotePreferred": true,
    "maximumJobSeniority": "mid"
  }
}
```

Rules:

- `target.roles` and `target.seniorities` cannot be empty.
- Experience can be an integer or decimal number.
- A skill cannot appear in more than one confidence bucket.
- Supported seniorities are `intern`, `junior`, `mid`, `senior`, `staff`, `principal`, and `lead`.
- `maximumJobSeniority: "mid"` rejects opportunities explicitly classified above Mid.
- The worker validates this file on startup and exits with a precise error if it is invalid.

Copy `config/profile.example.json` if you want to reset to a generic template.

### 6. Run a real end-to-end test

```bash
DOTNET_ENVIRONMENT=Development \
Telegram__Enabled=true \
Processing__RunOnStartup=true \
Processing__MaxNotificationsPerRun=10 \
RunDiscoveryOnStartup=false \
Scheduling__Enabled=false \
dotnet run --project src/JobFinder.Worker
```

The processing pipeline always invokes discovery first, so `RunDiscoveryOnStartup` should remain `false` here. Wait for `[PROCESSING] Completed`, then stop the idle worker with `Ctrl+C`.

## VS Code tasks

Open **Terminal → Run Task** and choose one of the committed tasks:

| Task | What it runs | Telegram |
|---|---|---|
| `JobFinder: Telegram only (Development)` | Starts only the Telegram receiver | Enabled |
| `JobFinder: Discovery only (Telegram off)` | Searches and persists opportunities without AI processing | Disabled |
| `JobFinder: Processing pipeline (Telegram off)` | Full discovery, analysis, and scoring without delivery | Disabled |
| `JobFinder: Real end-to-end (Discovery + Telegram, max 10)` | Full real test with up to 10 notifications | Enabled |
| `JobFinder: Daily schedule (06:00 São Paulo)` | Keeps the worker running with the local daily scheduler | Enabled |
| `JobFinder: Renew LinkedIn login on thorin` | Opens the secure production login flow and restarts the services | Production bot is paused briefly |

The tasks use .NET User Secrets for the Telegram credentials. They never contain the token.

## Configuration reference

Configuration follows the standard .NET precedence order: base appsettings, environment-specific appsettings, User Secrets in Development, and environment variables. Use double underscores for nested environment keys, for example `Processing__MinimumScore=70`.

| Section | Important settings | Purpose |
|---|---|---|
| `LinkedInMcp` | `Endpoint`, `ToolTimeoutSeconds`, `MaxAttempts`, `RetryDelaySeconds` | MCP transport and bounded retry policy |
| `ConnectionStrings` | `JobFinder` | SQLite file location |
| `CandidateProfile` | `Path` | Candidate profile JSON path |
| `Discovery` | queries, maximum age, pages, LinkedIn filters | Search breadth and freshness |
| `AI:Ollama` | endpoint, model, context, timeout, retries | Structured factual analysis |
| `WebEnrichment` | timeout, redirects, byte/text limits | Safe external-link extraction |
| `Processing` | minimum score, maximum notifications, startup flag | Selection and delivery policy |
| `Scoring` | component weights and match fractions | Deterministic score calculation |
| `Telegram` | enabled flag and retry settings | Single-user delivery |
| `OperationalAlerts` | state path and interval | Authentication-alert throttling |
| `Scheduling` | enabled, timezone, daily time | Daily production execution |

The default search queries are in `src/JobFinder.Worker/appsettings.json`. `MaxPagesPerQuery` is set to the MCP-supported maximum of 10, but the actual number of returned items still depends on LinkedIn and the MCP implementation.

Production-specific endpoints and paths are in `appsettings.Production.json`:

- MCP: `http://linkedin-mcp:8080/mcp`
- Ollama: `http://ollama:11434`
- SQLite: `/app/data/jobfinder.db`
- Profile: `/app/config/profile.json`
- Schedule: 06:00 in `America/Sao_Paulo`
- Notification limit: 10 per run

## How processing decisions work

The model receives the opportunity text and candidate profile and returns a schema-constrained factual analysis: role, seniority, required experience, skills, work mode, and Brazil eligibility. It does not decide the final score.

The C# scoring engine calculates weighted components for:

- Role match
- Primary stack
- Seniority
- Required experience
- Required skills
- Preferred skills
- Brazil eligibility
- Work mode

It can also apply an incompatible-stack penalty. The notification policy then enforces:

1. the text must represent a real job opportunity;
2. the role must not violate hard eligibility rules;
3. explicit seniority must not exceed `maximumJobSeniority`;
4. the score must meet `Processing:MinimumScore`;
5. only the top `MaxNotificationsPerRun` candidates are delivered.

Common decision logs:

```text
decision=not_a_job
decision=above_maximum_seniority
decision=ineligible
decision=below_threshold
[PROCESSING] Opportunity approved
```

## Persistence and Telegram actions

EF Core migrations run automatically at startup. The SQLite database stores the original opportunity, fingerprint, source IDs/URLs, status, first/last seen timestamps, and notification timestamp.

- Already-known fingerprints are updated instead of inserted again.
- An opportunity is not notified twice after `NotifiedAt` is recorded.
- Save and Dismiss buttons update the persisted status.
- Below-threshold opportunities remain stored and can be reconsidered if configuration or extracted data changes.

Local database files are ignored by Git.

## Production deployment with Docker Compose

`compose.yaml` manages only:

- `linkedin-mcp`
- `jobfinder`

Ollama remains an independently managed container. All three communicate through the external `jobfinder-net` network.

### 1. Prepare the external Ollama container

The existing Ollama container must be named `ollama`, expose port 11434 inside Docker, and contain the configured model:

```bash
docker network inspect jobfinder-net >/dev/null 2>&1 || docker network create jobfinder-net
docker network connect --alias ollama jobfinder-net ollama
docker exec ollama ollama list
```

If Ollama is recreated, reconnect it to `jobfinder-net`.

### 2. Create runtime files

```bash
mkdir -p data secrets linkedin-session
cp .env.example .env
```

Edit `.env`:

```dotenv
TELEGRAM_ALLOWED_USER_ID=123456789
LINKEDIN_SESSION_PATH=./linkedin-session
```

Write the Telegram token to a file without a trailing newline if possible:

```bash
printf '%s' '<YOUR_BOT_TOKEN>' > secrets/telegram_bot_token
chmod 600 secrets/telegram_bot_token
```

The .NET runtime image uses non-root UID 1654 and the MCP image uses UID 1000. On Linux hosts, assign writable paths accordingly:

```bash
sudo chown -R 1654:1654 data
sudo chown -R 1000:1000 linkedin-session
sudo chown 1654:1654 secrets/telegram_bot_token
sudo chmod 400 secrets/telegram_bot_token
```

### 3. Authenticate LinkedIn in the production volume

```bash
docker compose run --rm --service-ports linkedin-mcp --login --login-viewer
```

Open the printed `127.0.0.1:6080` URL on the Docker host. For a remote server, forward it first:

```bash
ssh -L 6080:127.0.0.1:6080 your-server
```

### 4. Build and start

```bash
docker compose pull linkedin-mcp
docker compose build --pull jobfinder
docker compose up -d
docker compose ps
docker compose logs -f --tail=200 jobfinder linkedin-mcp
```

The MCP endpoint is not published to the host or internet. Port 6080 is bound to host loopback and is useful only while the one-time login viewer is running.

### 5. Verify a healthy startup

Look for:

```text
[PROFILE] Loaded
[OLLAMA] Configuration loaded
[TELEGRAM] Configuration loaded. enabled=True
[TELEGRAM] Receiver started
[SCHEDULER] Next processing run scheduled
```

A healthy daily run ends with:

```text
[DISCOVERY] Completed. ... failedItems=0 failedQueries=0
[PROCESSING] Completed. ... analysisFailed=0 ... notificationFailed=0
```

## LinkedIn session expiration

There is no fixed login interval. The session may remain valid for weeks or months, but LinkedIn can invalidate it after a checkpoint, security confirmation, session expiration, or IP change.

When the application sees `No valid LinkedIn session is available in Docker`:

- the run stops instead of reporting a misleading empty result;
- an English Telegram alert is sent;
- the last alert timestamp is persisted;
- repeated alerts are suppressed for 24 hours.

For the current `thorin` deployment, run:

```bash
./scripts/linkedin-login-thorin.sh
```

The script opens the SSH tunnel, stops the two affected services, starts the temporary login viewer, waits for login completion, restarts the services, and closes the tunnel.

## Logs and troubleshooting

```bash
docker compose logs -f --tail=200 jobfinder
docker compose logs -f --tail=100 linkedin-mcp
docker stats --no-stream jobfinder linkedin-mcp ollama
```

| Symptom | Meaning / action |
|---|---|
| `No valid LinkedIn session` | Run the login viewer or assisted script |
| `browser is busy` | The bounded MCP retry will wait and retry |
| `MCP connection failed` | Check MCP container, network, and endpoint |
| `Analysis failed` | Check Ollama logs, model availability, timeout, and memory |
| `notificationFailed` | Check bot token, allowed user ID, and Telegram connectivity |
| `above_maximum_seniority` | Expected rejection of roles above the configured maximum |
| `below_threshold` | Stored opportunity did not reach the current minimum score |
| Telegram long-poll timeout | Normal; production logs suppress this at Information level |

For server-specific maintenance, backups, resource limits, and recovery commands, see [docs/production-runbook.md](docs/production-runbook.md).

## Database migrations

The worker applies pending migrations automatically. To create a migration during development:

```bash
dotnet tool update --global dotnet-ef --version 10.0.11

dotnet ef migrations add YourMigrationName \
  --project src/JobFinder.Infrastructure/JobFinder.Infrastructure.csproj \
  --startup-project src/JobFinder.Worker/JobFinder.Worker.csproj \
  --output-dir Persistence/Migrations
```

Then run the tests and review the generated migration before committing.

## Security notes

- Never commit Telegram tokens, LinkedIn cookies, `.env`, SQLite databases, or Docker runtime data.
- The Telegram bot accepts commands and callbacks only from `AllowedUserId`.
- The LinkedIn viewer is intentionally loopback-only; do not expose it directly through a public reverse proxy.
- External job links are fetched with scheme validation, redirect limits, response-size limits, and SSRF/DNS-rebinding protection.
- Docker containers run as non-root users with CPU, memory, and PID limits.
- Rotate a Telegram token immediately if it is exposed in a public issue, commit, or log.

Before every push, review what Git will publish:

```bash
git status --short
git diff --cached
git grep -n -I -E 'BotToken|li_at|cookies.json' -- ':!README.md' ':!docs/'
```

## Publishing this repository to GitHub

After creating an empty GitHub repository without a generated README or `.gitignore`:

```bash
git remote add origin git@github.com:<YOUR_USERNAME>/<YOUR_REPOSITORY>.git
git push -u origin main
```

Or use the HTTPS URL:

```bash
git remote add origin https://github.com/<YOUR_USERNAME>/<YOUR_REPOSITORY>.git
git push -u origin main
```

No CI/CD workflow is included yet. The repository is ready for source control and manual deployment; a pipeline can be added later without changing the runtime secret model.

## Further documentation

- [Production runbook](docs/production-runbook.md)
- [LinkedIn MCP contract analysis](docs/linkedin-mcp/contract-analysis.md)
- [Discovered MCP tools](docs/linkedin-mcp/tools.md)
- [Historical engineering reports](docs/reports/)
