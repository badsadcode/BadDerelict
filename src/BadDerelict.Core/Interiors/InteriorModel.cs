using System.Numerics;
using BadDerelict.Core.Geometry;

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

public sealed class Room(int id, string kind, Box box)
{
    public int Id { get; } = id;
    public string Kind { get; set; } = kind;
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
    /// <summary>Runs outside the hull, so it needs a casing of its own.</summary>
    public bool Exposed { get; set; }
    public bool IsPassage => Kind is "corridor" or "stairs" or "lift" or "lobby";
}

/// <summary>Opening between two rooms. Position is the threshold centre; Normal points from A to B.</summary>
public sealed record Door(int Id, int A, int B, Vector3 Position, Vector3 Normal, float Width, float Height, bool HasLeaf);

public sealed record RoomLight(int Room, Vector3 Position, Vector3 Color, float Intensity, float Range, bool Flickers);

/// <summary>Placement marker for the game: seats, bunks, consoles, loot, props. Forward is the direction a user would face or the prop looks.</summary>
public sealed record Slot(int Room, string Kind, Vector3 Position, Vector3 Forward);

/// <summary>Window with a real opening: index into the ship's openings, and the room behind it.</summary>
/// <param name="Reach">How far the opening's sleeve sticks out past the tunnel, to clear sloping armour.</param>
/// <param name="IsField">A launch opening held shut by an energy field instead of glass.</param>
public sealed record CutWindow(int Opening, int Room, Box Tunnel, float Reach = .6f, bool IsField = false);

public sealed record Ladder(Vector3 Foot, Vector3 Facing, float TopY);
public sealed record Lift(int Room, Box Shaft, float[] Stops);

public sealed class InteriorModel
{
    public List<Room> Rooms { get; } = [];
    public List<Door> Doors { get; } = [];
    public List<RoomLight> Lights { get; } = [];
    public List<Slot> Slots { get; } = [];
    public List<CutWindow> Windows { get; } = [];
    public List<Ladder> Ladders { get; } = [];
    public List<Lift> Lifts { get; } = [];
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

    public Room? RoomAt(Vector3 p) => Rooms.FirstOrDefault(r => r.Box.Grow(.12f).Contains(p));
}
