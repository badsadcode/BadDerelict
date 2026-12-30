using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Vehicles;

namespace BadDerelict.Core.Interiors;

/// <summary>Axis-aligned box in ship space. Rooms, walls and collision are all built from these.</summary>
public readonly record struct Box(Vector3 Min, Vector3 Max)
{
    public Vector3 Centre => (Min + Max) / 2;
    public Vector3 Size => Max - Min;
    public bool Contains(Vector3 p) => p.X >= Min.X && p.Y >= Min.Y && p.Z >= Min.Z && p.X <= Max.X && p.Y <= Max.Y && p.Z <= Max.Z;
    public bool Overlaps(Box o, float slack = 0) =>
        Min.X < o.Max.X - slack && Max.X > o.Min.X + slack && Min.Y < o.Max.Y - slack && Max.Y > o.Min.Y + slack && Min.Z < o.Max.Z - slack && Max.Z > o.Min.Z + slack;
    public Box Grow(float d) => new(Min - new Vector3(d), Max + new Vector3(d));
    /// <summary>Box from two opposite corners in any order.</summary>
    public static Box Of(Vector3 a, Vector3 b) => new(Vector3.Min(a, b), Vector3.Max(a, b));
}

/// <summary>Rectangular opening in a wall, in wall coordinates: u along the wall, v up from the floor.</summary>
public readonly record struct Hole(float U0, float U1, float V0, float V1, bool IsWindow);

/// <summary>One of a room's four walls. Local frame: X up, Y into the room, Z along U.</summary>
public sealed class Wall(Vector3 origin, Vector3 normal, float length, float height)
{
    public Vector3 Origin { get; } = origin;
    public Vector3 Normal { get; } = normal;
    public Vector3 U { get; } = Vector3.Cross(Vector3.UnitY, normal);
    public float Length { get; } = length;
    public float Height { get; } = height;
    public List<Hole> Holes { get; } = [];

    public Matrix4x4 Frame => Shapes.Frame(Origin, Vector3.UnitY, Normal, U);
    public Vector3 Point(float u, float v, float outward = 0) => Origin + U * u + Vector3.UnitY * v + Normal * outward;
    public float UOf(Vector3 p) => Vector3.Dot(p - Origin, U);
    /// <summary>True when the span is clear of holes, with a margin on both sides.</summary>
    public bool Free(float u0, float u1, float margin, float v0 = 0, float v1 = 99) => u0 >= -.001f && u1 <= Length + .001f && Holes.All(h => u1 + margin <= h.U0 || u0 - margin >= h.U1 || v1 <= h.V0 || v0 >= h.V1);
}

/// <summary>
/// Who has to fit. Furniture leaves room for this body and <see cref="Walker"/> tests with it.
/// </summary>
/// <param name="Radius">Half of the shoulders.</param>
/// <param name="Clear">Distance kept between the middle of the body and furniture; the radius plus half a grid cell of <see cref="Walker"/>, so that a gap that looks wide enough here is one there.</param>
/// <param name="Stand">How far in front of a console or locker its user stands.</param>
/// <param name="Threshold">Same for doors.</param>
public readonly record struct Body(float Radius, float Height, float Clear, float Stand, float Threshold)
{
    public static readonly Body Person = new(.24f, 1.8f, .32f, .4f, .55f);
    /// <summary>Stylised, broad game characters in full kit: a metre across, 2.1 m tall. Most real ones are smaller.</summary>
    public static readonly Body Bulky = new(.5f, 2.1f, .62f, .75f, .85f);
}

public sealed class Room(int id, string kind, Box box)
{
    public int Id { get; } = id;
    public string Kind { get; set; } = kind;
    /// <summary>Unique name that stays the same for every seed. Only ships with <see cref="InteriorModel.Named"/> have them.</summary>
    public string? Name { get; set; }
    public Box Box { get; } = box;
    public float Floor => Box.Min.Y;
    public float Height => Box.Size.Y;
    public float Area => Box.Size.X * Box.Size.Z;
    public MeshBuilder Mesh { get; } = new();
    /// <summary>Walls in order +X normal (at min x), -X, +Z, -Z.</summary>
    public Wall[] Walls { get; } =
    [
        new(new(box.Min.X, box.Min.Y, box.Max.Z), Vector3.UnitX, box.Size.Z, box.Size.Y), new(new(box.Max.X, box.Min.Y, box.Min.Z), -Vector3.UnitX, box.Size.Z, box.Size.Y),
        new(new(box.Min.X, box.Min.Y, box.Min.Z), Vector3.UnitZ, box.Size.X, box.Size.Y), new(new(box.Max.X, box.Min.Y, box.Max.Z), -Vector3.UnitZ, box.Size.X, box.Size.Y),
    ];
    /// <summary>Floor areas that must stay clear: door swings, stair feet, main aisles.</summary>
    public List<Box> KeepClear { get; } = [];
    public List<Box> Furniture { get; } = [];
    /// <summary>Belongs to a craft parked in this ship, and so stands inside another room. See <see cref="Visitor"/>.</summary>
    public bool Visiting { get; init; }
    /// <summary>Runs outside the hull, so it needs a casing of its own.</summary>
    public bool Exposed { get; set; }
    public bool IsPassage => Kind is "corridor" or "stairs" or "lift" or "lobby";
}

/// <summary>Opening between two rooms. Position is the threshold centre; Normal points from A to B.</summary>
public sealed record Door(int Id, int A, int B, Vector3 Position, Vector3 Normal, float Width, float Height, bool HasLeaf);

public sealed record RoomLight(int Room, Vector3 Position, Vector3 Color, float Intensity, float Range, bool Flickers);

/// <summary>Placement marker for the game: seats, bunks, consoles, loot, props. Forward is the direction a user would face or the prop looks.</summary>
public sealed record Slot(int Room, string Kind, Vector3 Position, Vector3 Forward)
{
    /// <summary>Such as armoury_locker_3. See <see cref="Room.Name"/>.</summary>
    public string? Name { get; init; }
}

/// <summary>Window with a real opening: index into the ship's openings, and the room behind it.</summary>
/// <param name="Reach">How far the opening's sleeve sticks out past the tunnel, to clear sloping armour.</param>
/// <param name="IsField">A launch opening held shut by an energy field instead of glass.</param>
/// <param name="IsGate">A launch opening with real doors, which are <see cref="Mover"/>s. The tunnel can be walked into.</param>
public sealed record CutWindow(int Opening, int Room, Box Tunnel, float Reach = .6f, bool IsField = false, bool IsGate = false)
{
    /// <summary>A gate closed by a ramp instead of doors.</summary>
    public bool IsRamp { get; init; }
    /// <summary>Raked windscreen: how much further out the lower edge of the pane is than the upper one.</summary>
    public float Lean { get; init; }
    /// <summary>Front window of an escape pod, whose own nose is the frame.</summary>
    public bool IsPod { get; init; }
    /// <summary>In a thin wall, where the usual heavy frame would stick out into the room.</summary>
    public bool Snug { get; init; }
}

/// <summary>Where feet go when a boarding ramp is down. The part that moves is a <see cref="Mover"/> of the same group.</summary>
/// <param name="Top">Middle of the hinge, at floor level.</param>
/// <param name="Foot">Middle of the far end.</param>
public sealed record Ramp(string Group, Vector3 Top, Vector3 Foot, float Width)
{
    private Vector3 Aside => Vector3.Normalize(Vector3.Cross(Vector3.UnitY, Top - Foot)) * Width / 2;
    /// <summary>The slope as shallow steps, for collision made of boxes.</summary>
    public IEnumerable<Box> Steps()
    {
        int n = Math.Max(1, (int)MathF.Ceiling((Top.Y - Foot.Y) / .1f)); var s = Aside;
        for (int i = 0; i < n; i++) { Vector3 a = Vector3.Lerp(Top, Foot, (float)i / n), e = Vector3.Lerp(Top, Foot, (i + 1f) / n); float y = (a.Y + e.Y) / 2; yield return Box.Of(a with { Y = y - .16f } - s, e with { Y = y } + s); }
    }
    /// <summary>The slope with the air above it.</summary>
    public Box Area => Box.Of(Top - Aside + new Vector3(0, 2.2f, 0), Foot + Aside - new Vector3(0, .15f, 0));
}

public sealed record Ladder(Vector3 Foot, Vector3 Facing, float TopY);
public sealed record Lift(int Room, Box Shaft, float[] Stops);

/// <summary>
/// Something that moves: a door leaf, half a hangar door, a lift car. Modelled shut, or at its lowest stop, around a pivot.
/// It slides, or swings about an axis through the pivot, or travels between stops.
/// </summary>
public sealed class Mover(string name, string kind, string group, Vector3 pivot)
{
    public string Name { get; } = name;
    /// <summary>suspension, hub, wheel or damper on vehicles; door, hangar_door, lift_car, ramp, escape_pod for its shell, or craft for the hull of a parked one.</summary>
    public string Kind { get; } = kind;
    /// <summary>Leaves that open together share this.</summary>
    public string Group { get; } = group;
    public Vector3 Pivot { get; } = pivot;
    public int[] Rooms { get; init; } = [];
    /// <summary>Another moving part that takes this one along. An escape pod carries its hatch.</summary>
    public Mover? Carrier { get; init; }
    public Turns Turns { get; init; }
    /// <summary>The wheel this part belongs to.</summary>
    public Wheel? Wheel { get; init; }
    /// <summary>What a damper points at.</summary>
    public Mover? Aim { get; internal set; }
    /// <summary>Offset when open.</summary>
    public Vector3 Slide { get; init; }
    public Vector3 Axis { get; init; }
    /// <summary>Degrees about <see cref="Axis"/> when open, right-handed.</summary>
    public float Angle { get; init; }
    /// <summary>Heights above the pivot where a lift stops.</summary>
    public float[] Stops { get; init; } = [];
    /// <summary>Relative to the pivot, like <see cref="Solids"/>.</summary>
    public MeshBuilder Mesh { get; } = new();
    public List<Box> Solids { get; } = [];

    /// <summary>Placement in the ship; 0 is shut, 1 open.</summary>
    public Matrix4x4 Pose(float open) => (Angle == 0 ? Matrix4x4.Identity : Matrix4x4.CreateFromAxisAngle(Axis, Angle * open * MathF.PI / 180)) * Matrix4x4.CreateTranslation(Pivot + Slide * open);
    public MeshBuilder Placed(float open) => Placed(Pose(open));
    public MeshBuilder Placed(Matrix4x4 at) { var b = new MeshBuilder(); b.With(at, () => b.Append(Mesh)); return b; }
}

/// <summary>Where one visiting craft parks. Size is width, height, length; the craft's nose points along Forward, out through the gate.</summary>
/// <param name="Ground">Floor below the middle of the craft.</param>
/// <param name="Ramp">Floor behind the craft that stays clear for a tail ramp.</param>
public sealed record Dock(int Room, Vector3 Ground, Vector3 Forward, Vector3 Size, Box Ramp)
{
    /// <summary>The parked craft, raised by a hover height if asked.</summary>
    public Box Craft(float lift = 0)
    {
        var s = MathF.Abs(Forward.X) > .5f ? new Vector3(Size.Z, Size.Y, Size.X) : Size; var c = Ground + new Vector3(0, lift, 0);
        return new(c - new Vector3(s.X / 2, 0, s.Z / 2), c + new Vector3(s.X / 2, s.Y, s.Z / 2));
    }
}

public sealed class InteriorModel
{
    /// <summary>
    /// How many people the ship is laid out for. Zero for ships that are only scenery. A crewed ship has named rooms and markers,
    /// guaranteed stations for everybody, and doors and lifts that move.
    /// </summary>
    public int Crew { get; internal set; }
    /// <summary>Stands on wheels. It has seats to get into instead of rooms to walk through, and <see cref="RoomBuilder"/> has no part in it.</summary>
    public bool IsVehicle => Wheels.Count > 0;
    public List<Wheel> Wheels { get; } = [];
    /// <summary>Eyes of somebody sitting, above the marker of the seat.</summary>
    public const float SeatedEye = .74f;
    public bool Named => Crew > 0;
    public Body Body { get; init; } = Body.Person;
    public List<Mover> Movers { get; } = [];
    public Dock? Dock { get; set; }
    /// <summary>For previews: how far doors and hangar doors stand open, 0 to 1. Exports are always shut.</summary>
    public float DoorsOpen { get; set; }
    public float GateOpen { get; set; }
    public float RampsOpen { get; set; }
    public float OpenOf(Mover v) => v.Kind switch { "door" => DoorsOpen, "hangar_door" => GateOpen, "ramp" => RampsOpen, "escape_pod" => PodsAway, _ => 0 };
    /// <summary>For previews: how far escape pods have flown, 0 to 1.</summary>
    public float PodsAway { get; set; }
    /// <summary>For previews: how the running gear stands.</summary>
    public Drive Drive { get; set; }
    /// <summary>For previews: where a part stands.</summary>
    public Matrix4x4 PoseOf(Mover v) => PoseOf(v, OpenOf, Drive);
    /// <summary>Where a part stands, with everything that carries it. Zero for all is how it was modelled.</summary>
    public static Matrix4x4 PoseOf(Mover v, Func<Mover, float> open, Drive drive)
    {
        Matrix4x4 On(Mover p, Matrix4x4 own) => p.Carrier is { } c ? own * Matrix4x4.CreateTranslation(-c.Pivot) * PoseOf(c, open, drive) : own;
        var at = Matrix4x4.CreateTranslation(v.Pivot); static Matrix4x4 Turn(Vector3 axis, float degrees) => degrees == 0 ? Matrix4x4.Identity : Matrix4x4.CreateFromAxisAngle(axis, degrees * MathF.PI / 180);
        if (v is { Turns: Turns.Damper, Aim: { } aim })
        {
            Vector3 here = On(v, at).Translation, there = On(aim, Matrix4x4.CreateTranslation(aim.Pivot)).Translation, was = Vector3.Normalize(aim.Pivot - v.Pivot), now = Vector3.Normalize(there - here), axis = Vector3.Cross(was, now); float s = axis.Length();
            return (s < 1e-6f ? Matrix4x4.Identity : Matrix4x4.CreateFromAxisAngle(axis / s, MathF.Atan2(s, Vector3.Dot(was, now)))) * Matrix4x4.CreateTranslation(here);
        }
        return On(v, v.Wheel is not { } w ? v.Pose(open(v)) : v.Turns switch { Turns.Suspension => Turn(w.Axis, w.Swing(drive)) * at, Turns.Hub => Turn(Vector3.UnitY, w.Steer * drive.Steer) * Turn(w.Axis, -w.Swing(drive)) * at, _ => Turn(Vector3.UnitX, drive.Distance / w.Radius * 180 / MathF.PI) * at });
    }

    public List<Room> Rooms { get; } = [];
    public List<Door> Doors { get; } = [];
    public List<RoomLight> Lights { get; } = [];
    public List<Slot> Slots { get; } = [];
    public List<CutWindow> Windows { get; } = [];
    public List<Ladder> Ladders { get; } = [];
    public List<Lift> Lifts { get; } = [];
    public List<Ramp> Ramps { get; } = [];
    public List<EscapePod> Pods { get; } = [];
    public EscapePod? PodOf(Room? r) => r is null ? null : Pods.FirstOrDefault(p => p.Room == r);
    /// <summary>A dropship with rooms of its own stands on the dock.</summary>
    public bool DockTaken { get; set; }
    /// <summary>Static collision, including walls, floors, stairs and furniture.</summary>
    public List<Box> Solids { get; } = [];
    public Vector3 Start { get; set; }
    /// <summary>Tint of ordinary lamps; gives each ship its own mood.</summary>
    public Vector3 LampColor { get; set; } = new(1, .86f, .68f);
    /// <summary>Small craft parked in the hangar.</summary>
    public MeshBuilder? Craft { get; set; }
    public Vector3 StartFacing { get; set; } = Vector3.UnitZ;
    /// <summary>Texture tile size for room meshes, in metres.</summary>
    public const float TexScale = 3f;

    public Room? RoomAt(Vector3 p) => (DockTaken ? Rooms.FirstOrDefault(r => r.Visiting && r.Box.Grow(.12f).Contains(p)) : null) ?? Rooms.FirstOrDefault(r => r.Box.Grow(.12f).Contains(p));
}
