using System.Numerics;
using BadDerelict.Core;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Materials;

namespace BadDerelict.Viewport;

/// <summary>One mesh that is drawn, culled and lit as a whole.</summary>
/// <param name="Mover">Set for moving parts, whose vertices are relative to their pivot.</param>
/// <param name="Lighting">Null for the hull, which only sees the sun and the planet.</param>
public sealed record Piece(Box Bounds, IReadOnlyList<SubMesh> Meshes, RoomLighting? Lighting, Mover? Mover = null);

/// <summary>
/// A ship made ready for the graphics card. Building one takes a while and touches no graphics calls, so do it on a worker thread.
/// </summary>
public sealed class ShipScene
{
    public const int TextureSize = 1024;
    public ShipModel Ship { get; }
    public IReadOnlyList<Piece> Pieces { get; }
    public Vector3 Centre { get; }
    public float Radius { get; }
    public Vector3 Size { get; }
    public int Triangles { get; }

    /// <summary>Builds the ship with its rooms, if it has any.</summary>
    public ShipScene(ShipRecipe recipe) : this(Core.Families.Family.Build(recipe)) { }

    public ShipScene(ShipModel ship)
    {
        Ship = ship; if (ship.SupportsInterior) ship.BuildInterior();
        var (lo, hi) = ship.Bounds(); Centre = (lo + hi) / 2; Size = hi - lo; Radius = Size.Length() / 2;
        var pieces = new List<Piece> { new(new(lo, hi), ship.SubMeshes, null) };
        if (ship.Interior is { } m)
        {
            var light = m.Rooms.AsParallel().AsOrdered().Select(r => new RoomLighting(m, [r])).ToList();
            pieces.AddRange(m.Rooms.AsParallel().AsOrdered().Where(r => r.Mesh.TriangleCount > 0).Select(r => m.PodOf(r) is { } p ? Make(Around(p.Shell.Pivot, r.Mesh), light[r.Id], p.Shell) : Make(r.Mesh, light[r.Id], null)));
            // A door leaf stands between two rooms. Each side faces the lamps of its own room, so it can simply have both.
            pieces.AddRange(m.Movers.AsParallel().AsOrdered().Where(v => v.Mesh.TriangleCount > 0).Select(v => Make(v.Mesh, v.Rooms.Length == 0 ? null : new RoomLighting(m, v.Rooms.Select(i => m.Rooms[i])), v)));
        }
        Pieces = pieces; Triangles = pieces.Sum(p => p.Meshes.Sum(s => s.Indices.Length / 3));
        foreach (var set in pieces.SelectMany(p => p.Meshes).Select(s => ship.Palette[s.Surface].Tex).Distinct()) if (set != TexSet.None) Textures.Get(set, TextureSize); // made once, then cached
    }

    private static MeshBuilder Around(Vector3 pivot, MeshBuilder mesh) { var b = new MeshBuilder(); b.At(-pivot, () => b.Append(mesh)); return b; }
    private static Piece Make(MeshBuilder mesh, RoomLighting? light, Mover? mover) { var (lo, hi) = mesh.Extent(); return new(new(lo, hi), mesh.Build(InteriorModel.TexScale), light, mover); }
}

/// <summary>
/// The lamps of one room, and an even glow that stands in for light bouncing between its walls. Lamps never shine into the
/// next room, which is wrong in open doorways but means that no wall leaks light.
/// </summary>
public sealed class RoomLighting
{
    /// <summary>Must match the shader.</summary>
    public const int MaxLamps = 48;
    private const float Bounce = .3f, Grey = .22f; // typical brightness of a room's surfaces, for bounced light and for exposure

    public IReadOnlyList<RoomLight> Lamps { get; }
    public bool Flickers { get; }
    /// <summary>Bounced light arriving everywhere, as radiance.</summary>
    public Vector3 Ambient { get; }
    /// <summary>How bright a view of this room should be drawn, the way eyes adapt to it.</summary>
    public float Exposure { get; }

    public RoomLighting(InteriorModel m, IEnumerable<Room> rooms)
    {
        var all = rooms.ToList(); var ids = all.Select(r => r.Id).ToHashSet();
        var lamps = m.Lights.Where(l => ids.Contains(l.Room)).OrderByDescending(l => l.Intensity).ToList(); Lamps = lamps.Take(MaxLamps).ToList(); Flickers = Lamps.Any(l => l.Flickers);
        float surface = all.Sum(r => { var s = r.Box.Size; return 2 * (s.X * s.Y + s.Y * s.Z + s.Z * s.X); });
        // All light a lamp gives off lands on some wall; divided by pi it is what a white wall would send back.
        var direct = lamps.Aggregate(Vector3.Zero, (sum, l) => sum + l.Color * l.Intensity) * 4 / MathF.Max(1, surface);
        Ambient = direct * Bounce / (1 - Bounce) + new Vector3(.004f);
        var seen = (direct + Ambient) * Grey; Exposure = Math.Clamp(.16f / MathF.Max(.001f, (seen.X + 2 * seen.Y + seen.Z) / 4), .5f, 4.5f);
    }
}
