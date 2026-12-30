# Handoff

For continuing work on BadDerelict itself. State on 30 December 2026, after the app window and the motherships of all four yards, unarmed and armed, were added, followed by dropships, escape pods and wheeled vehicles. Read `README.md` first: it covers the commands, the ships, the exported files and the code layout. This file holds what the README does not: what is unproven, what to do next, and what will bite you.

## Where things stand

Four shipyards work. These ships have walkable interiors: Overtime, Halvorn `bulk` and `lifter`, about a quarter of the assembled Halvorn warships, `monolith`, two motherships from every yard (`--design mothership` with `--class freighter` or, armed, `--class warship`), and a dropship from every yard (`--class dropship`). A mothership can be asked for a parked dropship (`--dropship`) and for escape pods (`--pods`). Every yard also builds three wheeled vehicles (`--class vehicle`): scout, rover and hauler.

The app window (`src/BadDerelict.App`) shows a ship, changes its seed and lets you walk inside with doors, lifts and ladders. It was tried by hand on Windows 10 with an RTX 3080, where the heaviest ship takes about 11 ms per frame. The command line tool and the tests run on Windows too.

The motherships are finished as asked. Checked so far:

- Grubb: `check` passes on seeds 1 to 120. Kestrane, Choir and Halvorn: the same checks pass on seeds 1 to 150. That means every room and marker is reached on foot by a normal and a broad body, and a 13 x 9.4 x 4.4 m box flies out of the hangar.
- Dropships: seeds 1 to 300 of every yard fit the hangar box, have a closed skin and can be walked from cockpit to ramp. Escape pods: on 100 seeds of each of the eight kinds of mothership every pod has a free way out.
- Vehicles: seeds 1 to 60 of all twelve kinds. Each fits the hangar box and stands on its wheels; no tyre touches anything at full lock and full travel; doors swing free; the cabin is closed, heads fit, and the driver sees the road.
- Armed ones: the same checks on seeds 1 to 150 of every yard, plus no fixed gun aimed at its own ship. One of 2,460 tests failed: on Choir seed 84 a single ray slips through a seam under a millimetre wide beside the hangar. It is not a visible hole.
- All 2,636 tests pass on Windows. The first 241 also passed on Linux; the newer ones have not been run there.
- The exported files have no glTF validator errors.
- 133 exports of older ships, Grubb's mothership included, were byte-identical before and after the other yards got theirs. Another 104 ships, 12 freighter motherships of every yard included, were byte-identical before and after the armed ones. The 152 ships compared for the dropships and pods, armed motherships included, were identical too, and so were 200 for the vehicles, dropships and pods included.

## Not proven yet

- Grubb's mothership has a side window that looks straight at armour on a few seeds (40 and 52 of the first 150). It was like that before and was left alone, because existing ships must not change.
- The new motherships have not been through a glTF validator. They use the same exporter as Grubb's.
- No export of the mothership has been opened in a game engine.
- The app has only been run on that one PC: not on Linux or macOS, and not on a weak graphics card.
- The single-file Windows build from `dotnet publish` runs on that PC, but has not been tried on one without .NET.
- Turrets are part of the hull mesh. They have sockets, but nothing turns.
- The way out of the hangar is tested with a box of the default craft's size. The dropships are tested to stay inside that box, but none was flown out.
- A parked dropship has its engines lit, like every other ship.
- No vehicle has been driven in a game. Wheel data, limits and node nesting are tested, their feel is not. Mass, springs and engine power are left to the game.
- In the app a vehicle has no occlusion inside its cabin, so it looks a little flatter there than in the path tracer.
- The broad test body is 1 m across and 2.1 m tall. Larger characters may not fit through doors (1.3 m at the narrowest, 2.4 m high).
- The walk from bridge to armoury is 46 to 52 m by the stairs. The lift is shorter but was not measured.

## Do next

This is for developing BadDerelict itself on the owner's Windows PC.

Pick the next piece of work with the owner. None of these has been started or designed:

| Work | Why, and what is already there |
|---|---|
| Noor Interchange export | The studio's shared format: a `.noor.json` manifest, and markers in `extras.noor`. The exporter writes its own `.json` and plain `extras` for now. The owner put this off until after the app window. Add it next to what exists; the node names stay |
| Choosing parts in the app | The window lists what a ship is built from but cannot change it. The options are only known inside `Choose(...)` and in its error messages, so Core has to offer them first |
| More variety in the other yards | Apart from the motherships, Kestrane, Choir and Grubb still have one shape per class. Follow `HalvornFleet` or a mothership: menus of parts, picked by the seed |
| Space stations | Can reuse hull, parts, planner and furnishing. Needs its own kind of family, since `ShipClass` only knows fighter, freighter, warship, dropship and vehicle |
| Derelicts | Damage applied to existing ships: holes, missing plates, dead lights, blocked routes. `MeshBuilder.Subtract` cuts boxes only, and `Walker` can prove that a wreck is still passable |
| Escape pods for other ships | Only motherships have them, because only they have named rooms and planned corridors. `Planner.Pods` takes any corridors whose ends touch the flank |
| Editor | On top of the app window |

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

The full test run takes several minutes. Add `--filter FullyQualifiedName~MothershipTests` for the motherships alone (a few minutes).

`--shot` lets you see what the app draws without touching it:

```bash
dotnet run -c Release --project src/BadDerelict.App -- --walk bridge --shot out/bridge.png
```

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

- `BadDerelict.Core` has no third-party packages and should stay that way. Graphics and window code belong in `Viewport` and `App`.
- Avalonia uses GLES 3.0 (ANGLE) on Windows and desktop GL elsewhere. Shaders have to compile as both.
- In the app, lamps light only their own room. That is what keeps light from leaking through walls, and why an open doorway shows a hard edge.
- `RoomLighting.MaxLamps` and `MAX_LAMPS` in the shader must match.
- Lift cars that are part of a room's mesh cannot move, so those lifts fade to black and jump. Only crewed ships have a real car.
- Numbers in text: parse with the invariant culture. This PC writes 9,4 for 9.4, and a test guards it.

- New behaviour for crewed ships hangs on `InteriorModel.Crew > 0`. Without that condition you change every older ship.
- One extra or missing random call moves everything after it. Give new features their own `rng.Fork("name")`.
- `Shapes.Block` has no underside. Use `Beam` for anything seen from below.
- `Must(...)` in `CrewedRooms.cs` throws if a required station does not fit. That is deliberate: a missing locker is worse than an error. Check many seeds after changing room sizes or furniture.
- `Body.Clear` has to stay at least half a `Walker` cell larger than `Body.Radius`, or furniture leaves gaps that the walk test cannot pass.
- Node names of the mothership are a promise to games. The README lists them and a test guards them.
- Detail levels rerun the same build with `MeshBuilder.MinSize` set. Never skip random calls or solids by detail level: positions would drift apart.
- A new yard's mothership derives from `MothershipYard`: override `Shape()`, call `Plan`, build the hull around the measures it returns, then `AtGate` and `Rooms`. Leave `mothership` out of `SeedDesigns`, or plain seeds change. `MothershipTests` picks up the new yard by itself; its slot for the front has to be called `nose` (or be named in `HangarFollowsTheCraft`).
- An armed mothership derives from the unarmed one of its yard and borrows its helpers. Changing a helper changes both, so compare exports before and after. The armed ones draw from their own random stream (`war` in `MothershipYard`).
- Long Choir and Kestrane parts far ahead easily end up in front of a gun near the stern. Turn or raise the gun; `GunsPointAwayFromTheShip` tells you which one.
- A dropship derives from `DropshipYard`: `Choose`, `Plan`, build the skin around the cabin, then `Rooms`. The cabin is fixed (`DropshipPlan`), and the skin is close around it: the corners of the floor and ceiling poke through first. Keep things beside the hull behind z = 1.8, because the side windows (around z 2.75) cut their view free. `SmallCraftTests` finds all of this.
- Whatever a mothership's yard puts beside the house between z -8 and -12 can block escape pods. Where a part would, it moves only `if WithPods`, so ships without pods stay as they were. `PodsFlyFree` checks the whole way out.
- An escape pod's cabin is an ordinary room, but its geometry travels with the pod. Anything new that draws or exports rooms has to ask `InteriorModel.PodOf`.
- `Visitor` copies a dropship's interior into the mothership's. A new list in `InteriorModel` has to be copied there too.
- A vehicle derives from `VehicleYard` and is built in `BuildScout`, `BuildRover` and `BuildHauler`. It does not use `RoomBuilder` or `Planner`: `BodyShell` cuts doors and windows out of the hull and makes the lining. Its doors and wheels are `Mover`s, and `InteriorModel.PoseOf` is the only place that knows how they move.
- `Surf.Clear` is only see-through in rooms and moving parts, not in the hull. Window panes belong in the lining.
- Anything bolted beside a vehicle's cabin starts at the skin (`Flank`), or it shows inside. Low bonnets and dashboards matter more than they look: `CabinIsClosedAndHasAView` measures what the driver sees. Set `VEHICLE_SEEDS` to test more than 16 seeds of each kind.
- The tower's side windows are low, at y 4.4. Roofs and armour beside it have to stay below about 3.75 or well away from it. `WindowsAreNotCovered` checks this.
- The walls around the tower rooms are thin. Recessed bays there need a small `BayDepth`, or they open into the rooms.
- Rendering a room can take half a minute. For geometry checks use `check`, not pictures.

## Git

Everything is on `claude/festive-thompson-xabgmm`, which is also the default branch; there is no `main` and no pull request. The repository is public, so keep private plans and paths out of it.
