# Godot frontend

Open `src/Game.Godot/project.godot` in Godot 4.7.2 .NET with the .NET 10
SDK installed. Run the main scene with **F5**. The in-project
`Game.Godot.sln` is used for C# editing. The root solution remains the
entry point for headless development.

## Play the first shift

Move with **WASD**, look with the **mouse**, and start at the job board
ahead of the house. Choose the warehouse shift with **E** or the courier
shift with **Q**. The board shows wages and whether supplies are available.
At each work stop, press **E** on foot to interact.

- **Warehouse**. Collect inputs at **EXPEDIÇÃO**, left of the warehouse,
  and process them at the **ARMAZÉM** counter. The batch stays at dispatch
  until collected for delivery.
- **Courier**. Park by **EXPEDIÇÃO**, step out, and load the car. Drive
  across to **RECEPÇÃO**, right of the market, park and unload. The delivered
  goods enter the market's stock when unloaded.

Completing a shift advances the day, runs payroll, and closes the daily
contract. The market also receives ordinary background production from
its regular employee. You can buy a provision or keep the wage. The next
day uses one provision if available. Resting at home advances the day
when you have no open shift.

The district is a temporary test map. Press **F** next to a car door to
drive. **W** accelerates, **S** slows down and switches to reverse, **A/D**
steer, and **Space** brakes. Stop and press **F** to step out on a clear
side. At dispatch and receiving, park within reach of the marked stop and
approach it on foot.

Press **Esc** to open the menu. **Salvar cópia…** and **Carregar partida…**
preserve the clock, employment, balance, market stock, provisions and any
work in progress. Opening a save places the character and test car back
at their starting positions with any saved cargo still loaded. **Encerrar
turno** cancels unfinished work and returns loaded goods to dispatch.
Earlier saves open with their original set of systems.

## Run a studio

Press **B** while on foot to open the studio panel. Earn 200 USD to fund
its separate treasury. Choose a game or a comic, then make an original
work or adapt **Marés de Ferro**. Starting the project hires the creator
through payroll. Advance days from the panel or work other shifts in the
district. Once ready, release through the distributor while any license
is valid. A licensed release pays 15% royalties, in addition to the
upfront license fee.

Between projects, you can buy **Oficina Nacre** with studio funds. The
deal includes comic adaptation rights. Game adaptations still need a
license. The studio and its projects are saved with the rest of the
world.

## Run a construction company

Press **C** while on foot to open **Obras**. Found the construction
company with 300 USD from your wallet. Buy a plot through the panel,
select a house or shop, order the materials and hire the crew. Advance a
day from the panel or complete shifts elsewhere in the district. An
active crew is on payroll even when materials are short. You can release
the crew and rehire it when work can continue.

Lease a finished house to the builder's household or sell it. A vacant
house or shop can be renovated for a higher sale offer. Sell a finished
shop to the materials company to open a depot and increase daily
restocking. The temporary map shows the site and finished building.
The save preserves the site, crew and stock, alongside the studio and
other progress.

## Use the brokerage

Press **M** while on foot. Use wages from a shift to buy shares in
**Pedra Alta Materiais**, a senior or junior mortgage-backed unit, or
junior CDS protection. Each order displays the dealer's buy and sell
quote and settles against your wallet. The share quote follows the
supplier's treasury. Material purchases and a depot purchase can change
that treasury and therefore the share quote.

The pool combines two financed properties. Follow payments and arrears
until day 18. At maturity, actual mortgage cash goes first to senior
holders, then to junior holders. The CDS has a 20 USD premium and pays
up to 75 USD of junior losses from segregated collateral. The save
preserves holdings and settlement. To regenerate the demo:

```bash
dotnet run --project src/Simulation.Headless -c Release -- \
  --phase15 --seed 123456 --duration-days 0 --save src/Game.Godot/Data/markets.json
```

## Inspect the economy

Open `SimulationScreen.tscn` in the editor and run it with **F6**. This
scene opens the included economy at day 29, just before payroll, debt
service and rent. **Avançar 1 dia** shows their effect on company cash and
the balance of the world. Select a contract to **Encerrar vínculo** using
the same command dispatcher as the CLI. **Abrir save…** loads a domain
snapshot. **Salvar cópia…** writes to the chosen file and preserves the
snapshot that was opened.

The demo is the Phase 7 domain scenario with seed `123456`. To
regenerate it from the repository root:

```bash
dotnet run --project src/Simulation.Headless -c Release -- \
  --phase7 --seed 123456 --duration-days 29 --save src/Game.Godot/Data/demo.json
```

The frontend registers the same production systems as the CLI. The
Phase 8 liquidity shock and contract rotations are external inputs
specific to its headless stress runner.

## Verify the round trip

Run the separate integration check from Bash. Set `GODOT_BIN` to the
Godot .NET executable if `godot-mono` is outside the shell PATH.
On Windows, use the console executable from the .NET distribution.

```bash
bash scripts/verify-godot.sh
```

The check loads the demo in Godot, advances it through day 30, and
saves. The CLI advances the resulting snapshot to day 60 and compares
it with a continuous headless run. The check also verifies a
termination dispatched by Godot and tests the source-file protection.
The playable scene check saves and reloads an active shift, completes
payroll, checks the wallet and stock after a purchase, and advances to
day 2. The CLI verifies the resulting contract, provisions and ledger.
The driving check uses Godot physics to drive to work, exit and complete
a paid shift. It also exercises reverse steering, braking, collisions
and blocked car doors.
The professions check produces a batch, saves with goods in transit,
restores the load, and drives to the market to unload. The CLI verifies
both payroll settlements and the resulting inventories.
The studio check earns the founding capital, restores a project during
production, launches both media formats, buys the studio with comic
rights, and releases a comic based on the acquired rights. The CLI
verifies the release count, royalty total and rights ownership.
The construction check restores a part-built house, collects rent,
renovates and sells the house, then sells a finished shop to the supplier.
The CLI verifies both titles, materials used and the supplier depot.

## Optional Godot AI connection

Enable the Godot AI editor add-on in this project and open its dock to
check the connection and port settings. Keep the add-on and attached
client on compatible versions. The CLI integration check runs directly
through Godot, so you can verify the frontend while the MCP session is
disconnected. See [Godot AI setup](https://github.com/hi-godot/godot-ai#quick-start).
