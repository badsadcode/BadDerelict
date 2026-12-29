# BadDerelict

Procedural spaceships for games, from *Bad Ideas Works*. Engine-agnostic, written in C# / .NET 10, no third-party runtime dependencies.

![Halvorn monolith](docs/hero.jpg)

**Status: hulls, and the first ship you can walk through.** Interiors work for one design so far (`halvorn` freighter `bulk`). The editor, explore mode, stations and derelicts come next.

## Try it

Needs the .NET 10 SDK.

```bash
dotnet run -c Release --project src/BadDerelict.Cli -- lineup --seed 7
```

```bash
dotnet run -c Release --project src/BadDerelict.Cli -- generate --family kestrane --class warship --seed 7
```

`help` lists every command and option. Results go to stdout as JSON, so scripts and AIs can drive it. `render` needs no GPU or window.

## What comes out

- `.glb`: one mesh, one primitive per material, embedded PBR textures, sockets as empty nodes (`socket_engine_3`, ...).
- `.json`: sockets, windows and reserved deck space.
- Metres, +Y up, +Z towards the bow.

Without an interior, windows are framed glowing panels. With one, many of them become real holes.

## Interiors

![Rooms aboard Overdue Inspection](docs/interior.jpg)

![Looking in from outside](docs/look-in.jpg)

```bash
dotnet run -c Release --project src/BadDerelict.Cli -- generate --family halvorn --class freighter --design bulk --interior
```

| Command | Gives you |
|---|---|
| `tour` | One picture per kind of room, or `--room bridge,galley,42` |
| `render --room captain` | A view inside one room; `--eye x,y,z --at x,y,z` for any other spot |
| `plan` | [Deck plans](docs/plan.svg) as SVG |
| `rooms` | Room list with ids, sizes and positions |
| `check --interior` | Walks the ship and reports what cannot be reached |

Rooms and hull share one space: the hull is carved out around the rooms, and a window is a tunnel through both. Windows whose view is blocked by outside machinery stay painted.

In the `.glb`, every room is its own node (`interior/room_12_galley`) so an engine can cull or stream it, with its lights (`KHR_lights_punctual`) and slots (`slot_bunk_7`, `slot_loot_12`, ...) as children. A slot's local +Z is the direction a user faces or a prop looks. The `.json` adds rooms, doors, ladders, lift stops and box collision.

Doors are open doorways: position, size and direction are data, and the game supplies the moving leaf. Lift cars are part of the room mesh for now.

## The shipyards

![Halvorn layouts](docs/halvorn.jpg)

![The other three yards](docs/lineup.jpg)

| Key | Yard | Character |
|---|---|---|
| `grubb` | Grubb & Daughters Haulage Yards | Working ships. Everything bolted on the outside. |
| `kestrane` | Kestrane Arsenal | Predators. Knife edges, raked forward. |
| `choir` | The Luminal Choir | Grown, not built. Some parts float. |
| `halvorn` | Halvorn Deep Yards | Armour slabs over exposed machinery. Heavy, tired, enormous. |

Each builds a `fighter`, `freighter` and `warship`. The seed varies proportions, detailing, equipment and fleet paint; in the first three yards the basic design of each class is fixed.

`halvorn` works differently: the seed also picks a layout, bridge type and drive type. Choose a layout yourself with `--design`:

| Class | Designs |
|---|---|
| warship | `monolith`, `overbite`, `broadtail`, `sponson`, `ram` |
| freighter | `bulk`, `lifter`, `carousel` |
| fighter | `gunboat` |

```bash
dotnet run -c Release --project src/BadDerelict.Cli -- lineup --family halvorn --look space --seed 4
```

## Where things live

| Path | Purpose |
|---|---|
| `Core/Geometry` | Mesh builder, solids, sweeps, deterministic RNG |
| `Core/Hulls` | `Hull` is a lofted surface, `Cell` a rectangle of it, `Dressing` turns cells into plates, bays, vents and exposed guts |
| `Core/Parts` | Engines, turrets, windows, machinery |
| `Core/Families` | One file per shipyard; ship designs live here |
| `Core/Interiors` | `Planner` decides where rooms go, `RoomBuilder` makes walls and cuts the hull, `Furnisher` fills rooms, `Walker` checks the result on foot |
| `Core/Materials` | Palettes and procedural textures |
| `Core/Export` | glTF, JSON, PNG |
| `Render` | CPU path tracer used for previews and geometry checks |

To add a shipyard, subclass `Family` and list it in `Family.All`. Run `badderelict check` afterwards: it catches inside-out faces, which look fine here and vanish in a game engine.

> Studio motto #001: Code shall remain understandable to whichever AI inherits this mess.
