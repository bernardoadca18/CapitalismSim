#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_root"

godot_bin="${GODOT_BIN:-godot-mono}"
project="src/Game.Godot"
demo="$project/Data/demo.json"
scratch="$(mktemp -d)"
trap 'rm -f -- "$scratch/advanced.json" "$scratch/edited.json" "$scratch/guard.json" "$scratch/mid-shift.json" "$scratch/completed.json" \
  "$scratch/in-transit.json" "$scratch/delivered.json" "$scratch/production.json" "$scratch/published.json" "$scratch/site.json" \
  "$scratch/completed-site.json" "$scratch/pending-pool.json" "$scratch/settled-pool.json"; rmdir -- "$scratch"' EXIT

dotnet build "$project/Game.Godot.csproj" -c Debug --nologo
dotnet build src/Simulation.Headless -c Release --nologo
"$godot_bin" --headless --path "$project" --editor --import

# Day 29 → day 30 in Godot crosses payroll, rent and debt service.
"$godot_bin" --headless --path "$project" --quit-after 120 res://SimulationScreen.tscn -- --roundtrip "$repo_root/$demo" "$scratch/advanced.json" 1
continuous="$(dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase7 --load "$demo" --duration-days 31)"
resumed="$(dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase7 --load "$scratch/advanced.json" --duration-days 30)"

expected="$(sed -n 's/^  Canonical fingerprint: //p' <<< "$continuous")"
actual="$(sed -n 's/^  Canonical fingerprint: //p' <<< "$resumed")"
test -n "$expected"
test "$expected" = "$actual"
echo "Godot → headless state matches on day 60: $actual"

# Dispatch the same command used by the UI and verify that the CLI sees it.
"$godot_bin" --headless --path "$project" --quit-after 120 res://SimulationScreen.tscn -- --roundtrip "$repo_root/$demo" "$scratch/edited.json" 1 13
edited="$(dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase7 --load "$scratch/edited.json" --duration-days 1 | tr -d '\r')"
grep -q '^  Terminated contracts: 1$' <<< "$edited"
grep -q '^  Integrity valid: True$' <<< "$edited"
echo "The headless runner restored the contract terminated in Godot."

cp -- "$demo" "$scratch/guard.json"
if "$godot_bin" --headless --path "$project" --quit-after 120 res://SimulationScreen.tscn -- --roundtrip "$scratch/guard.json" "$scratch/guard.json" 1 >/dev/null 2>&1; then
  echo "The editor accepted saving over its source snapshot." >&2
  exit 1
fi
cmp -- "$demo" "$scratch/guard.json"
echo "The original snapshot is preserved."

# Open the playable scene, resume a saved shift, buy from the market, and rest.
"$godot_bin" --headless --path "$project" --quit-after 120 -- --play-loop \
  "$repo_root/$project/Data/first-shift.json" "$scratch/mid-shift.json" "$scratch/completed.json"
completed="$(dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase10 --load "$scratch/completed.json" --duration-days 0 | tr -d '\r')"
grep -q '^  Terminated contracts: 1$' <<< "$completed"
grep -q '^  Provisions for household #[0-9]\+: 0 available, 1 consumed$' <<< "$completed"
grep -q '^  Supply accounting valid: True$' <<< "$completed"
grep -q '^  Integrity valid: True$' <<< "$completed"
echo "The headless runner restored the completed shift and the consumed provision."

# Run the driving route and collision checks on real physics frames.
driving="$("$godot_bin" --headless --path "$project" --fixed-fps 60 --quit-after 900 -- --drive-loop)"
grep -q '^Drive loop completed:' <<< "$driving"
printf '%s\n' "$driving"

# Exercise both paid professions, restore an in-transit batch, and unload after driving.
working="$("$godot_bin" --headless --path "$project" --fixed-fps 60 --quit-after 600 -- --work-loop \
  "$scratch/in-transit.json" "$scratch/delivered.json")"
grep -q '^Profession loop completed:' <<< "$working"
printf '%s\n' "$working"
delivered="$(dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase12 --load "$scratch/delivered.json" --duration-days 0 | tr -d '\r')"
grep -q '^  Terminated contracts: 2$' <<< "$delivered"
grep -q '^  Personal account balances: 41000 USD$' <<< "$delivered"
grep -q '^  Warehouse stock: 3, in transit: 0$' <<< "$delivered"
grep -q '^  Unsold stock: 9$' <<< "$delivered"
grep -q '^  Supply accounting valid: True$' <<< "$delivered"
grep -q '^  Integrity valid: True$' <<< "$delivered"
echo "The headless runner restored two paid shifts and the warehouse and retail balances."

# Settle licenses, payroll, distribution and a limited acquisition through Godot.
studio="$("$godot_bin" --headless --path "$project" --quit-after 120 -- --studio-loop \
  "$scratch/production.json" "$scratch/published.json")"
grep -q '^Studio loop completed:' <<< "$studio"
printf '%s\n' "$studio"
published="$(dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase13 --load "$scratch/published.json" --duration-days 0 | tr -d '\r')"
grep -q '^  Terminated contracts: 5$' <<< "$published"
grep -q '^  Studio releases: 3, royalties: 4500$' <<< "$published"
grep -q '^  Studio owns comic adaptation rights: True$' <<< "$published"
grep -q '^  Supply accounting valid: True$' <<< "$published"
grep -q '^  Integrity valid: True$' <<< "$published"
echo "The headless runner restored the studio releases and acquired comic adaptation rights."

# Resume a building site, lease and renovate the home, and sell a supplier depot.
construction="$("$godot_bin" --headless --path "$project" --quit-after 120 -- --construction-loop \
  "$scratch/site.json" "$scratch/completed-site.json")"
grep -q '^Construction loop completed:' <<< "$construction"
printf '%s\n' "$construction"
completed_site="$(dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase14 --load "$scratch/completed-site.json" --duration-days 0 | tr -d '\r')"
grep -q '^  Property sales: 4 ' <<< "$completed_site"
grep -q '^  Construction lot A: Residential, improvements: 2$' <<< "$completed_site"
grep -q '^  Construction lot B: Commercial, improvements: 1$' <<< "$completed_site"
grep -q '^  Construction materials used: 11, supplier depot: True$' <<< "$completed_site"
grep -q '^  Supply accounting valid: True$' <<< "$completed_site"
grep -q '^  Integrity valid: True$' <<< "$completed_site"
echo "The headless runner restored the finished buildings, property sales and material balances."

# Trade, restore an open protection contract, and settle two mortgage tranches.
securities="$("$godot_bin" --headless --path "$project" --quit-after 120 -- --securities-loop \
  "$scratch/pending-pool.json" "$scratch/settled-pool.json")"
grep -q '^Securities loop completed:' <<< "$securities"
printf '%s\n' "$securities"
settled_pool="$(dotnet run --project src/Simulation.Headless -c Release --no-build -- \
  --phase15 --load "$scratch/settled-pool.json" --duration-days 0 | tr -d '\r')"
grep -q '^  Portfolio: shares 1, senior 1, junior 1$' <<< "$settled_pool"
grep -q '^  Pool settlement: senior 29400, junior 1600, investor 3100, protection 7500$' <<< "$settled_pool"
grep -q '^  Supply accounting valid: True$' <<< "$settled_pool"
grep -q '^  Integrity valid: True$' <<< "$settled_pool"
echo "The headless runner restored the portfolio, priority payments and protection payout."
