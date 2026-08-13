# JobFinder production runbook

This runbook documents the current deployment on host `thorin`. Ollama is managed as an independent container. The JobFinder Compose project contains only the .NET Worker and LinkedIn MCP.

## Architecture and resource limits

| Component | CPU limit | Memory limit | Notes |
|---|---:|---:|---|
| Ollama (outside this Compose project) | 2 CPUs | 9 GB | Existing container with `gemma4:e2b-it-qat` |
| LinkedIn MCP | 1.25 CPUs | 2.5 GB | Chromium, 1 GB shared memory, persistent session |
| JobFinder Worker | 0.75 CPU | 768 MB | .NET, SQLite, Telegram receiver, and scheduler |

The containers communicate through the private `jobfinder-net` bridge:

- MCP: `http://linkedin-mcp:8080/mcp`
- Ollama: `http://ollama:11434`

The MCP endpoint is not published. Viewer port 6080 is bound to server loopback and must be reached through SSH forwarding.

Persistent state:

| State | Host path |
|---|---|
| SQLite and authentication-alert throttle | `/opt/jobfinder/data` |
| LinkedIn browser session | `/opt/jobfinder-state/linkedin-session` |
| Telegram bot token | `/opt/jobfinder/secrets/telegram_bot_token` |
| Non-secret Compose variables | `/opt/jobfinder/.env` |

## Daily operation

The scheduler starts at 06:00 in `America/Sao_Paulo` and performs:

1. LinkedIn Posts and Jobs discovery.
2. SQLite deduplication and persistence.
3. Sequential Ollama analysis.
4. Deterministic scoring and Mid-seniority enforcement.
5. Delivery of up to 10 Telegram notifications.

The container stays online between runs to receive Telegram callbacks and wait for the next schedule.

## Routine commands

```bash
ssh thorin
cd /opt/jobfinder

docker compose ps
docker compose logs -f --tail=200 jobfinder
docker compose logs -f --tail=100 linkedin-mcp
docker stats --no-stream jobfinder linkedin-mcp ollama crafty
```

A healthy run ends with:

```text
[DISCOVERY] Completed. ... failedItems=0 failedQueries=0
[PROCESSING] Completed. ... analysisFailed=0 ... notificationFailed=0
```

Transient failures show `retrying` and an attempt number. Normal Telegram long-poll timeouts are logged at Debug and do not pollute production logs.

## LinkedIn login and renewal

There is no fixed renewal interval. Repeat login only when MCP reports an invalid session or the Telegram operational alert arrives.

### Recommended one-command flow

From the project directory on the Mac:

```bash
./scripts/linkedin-login-thorin.sh
```

The script:

1. Creates the SSH tunnel.
2. Stops Worker and MCP temporarily.
3. Starts the one-time viewer.
4. Prints the protected loopback URL.
5. Waits for login, 2FA, or captcha completion.
6. Restarts both services and closes the tunnel.

### Equivalent manual flow

Keep this terminal open on the Mac:

```bash
ssh -L 6080:127.0.0.1:6080 thorin
```

In a second terminal:

```bash
ssh thorin
cd /opt/jobfinder
docker compose stop jobfinder linkedin-mcp
docker compose run --rm --service-ports linkedin-mcp --login --login-viewer
```

Open the complete URL printed by the command, including its token fragment. After the terminal confirms that cookies and profile were saved:

```bash
docker compose up -d linkedin-mcp jobfinder
docker compose logs --tail=100 linkedin-mcp jobfinder
```

When an invalid session is detected during a run, JobFinder stops the run and sends one Telegram alert. The persisted throttle suppresses further alerts for 24 hours.

## Change profile, searches, or behavior

| Change | File |
|---|---|
| Candidate roles, experience, and stack | `/opt/jobfinder/config/profile.json` |
| Queries, pages, score weights, and defaults | `src/JobFinder.Worker/appsettings.json` |
| Production endpoints, paths, and schedule | `src/JobFinder.Worker/appsettings.Production.json` |
| Telegram card layout | `src/JobFinder.Infrastructure/Telegram/TelegramJobOpportunityFormatter.cs` |
| Container limits and mounts | `compose.yaml` |

A profile-only change is read on the next run. Restarting validates it immediately:

```bash
cd /opt/jobfinder
docker compose restart jobfinder
docker compose logs --tail=50 jobfinder
```

After changing source code or appsettings:

```bash
cd /opt/jobfinder
docker compose build jobfinder
docker compose up -d jobfinder
docker compose logs -f --tail=100 jobfinder
```

## Manual real end-to-end test

Stop the scheduled Worker first to avoid two Telegram pollers and concurrent SQLite access:

```bash
cd /opt/jobfinder
docker compose stop jobfinder
docker compose run --rm \
  -e Processing__RunOnStartup=true \
  -e Scheduling__Enabled=false \
  jobfinder
```

After `[PROCESSING] Completed`, press `Ctrl+C` and restore the service:

```bash
docker compose up -d jobfinder
```

This uses real LinkedIn discovery, Ollama analysis, SQLite, and Telegram delivery.

## Update the deployment

Ollama is not part of this Compose project. If its container is recreated, reconnect it:

```bash
docker network inspect jobfinder-net >/dev/null 2>&1 || docker network create jobfinder-net
docker network connect --alias ollama jobfinder-net ollama
```

Update MCP and rebuild Worker:

```bash
cd /opt/jobfinder
docker compose pull linkedin-mcp
docker compose build --pull jobfinder
docker compose up -d
docker compose ps
```

## Rotate the Telegram token

Write the new token into `/opt/jobfinder/secrets/telegram_bot_token`, then preserve the non-root ownership and permissions:

```bash
sudo chown 1654:1654 /opt/jobfinder/secrets/telegram_bot_token
sudo chmod 400 /opt/jobfinder/secrets/telegram_bot_token
cd /opt/jobfinder
docker compose up -d --force-recreate jobfinder
```

Validate without printing the token:

```bash
docker compose logs --tail=50 jobfinder
```

## Backup and restore SQLite

Stop the Worker for a consistent file backup:

```bash
cd /opt/jobfinder
docker compose stop jobfinder
cp data/jobfinder.db "data/jobfinder-$(date +%Y%m%d-%H%M%S).db"
docker compose up -d jobfinder
```

To restore, stop the Worker, preserve the current file separately, copy the selected backup to `data/jobfinder.db`, ensure UID 1654 owns it, and restart.

Do not remove `/opt/jobfinder-state/linkedin-session`. Do not use `docker compose down -v` as a general cleanup command.

## Quick diagnosis

| Log or symptom | Action |
|---|---|
| `No valid LinkedIn session` | Run `scripts/linkedin-login-thorin.sh` |
| `browser is busy` or MCP timeout | Wait for bounded retry; inspect MCP if exhausted |
| `MCP connection failed` | Check container, `jobfinder-net`, and MCP logs |
| `Analysis failed` | Check `docker logs ollama`, model, memory, and timeout |
| `notificationFailed` | Check Telegram token, user ID, and outbound connectivity |
| No scheduled run | Find `[SCHEDULER] Next processing run scheduled` and verify timezone |
| `above_maximum_seniority` | Expected Senior-or-higher rejection |
| `below_threshold` | Stored opportunity did not reach score 65 |

## Security invariants

- Never expose port 6080 publicly; use the SSH tunnel.
- Never copy the LinkedIn session into the repository or a CI artifact.
- Never place the Telegram token in Compose, Dockerfile, appsettings, or GitHub variables printed by a job.
- Keep the MCP HTTP endpoint internal to `jobfinder-net`.
- Preserve UID 1000 ownership and restricted permissions on the LinkedIn state directory.
- Review `docker compose config` before applying configuration changes.
