# BadDerelict

Procedural spaceships for games, from *Bad Ideas Works*. Engine-agnostic, written in C# / .NET 10, no third-party runtime dependencies.

![Halvorn monolith](docs/hero.jpg)

**Status: hulls, assembled warships, interiors for some of them, wheeled vehicles, and a window to look at all of it and walk inside.** The editor, stations and derelicts come next.

## Look and walk around

![A mothership in the app, from outside and on the bridge](docs/app.jpg)

Needs the .NET 10 SDK and a graphics card with OpenGL 3.3 or GLES 3.0. Tried on Windows only.

```bash
dotnet run -c Release --project src/BadDerelict.App
```

Pick a shipyard, class, design and seed on the left. Ships with rooms can be walked through.

| | Outside | Inside |
|---|---|---|
| Mouse | Drag to turn, right-drag to move, wheel to zoom, double-click to centre | Click to look around, Esc to free the pointer |
| Keys | Page Up and Page Down for the previous and next seed | WASD to walk, Shift to run, E and Q for lifts and ladders, Esc to leave. At a [vehicle](#vehicles): E to get in and out, Q for the next seat |

It starts with the ship given by `--family`, `--class`, `--design`, `--seed` and `--parts`, which work as on the command line. `--walk` starts inside, `--walk bridge` in a certain room, `--gate` opens the hangar doors, `--ramp` lowers a dropship's ramp, `--dropship` and `--pods` add [small craft](#dropships-and-escape-pods) to a mothership, and `--launch` sends her pods off. For vehicles, `--doors` opens the doors, `--steer` and `--bounce` (-1 to 1) move the wheels, and `--walk seat` sits down at the wheel. `--shot file.png` saves the picture and quits.

## Command line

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
- The [mothership](#mothership) also comes with levels of detail and a collision file.
- Metres, +Y up, +Z towards the bow.

Without an interior, windows are framed glowing panels. With one, many of them become real holes.

## Interiors

![Hangar of the monolith warship, seen from outside](docs/bay.jpg)

![Rooms aboard Weight of Evidence, Bill of Lading and Overtime](docs/interiors.jpg)

| Ship | Select with | Inside |
|---|---|---|
| Overtime | `--family grubb --class freighter` | Small crew. Two decks in the head, a tower with captain and bridge, and a long tube through the truss to the reactor |
| Mothership | `--design mothership` with `--class freighter` or `--class warship` and any `--family` | Home for a crew of up to eight, with a dropship hangar. Built to be played in: see [below](#mothership) |
| Dropships | `--class dropship` with any `--family` | Cockpit, a troop bay with eight seats and a ramp to walk out on: see [below](#dropships-and-escape-pods) |
| Vehicles | `--class vehicle` with any `--family` | A cabin with seats, controls and doors: see [below](#vehicles) |
| Overdue Inspection | `--family halvorn --design bulk` | Three crew decks over cargo halls ([rooms](docs/interior.jpg), [from outside](docs/look-in.jpg)) |
| Bill of Lading | `--family halvorn --design lifter` | Crew in the nose, reactor in the stern, a cargo passage between them |
| Assembled warships | `--family halvorn --class warship` | Hangar, engine room, two or three crew decks and a bridge, on hulls big enough to hold them: roughly one seed in four. `survey` lists which |
| Weight of Evidence | `--family halvorn --class warship --design monolith` | Fighter hangar open to both flanks, three crew decks above it, a shaft up to the bridge. Only the middle of the ship is inhabited; the rest is painted windows |

```bash
dotnet run -c Release --project src/BadDerelict.Cli -- generate --family halvorn --class freighter --design bulk --interior
```

| Command | Gives you |
|---|---|
| `tour` | One picture per kind of room, or `--room bridge,galley,42` |
| `render --room captain` | A view inside one room; `--eye x,y,z --at x,y,z` for any other spot |
| `plan` | [Deck plans](docs/plan.svg) as SVG |
| `list` | Which designs have interiors |
| `rooms` | Room list with ids, sizes and positions |
| `check --interior` | Walks the ship and reports what cannot be reached |

Rooms and hull share one space: the hull is carved out around the rooms, and a window is a tunnel through both. Windows whose view is blocked by outside machinery stay painted.

In the `.glb`, every room is its own node (`interior/room_12_galley`) so an engine can cull or stream it, with its lights (`KHR_lights_punctual`) and slots (`slot_bunk_7`, `slot_loot_12`, ...) as children. A slot's local +Z is the direction a user faces or a prop looks. The `.json` adds rooms, doors, ladders, lift stops and box collision.

Doors are open doorways: position, size and direction are data, and the game supplies the moving leaf. Lift cars are part of the room mesh for now. The hangar's launch openings are likewise just open (`launchOpening` in the `.json`): the energy field is yours to draw. Parked fighters are part of the hangar mesh, each with a `slot_fighter` where a pilot would board.

A whole warship interior is heavy: about 1.3 million triangles and 100 MB, with no LODs yet. Stream it by room.

## Mothership

![Motherships from Grubb, Kestrane, Choir and Halvorn, three seeds each](docs/motherships.jpg)

```bash
dotnet run -c Release --project src/BadDerelict.Cli -- generate --family grubb --class freighter --design mothership --seed 8
```

Every shipyard builds one: `--family grubb`, `kestrane`, `choir` or `halvorn`. It is a working ship of 100 to 150 m that a small crew lives on. The interior is always included and always complete: hangar, bridge with a star map for eight, armoury with eight lockers, workshop, clone bay with eight tanks, mess hall, quarters with eight beds, engine room, plus stores, life support, lounge, med bay, washroom and a captain's cabin. The seed mirrors the plan, turns the hangar and picks what is built around it. Rooms, markers and node names follow the same rules in every yard, so a game can treat them all alike; hull, colours and names are the yard's own.

![Nine seeds from Grubb](docs/mothership.jpg)

![The hangar open, from outside](docs/mothership-hangar.jpg)

![Rooms of the mothership](docs/mothership-rooms.jpg)

`--parts` pins what the seed would choose. In every yard:

| Slot | Options |
|---|---|
| `hangar` | `bow`, `port`, `starboard` |
| `craft` | Size of the visiting craft as length x width x height, default `13x9.4x4.4`. Hangar and gate grow or shrink with it |

The other slots depend on the yard. The first group of noses needs `hangar=bow`, the second one a hangar to the side.

| Yard | Slot | Options |
|---|---|---|
| Grubb | `nose` | `tusks`, `hood`, `bumper` / `snout`, `plough`, `cage`, `twin` |
| | `middle` | `rack`, `tanks`, `hull`, `booms` |
| | `stern` | `block`, `slab`, `stack`, `pods` |
| | `gear` | `sails`, `wings`, `crane`, `keel`, `arrays` |
| Kestrane | `nose` | `talons`, `shears`, `fangs` / `needle`, `fork`, `manta`, `hatchet` |
| | `middle` | `spine`, `outriggers`, `cells`, `ribs` |
| | `stern` | `wedge`, `claw`, `stack`, `fan` |
| | `wings` | `swept`, `canted`, `cross`, `keel`, `crown` |
| Choir | `head` | `petals`, `mandibles`, `hood` / `beak`, `horns`, `lure`, `veil` |
| | `stem` | `eggs`, `ribs`, `vine`, `tendrils` |
| | `heart` | `star`, `trio`, `lantern`, `bloom` |
| | `growth` | `thorns`, `fins`, `halo`, `fan`, `feathers` |
| Halvorn | `nose` | `jaws`, `horns`, `visor` / `wedge`, `hammer`, `split`, `ram` |
| | `armour` | `terraces`, `ridge`, `shoulders` |
| | `middle` | `keel`, `outriggers`, `carousel`, `magazines` |
| | `stern` | `bank`, `cross`, `keep`, `cans` |
| | `gear` | `radiators`, `pontoons`, `masts`, `fins` |

### Armed

![Armed motherships from Grubb, Kestrane, Choir and Halvorn, three seeds each](docs/motherships-armed.jpg)

```bash
dotnet run -c Release --project src/BadDerelict.Cli -- generate --family halvorn --class warship --design mothership --seed 6
```

`--class warship` builds the mothership for a fight, up to 170 m long. Rooms, markers, node names, `hangar` and `craft` work exactly as above. Hull and weapons are different, and so are the slots:

| Yard | Slot | Options |
|---|---|---|
| Grubb | `nose` | `jaws`, `ram`, `gauntlet` / `breaker`, `dozer`, `rotary` |
| | `hull` | `slabs`, `walls`, `magazine` |
| | `stern` | `block`, `slab`, `stack`, `pods` |
| | `guns` | `line`, `broadside`, `mortars`, `siege` |
| Kestrane | `nose` | `mandibles`, `lance`, `crest` / `spear`, `trident`, `axe` |
| | `hull` | `delta`, `cleaver`, `twinblade` |
| | `stern` | `wedge`, `claw`, `stack`, `fan` |
| | `guns` | `line`, `pinions`, `citadel`, `broadside` |
| Choir | `nose` | `maw`, `fangs`, `crown` / `needle`, `scythe`, `hydra` |
| | `hull` | `carapace`, `ring`, `swarm` |
| | `heart` | `star`, `trio`, `lantern`, `bloom` |
| | `guns` | `sting`, `pipes`, `spires`, `quills` |
| Halvorn | `nose` | `anvils`, `portcullis`, `outworks` / `rails`, `bulldog`, `bastion` |
| | `hull` | `keep`, `flankers`, `terraces` |
| | `stern` | `bank`, `cross`, `keep`, `cans` |
| | `guns` | `line`, `casemates`, `launchers`, `railgun` |

Every gun leaves a socket where it fires from: `turret` and `point_defence` for guns that turn, `weapon` for those that do not. A `weapon` socket always has a free line of fire past the ship's own hull. The turrets are part of the hull mesh and do not move yet.

### Files and names

`generate` writes five files, all with the same node names:

| File | Holds |
|---|---|
| `.glb` | Full detail |
| `_lod1.glb`, `_lod2.glb` | Plainer hull and rooms for a distance |
| `_collision.glb` | `collision_hull` (a coarse shell, use it as a triangle mesh), `collision_room_*` (boxes) and `collision_*` for each moving part |
| `.json` | Everything as data, including the collision boxes |

These node names are the same on every seed, so a game can look them up:

| Node | What it is |
|---|---|
| `room_bridge`, `room_armoury`, `room_hangar`, ... | One mesh per room, with its markers and lights as children |
| `crew_quarters_spawn_1` to `_8` | Player spawns |
| `bridge_star_map_1`, `bridge_star_map_place_1` to `_8` | The table and the places around it |
| `armoury_locker_1` to `_8`, `clone_bay_clone_tank_1` to `_8` | Where a user stands, facing it |
| `workshop_workbench_1` to `_3`, `engine_room_console_1`, `mess_hall_counter_1` | Stations. There may be more with higher numbers |
| `hangar_dock_1`, `hangar_ramp_1` | Floor under the middle of the parked craft, +Z towards the exit; and the foot of its tail |
| `door_armoury_hangar_a`, `_b`, ... | Door leaves. `extras.slide` is the offset when open |
| `hangar_door_upper`, `hangar_door_lower` | `extras.axis` and `extras.angle` (degrees, right-handed) when open |
| `lift_car` | `extras.stops`: heights above its lowest stop, where it is modelled |

Everything is modelled shut. `render --doors 1 --gate 1` shows it open.

`check` walks the ship twice: as an ordinary person, and as a broad game character 1 m across and 2.1 m tall. Then it parks a craft in the hangar and walks again, and flies it out through the open doors, measuring the space left on every side.

Nothing moves the parts for you: the files carry the data, the game does the animation. There is no guard rail against falling out of an open hangar either.

## Dropships and escape pods

![Dropships from Grubb, Kestrane, Choir and Halvorn, three seeds each](docs/dropships.jpg)

```bash
dotnet run -c Release --project src/BadDerelict.Cli -- generate --family grubb --class dropship --seed 5
```

Every yard builds a dropship that lands eight people. It is at most 13 x 9.4 x 4.4 m, which fits the default hangar of every mothership, and stands on its own gear at y = 0. Cockpit, troop bay and tail ramp are the same everywhere; the seed picks what is around them:

| Yard | Slot | Options |
|---|---|---|
| Grubb | `lift` | `drums`, `fans`, `quad`, `saddle` |
| | `nose` | `snout`, `bullbar`, `plough`, `jaw` |
| | `roof` | `rack`, `tanks`, `winch`, `stacks` |
| | `gear` | `skids`, `legs`, `wheels` |
| Kestrane | `wings` | `talons`, `gull`, `delta`, `blades` |
| | `drive` | `slots`, `shoulders`, `claws`, `pods` |
| | `nose` | `beak`, `fork`, `shovel` |
| | `back` | `ridge`, `fins`, `scoops`, `crest` |
| | `gear` | `spurs`, `runners`, `struts` |
| Choir | `limbs` | `mantle`, `arms`, `petals`, `horns` |
| | `heart` | `twins`, `brood`, `lanterns`, `cradle` |
| | `crown` | `crest`, `antlers`, `veil`, `beads` |
| | `feet` | `toes`, `roots`, `keel` |
| Halvorn | `armour` | `skirts`, `shoulders`, `slabs` |
| | `drive` | `cans`, `blocks`, `gimbals`, `sponsons` |
| | `nose` | `ram`, `visor`, `jowls`, `wedge` |
| | `roof` | `turret`, `hatches`, `radiators`, `keel` |
| | `gear` | `stilts`, `slabs`, `tracks` |

It comes with the same files as a mothership. Its markers include `cockpit_pilot_seat_1` and `_2` and `troop_bay_seat_1` to `_8`. The part `ramp` swings about `extras.axis` by `extras.angle`; `render --ramp 1` shows it down, and `ramps` in the `.json` says where feet go then.

![A dropship in Grubb's hangar, and Halvorn's escape pods leaving](docs/small-craft.jpg)

Motherships take two extras, both off unless asked for. Without them a seed gives exactly the same ship as before.

| Option | Adds |
|---|---|
| `--dropship` | A dropship of the same yard and seed in the hangar. Its rooms, markers and moving parts are called `dropship_...`, and `dropship_hull` is a moving part too. With a smaller `craft` it is refused |
| `--pods` | Four escape pods at the ends of the two main corridors, with four seats each, so either flank alone has room for a crew of eight |

A game can also leave `--dropship` out and place an exported dropship on `hangar_dock_1` itself.

Each pod is one node, `escape_pod_1` to `_4`. Its cabin, seats, lamp and hatch hang on that node, so moving it moves everything; `extras.slide` is the way out, which is kept free of the ship's own parts. The berth and the ship's own door stay behind. In the app you can launch the pods, also while you sit in one.

## Vehicles

![Scout, rover and hauler from Grubb, Kestrane, Choir and Halvorn](docs/vehicles.jpg)

```bash
dotnet run -c Release --project src/BadDerelict.Cli -- generate --family grubb --class vehicle --design rover --seed 3
```

Every yard builds three kinds of wheeled vehicle, each small enough for the default hangar. Without `--design` the seed picks the kind.

| `--design` | What it is |
|---|---|
| `scout` | Light, two seats, four wheels |
| `rover` | A long cabin with seats and lockers, four or six wheels |
| `hauler` | A cab in front of a load, six or eight wheels |

![Doors open, wheels turned, and the view out of a cabin](docs/vehicles-open.jpg)

Doors, hatches and tailgates open, and wheels steer, roll and move on their suspension. All of these are nodes of their own, modelled shut and at rest, standing at y = 0 with +Z ahead. As with ships, the files carry the data and the game does the driving. Angles are in degrees.

| Node | `extras` |
|---|---|
| `door_left`, `door_right`, `canopy`, `tailgate` | `axis` and `angle` when open |
| `suspension_1_left`, `suspension_1_left_upper` | `axis`, `up` and `down`: how far the arm swings when the wheel is pushed up or hangs free. `travel` is the height of that in metres |
| `hub_1_left`, a child of the arm | `steer`: full lock to the left, negative for rear wheels that steer the other way, 0 for wheels that do not. `staysUpright` says to turn it back by the angle of its arm |
| `wheel_1_left`, a child of the hub | `radius` and `width`. Rolls about X |
| `damper_1_left_top`, `damper_1_left_foot` | `lookAt`: the other half, which it always points at |

Axles are numbered from the front. The `.json` lists the `wheels` with position, radius, steering lock and travel, ready for a physics engine. Markers include `cabin_driver_seat_1`, `cabin_passenger_seat_1` and up, and an `entry_...` on the ground in front of each door. The files are the same five as for a mothership.

In pictures, `--doors 1`, `--steer`, `--bounce` (both -1 to 1) and `--roll METRES` move the parts, and `--room cabin` looks out from inside. In the app you can walk up to a vehicle, get in and try every seat, and there are controls for doors, steering and suspension. You cannot drive there.

`--parts` pins what the seed would choose:

| Yard | Slot | Options |
|---|---|---|
| Grubb | `nose` | `winch`, `bullbar`, `grille` |
| | `roof` | scout `rack`, `lamps`, `bare`; rover `rack`, `dish`, `tanks`; hauler `gun`, `rack`, `lamps` |
| | `tail` | scout `bed`, `spare`, `engine`; rover `lockers`, `spare`, `ladder` |
| | `load` | hauler `tanks`, `container`, `crane`, `flatbed` |
| | `tyres` | `lugs`, `blocks`, `chains` |
| | `doors` | `front`, `suicide`, `gull` (not on the hauler) |
| Kestrane | `nose` | `splitter`, `tusks`, `guns` |
| | `roof` | scout `scoop`, `lamps`, `bare`; rover also `turret`; hauler `turret`, `scoop`, `lamps` |
| | `tail` | scout `thruster`, `wing`, `cage`; rover `wing`, `cells`, `fins` |
| | `load` | hauler `missiles`, `cells`, `racks` |
| | `tyres` | `chevrons`, `blocks`, `chains` |
| | `doors` | `scissor`, `gull`, `suicide` |
| Choir | `brow` | `antennae`, `mandibles`, `crest` |
| | `tail` | scout and rover `star`, `wings`, `spines` |
| | `legs` | rover `arms`, `wishes` |
| | `load` | hauler `cradle`, `jars`, `garden` |
| | `rings` | `ripples`, `chevrons`, `blocks` |
| | `doors` | scout `lid`, `gull`, `scissor`; others `gull`, `scissor`, `front` |
| Halvorn | `nose` | `wedge`, `ram`, `plates` |
| | `roof` | `gun`, `hatch`, `periscopes`; rover also `dish` |
| | `tail` | scout `boxes`, `spare`, `launchers` |
| | `flank` | rover `boxes`, `skirts`, `cages` |
| | `load` | hauler `turret`, `mortars`, `vault`, `tanks` |
| | `tyres` | `plates`, `blocks`, `lugs` |
| | `doors` | `front`, `suicide` |
| All | `axles` | rover `four`, `six`; hauler `six`, `eight` |

## The shipyards

![Halvorn layouts](docs/halvorn.jpg)

![All four yards](docs/lineup.jpg)

| Key | Yard | Character |
|---|---|---|
| `grubb` | Grubb & Daughters Haulage Yards | Working ships. Everything bolted on the outside. |
| `kestrane` | Kestrane Arsenal | Predators. Knife edges, raked forward. |
| `choir` | The Luminal Choir | Grown, not built. Some parts float. |
| `halvorn` | Halvorn Deep Yards | Armour slabs over exposed machinery. Heavy, tired, enormous. |

Each builds a `fighter`, `freighter`, `warship`, [`dropship`](#dropships-and-escape-pods) and [`vehicle`](#vehicles). Halvorn warships are assembled by the seed (below). Everywhere else the seed varies proportions, detailing, equipment and fleet paint on a fixed design, or picks between a few.

### Assembled warships

![Twelve seeds in a row](docs/fleet.jpg)

![The same yard, 24 seeds, in black](docs/survey.jpg)

The seed picks a frame, which arranges the big masses, and then a bow, stern, bridge position, flanks, belly and deck gear that fit that frame. Proportions vary on top. To keep a ship and change one thing, pin parts and leave the seed alone:

```bash
dotnet run -c Release --project src/BadDerelict.Cli -- render --family halvorn --class warship --seed 9 --design anvil --parts bow=maw,stern=bar --look space
```

A part that does not fit is refused, and the message lists the ones that do. Results name the parts a ship was built from.

| Slot | Options, depending on the frame |
|---|---|
| frame (`--design`) | `longhull`, `stacked`, `bastion`, `outrigger`, `mallet`, `fork`, `catamaran`, `hammerhead`, `cleaver`, `anvil` |
| `bow` | `blunt`, `wedge`, `spear`, `overhang`, `shovel`, `split`, `maw`, `hammer`, `dome` |
| `stern` | `cluster`, `outriggers`, `nacelles`, `bar`, `blades` |
| `bridge` | `aft`, `mid`, `fore`, `offset`, `twin`, `under` |
| `flank` | `galleries`, `pods`, `wings`, `arch`, `radiators`, `fins`, `none` |
| `belly` | `keel`, `blade`, `gondola`, `none` |
| `deck` | `guns`, `spinal`, `runway`, `silos`, `tanks`, `none` |

`survey` draws many seeds as black outlines and scores how alike they are. Use it after changing a frame: if two ships match in black, panelling will not save them. `survey --look space` draws them lit.

```bash
dotnet run -c Release --project src/BadDerelict.Cli -- survey --family halvorn --class warship --count 24 --seed 1
```

### Fixed Halvorn designs

These are composed by hand, and the seed only changes details. The warships in this table appear only when asked for with `--design`:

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
| `Core/Families` | One file per shipyard; ship designs live here. `HalvornFleet` holds the assembled warships: frames, parts and what may be combined. The motherships work the same way: `MothershipYard` holds what they share, `GrubbMothership`, `KestraneMothership`, `ChoirMothership` and `HalvornMothership` the hulls. Their armed versions are in `GrubbWarship` and so on, with the weapons in `MothershipArms`. `DropshipYard` and `GrubbDropship` and so on do the same for dropships, and `VehicleYard` with `GrubbVehicle` and so on for vehicles |
| `Core/Interiors` | `Planner` is the vocabulary for placing rooms, `Layouts` has one method per kind of ship, `RoomBuilder` makes walls and cuts the hull, `Furnisher` fills rooms, `Walker` checks the result on foot. The mothership has its own `MothershipLayout`, `CrewedRooms` (stations that must exist), `MovingParts` and `DockCheck` Dropships have `DropshipLayout`, `Visitor` parks one in a hangar, and `EscapePods` holds everything about pods |
| `Core/Vehicles` | `BodyShell` makes a hull with doors, windows and a lining, `RunningGear` the wheels, arms and dampers, `Wheel` is their data |
| `Core/Materials` | Palettes and procedural textures |
| `Core/Export` | glTF, JSON, PNG |
| `Render` | CPU path tracer used for previews and geometry checks |
| `Viewport` | OpenGL renderer for the app: `ShipScene` prepares a ship on a worker thread, `RoomLighting` holds each room's lamps, `SceneRenderer` draws |
| `App` | The window (Avalonia). `ShipViewport` is camera, keys and mouse. Walking itself is `Core/Interiors/Explorer`, which needs no window and is tested |

To add a shipyard, subclass `Family` and list it in `Family.All`. Run `badderelict check` afterwards: it catches inside-out faces, which look fine here and vanish in a game engine.

> Studio motto #001: Code shall remain understandable to whichever AI inherits this mess.
