# Handoff

For continuing work on BadDerelict itself. State on 30 December 2026; the code is that of commit `8be1965`. Read `README.md` first: it covers the commands, the ships, the exported files and the code layout. This file holds what the README does not: what is unproven, what to do next, and what will bite you.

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

This is for developing BadDerelict itself on the owner's Windows PC.

First, once:

1. Install the .NET 10 SDK, then run the tests. They have only ever run on Linux, so a failure here may be a Windows difference and not a broken ship. Find out which before changing anything.
2. Generate and render one mothership (commands below) to confirm that the whole chain works.

Then pick the next piece of work with the owner. None of these has been started or designed:

| Work | Why, and what is already there |
|---|---|
| App window with explore mode | Suggested first. Until now there was only a command line, developed on a machine without a GPU or screen. The app should show a ship, change seed and parts, and let you walk inside. Ready to use: `Family.Build`, `ship.Parts` and `--parts` for the menus, `Interior.Solids` and `Walker` for collision, `Movers` for doors and lift, detail levels for speed. `BadDerelict.Core` has no third-party packages and should stay that way; the app can be its own project |
| More variety in the other yards | Kestrane, Choir and Grubb's older ships still have one shape per class. Follow `HalvornFleet` or `GrubbMothership`: menus of parts, picked by the seed |
| Space stations | Can reuse hull, parts, planner and furnishing. Needs its own kind of family, since `ShipClass` only knows fighter, freighter and warship |
| Derelicts | Damage applied to existing ships: holes, missing plates, dead lights, blocked routes. `MeshBuilder.Subtract` cuts boxes only, and `Walker` can prove that a wreck is still passable |
| Editor | Best after the app window, on top of it |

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
dotnet run -c Release --project src/BadDerelict.Cli -- render --family grubb --class freighter --design mothership --seed 8 --look space --out out/ship.png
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
