#!/usr/bin/env bash
set -euo pipefail

remote_host="${1:-thorin}"
tunnel_pid=""

cleanup() {
  if [[ -n "${tunnel_pid}" ]]; then
    kill "${tunnel_pid}" 2>/dev/null || true
  fi
}
trap cleanup EXIT INT TERM

echo "Opening the secure viewer tunnel on http://127.0.0.1:6080 ..."
ssh -N -L 6080:127.0.0.1:6080 "${remote_host}" &
tunnel_pid=$!
sleep 2

echo "Starting the one-time LinkedIn login viewer. Open the URL printed below."
ssh -tt "${remote_host}" \
  'cd /opt/jobfinder && docker compose stop jobfinder linkedin-mcp && docker compose run --rm --service-ports linkedin-mcp --login --login-viewer'

echo "Restarting LinkedIn MCP and JobFinder..."
ssh "${remote_host}" \
  'cd /opt/jobfinder && docker compose up -d linkedin-mcp jobfinder && docker compose ps'

echo "Login flow finished. The secure tunnel is closing."
