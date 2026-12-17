#!/usr/bin/env bash
set -euo pipefail
if [ "${1:-}" = "--help" ]; then
    cat <<'HELP'
Runs only the live tests: the ones that call a real outside service (today the model of the judge and the simulated user). The gate leaves them out; run this when the model or
the code that reads its answer changes, and after the model's server was updated.

The model comes from the gitignored .env at the repo root (.env.example lists the names), as for `just server`.
A live test with no model configured is reported as skipped, with the reason.
HELP
    exit 0
fi
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"

cd "$ROOT"
if [[ -f .env ]]; then
  set -a
  # shellcheck source=/dev/null
  . ./.env
  set +a
fi
dotnet test --project Suwageval.Server.Tests --no-progress --filter-trait "live=true" "$@"
