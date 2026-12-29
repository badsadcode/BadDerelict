# BadDerelict

Procedural spaceships for games, from *Bad Ideas Works*. Engine-agnostic, written in C# / .NET 10, no third-party runtime dependencies.

![Fleet lineup](docs/lineup.jpg)

**Status: hull study.** Exteriors only. Interiors, the editor, explore mode, stations and derelicts come next.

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

Windows are currently framed glowing panels at the eye height of a reserved deck. They are not yet cut through the hull.

## The shipyards

| Key | Yard | Character |
|---|---|---|
| `grubb` | Grubb & Daughters Haulage Yards | Working ships. Everything bolted on the outside. |
| `kestrane` | Kestrane Arsenal | Predators. Knife edges, raked forward. |
| `choir` | The Luminal Choir | Grown, not built. Some parts float. |

Each builds a `fighter`, `freighter` and `warship`. The seed varies proportions, detailing, equipment and fleet paint; the basic design of each class is fixed for now.

## Where things live

| Path | Purpose |
|---|---|
| `Core/Geometry` | Mesh builder, solids, sweeps, deterministic RNG |
| `Core/Hulls` | `Hull` is a lofted surface, `Cell` a rectangle of it, `Dressing` turns cells into plates, bays and vents |
| `Core/Parts` | Engines, turrets, windows, machinery |
| `Core/Families` | One file per shipyard; ship designs live here |
| `Core/Materials` | Palettes and procedural textures |
| `Core/Export` | glTF, JSON, PNG |
| `Render` | CPU path tracer used for previews and geometry checks |

To add a shipyard, subclass `Family` and list it in `Family.All`. Run `badderelict check` afterwards: it catches inside-out faces, which look fine here and vanish in a game engine.

> Studio motto #001: Code shall remain understandable to whichever AI inherits this mess.
