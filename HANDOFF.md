# Handoff

State on 30 December 2026, at commit `8be1965`. Read `README.md` first: it covers the commands, the ships, the exported files and the code layout. This file holds what the README does not: what is unproven, what to do next, and what will bite you.

## Where things stand

Four shipyards work. These ships have walkable interiors: Overtime, Halvorn `bulk` and `lifter`, about a quarter of the assembled Halvorn warships, `monolith`, and the new mothership (`--family grubb --class freighter --design mothership`).

The mothership is the newest work and is finished as asked. Checked so far:

- `check` passes on seeds 1 to 120: every room and marker is reached on foot by a normal and a broad body, and a 13 x 9.4 x 4.4 m box flies out of the hangar.
- All 241 tests pass (on Linux).
- The exported files have no glTF validator errors.
- 110 exports of older ships were byte-identical before and after it was added.

## Not proven yet

- No export of the mothership has been opened in a game engine.
- The Windows build has never been run on Windows by the author. It was cross-compiled on Linux.
- The hangar was tested with a box, not with a real craft model.
- The broad test body is 1 m across and 2.1 m tall. Larger characters may not fit through doors (1.3 m at the narrowest, 2.4 m high).
- The walk from bridge to armoury is 46 to 52 m by the stairs. The lift is shorter but was not measured.

## Do next

1. Build it here, run the tests, and make one mothership (commands below).
2. Import the `.glb` into the target engine. Look at scale, lights, glass, and which way markers face (+Z). Check that `extras` arrive: they hold how doors and lifts move.
3. Open `door_*`, `hangar_door_*` and `lift_car` from that data. The files contain no animation.
4. Load `_collision.glb`: `collision_hull` as a triangle mesh, the rest as boxes or convex shapes. Walk from `crew_quarters_spawn_1` to `hangar_ramp_1`.
5. Put the real craft on `hangar_dock_1` and fly it out. If its size differs, use `--parts craft=LENGTHxWIDTHxHEIGHT`.
6. Fix here, in the generator, whatever that turns up. Do not patch exported files by hand.

Wanted later, not started: a real app window with an explore mode, an editor, space stations, derelicts, and seeds that change the shape of the other three yards as much as they change Halvorn warships and the mothership. Ask the owner which comes first.

## Commands

```bash
dotnet test tests/BadDerelict.Tests -c Release
```

```bash
dotnet run -c Release --project src/BadDerelict.Cli -- generate --family grubb --class freighter --design mothership --seed 8 --out out
```

```bash
dotnet run -c Release --project src/BadDerelict.Cli -- check --family grubb --class freighter --design mothership --seed 8
```

```bash
dotnet publish src/BadDerelict.Cli -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o out/win
```

The full test run takes several minutes. Add `--filter FullyQualifiedName~MothershipTests` for the mothership alone (under a minute).

## Rules the owner has set

- Do not change ships that exist unless asked. Add new ones.
- A seed has to change the outline of a ship, not only its small details.
- No boxes-and-cones designs.
- Nothing specific to one game in the generator.
- Code stays understandable to whoever inherits it.

## Proving that old ships did not change

Tests do not catch a ship that merely looks different. Before touching shared code (`Geometry`, `Hulls`, `Parts`, `Interiors`, `Export`), build the old commit in a separate worktree. Export the same ships with both builds and compare the file hashes:

```bash
git worktree add ../badderelict-old 8be1965
```

```bash
dotnet run -c Release --project ../badderelict-old/src/BadDerelict.Cli -- generate --family halvorn --class warship --seed 7 --interior auto --tex 16 --out out/old
```

Cover every family and class with a few seeds, and every design that `list` shows. Make both sets on the same machine: floating-point results can differ between systems. This check caught a broken lights extension that the tests had missed.

## Things that will bite you

- New behaviour for crewed ships hangs on `InteriorModel.Crew > 0`. Without that condition you change every older ship.
- One extra or missing random call moves everything after it. Give new features their own `rng.Fork("name")`.
- `Shapes.Block` has no underside. Use `Beam` for anything seen from below.
- `Must(...)` in `CrewedRooms.cs` throws if a required station does not fit. That is deliberate: a missing locker is worse than an error. Check many seeds after changing room sizes or furniture.
- `Body.Clear` has to stay at least half a `Walker` cell larger than `Body.Radius`, or furniture leaves gaps that the walk test cannot pass.
- Node names of the mothership are a promise to games. The README lists them and a test guards them.
- Detail levels rerun the same build with `MeshBuilder.MinSize` set. Never skip random calls or solids by detail level: positions would drift apart.
- Rendering a room can take half a minute. For geometry checks use `check`, not pictures.

## Git

Everything is on `claude/festive-thompson-xabgmm`, which is also the default branch; there is no `main` and no pull request. The repository is public, so keep private plans and paths out of it.
