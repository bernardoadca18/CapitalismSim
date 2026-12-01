#!/usr/bin/env bash
#
# Restore, build, test, and exercise the headless scenarios.
# Arguments are forwarded to dotnet test (for example, a CI logger).

set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_root"

echo "==> dotnet --info"
dotnet --info

echo "==> dotnet restore"
dotnet restore

echo "==> dotnet build -c Release --no-restore"
dotnet build -c Release --no-restore

echo "==> dotnet test -c Release --no-build"
dotnet test -c Release --no-build "$@"

echo "==> Headless smoke test"
dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --seed 123456 --duration-days 30

echo "==> Determinism smoke check"
dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --seed 123456 --duration-days 30 --verify-determinism

echo "==> Phase 2 population and needs scenario"
dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase2 --seed 123456 --duration-days 365

echo "==> Phase 3 full-year scenario"
dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase3 --seed 123456 --duration-days 365

echo "==> Phase 3 determinism"
dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase3 --seed 123456 --duration-days 30 --verify-determinism

echo "==> Phase 3 save/load equivalence"
dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase3 --seed 123456 --duration-days 365 --verify-save-load

echo "==> Phase 4 full-year economy"
dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase4 --seed 123456 --duration-days 365

echo "==> Phase 4 determinism"
dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase4 --seed 123456 --duration-days 365 --verify-determinism

echo "==> Phase 4 save/load equivalence"
dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase4 --seed 123456 --duration-days 365 --verify-save-load

echo "==> All checks passed."
