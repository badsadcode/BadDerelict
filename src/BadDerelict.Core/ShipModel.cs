using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core;

public enum ShipClass { Fighter, Freighter, Warship, Dropship, Vehicle }

/// <summary>Named attachment point for the game: engines, guns, docking, lights. Direction points out of the ship.</summary>
public sealed record Socket(string Kind, Vector3 Position, Vector3 Direction, float Size);

/// <summary>A window seen from outside. Interiors will cut matching openings on the same deck. Deck -1 means it belongs to no reserved deck: a spinning ring, a bridge tower, a launch opening.</summary>
public sealed record Opening(int Deck, Vector3 Position, Vector3 Normal, float Width, float Height);

/// <summary>Horizontal space reserved for an interior deck. FloorY is walkable height.</summary>
public sealed record DeckReserve(int Index, float FloorY, float Headroom, float Z0, float Z1, float MaxWidth, float Area);

/// <param name="Design">Layout key from <see cref="Families.Family.Designs"/>; null lets the seed choose.</param>
/// <param name="Parts">Pinned parts for assembled designs, as "bow=split,stern=bar". Everything not named is still up to the seed.</param>
public sealed record ShipRecipe(string Family, ShipClass Class, ulong Seed, string? Design = null, string? Parts = null)
{
    /// <summary>
    /// Level of detail, for ships that offer several: 0 full, 1 and 2 for a distance, <see cref="Shell"/> for collision only.
    /// Every level has the same rooms, doors and markers in the same places.
    /// </summary>
    public int Detail { get; init; }
    public const int Shell = 3;
    /// <summary>Motherships only: a dropship of the same yard and seed stands in the hangar, and can be walked into.</summary>
    public bool WithDropship { get; init; }
    /// <summary>Motherships only: escape pods at the ends of the corridors, which can be boarded and launched.</summary>
    public bool WithPods { get; init; }

    public static Dictionary<string, string> ParseParts(string? parts)
    {
        var d = new Dictionary<string, string>();
        foreach (var p in (parts ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (p.Split('=') is not [var slot, var pick] || !d.TryAdd(slot, pick)) throw new ArgumentException($"Cannot read part '{p}'. Write them as bow=split,stern=bar");
        return d;
    }
}

/// <summary>Everything known about one ship. Meshes are an output of this, not the source.</summary>
public sealed class ShipModel(ShipRecipe recipe, string name, Palette palette, float texScale)
{
    public ShipRecipe Recipe { get; } = recipe;
    public string Name { get; } = name;
    public Palette Palette { get; } = palette;
    public MeshBuilder Mesh { get; } = new();
    public List<Socket> Sockets { get; } = [];
    public List<Opening> Openings { get; } = [];
    public List<DeckReserve> Decks { get; } = [];
    /// <summary>What an assembled ship was built from: slot to option. Empty for fixed designs.</summary>
    public Dictionary<string, string> Parts { get; } = [];

    /// <summary>Metres per texture tile. Bigger ships use bigger plates.</summary>
    public float TexScale { get; } = texScale;

    /// <summary>Rooms, once <see cref="BuildInterior"/> has run.</summary>
    public Interiors.InteriorModel? Interior { get; private set; }
    /// <summary>Set by designs that support interiors.</summary>
    internal Func<Interiors.InteriorModel>? InteriorPlan { get; set; }
    public bool SupportsInterior => InteriorPlan != null;

    /// <summary>Generates rooms and cuts the hull to fit. Must run before the exterior mesh is read.</summary>
    public Interiors.InteriorModel BuildInterior()
    {
        if (Interior != null) return Interior;
        if (InteriorPlan is null) throw new ArgumentException($"{Name} has no interior. Run 'badderelict list' to see which designs do; for assembled warships it depends on the seed, and 'badderelict survey' shows which.");
        if (_built != null) throw new InvalidOperationException("BuildInterior must be called before the exterior mesh is used.");
        var plan = InteriorPlan(); if (!plan.IsVehicle) new Interiors.RoomBuilder(this, plan, new Rng(Recipe.Seed).Fork("interior")).Build();
        return Interior = plan;
    }

    private List<SubMesh>? _built;
    public IReadOnlyList<SubMesh> SubMeshes => _built ??= Mesh.Build(TexScale);

    public (Vector3 min, Vector3 max) Bounds()
    {
        Vector3 lo = new(float.MaxValue), hi = new(float.MinValue); // the hull always encloses the rooms
        foreach (var v in SubMeshes.SelectMany(s => s.Vertices)) { lo = Vector3.Min(lo, v.Position); hi = Vector3.Max(hi, v.Position); }
        // Doors and wheels of a vehicle are not part of its hull
        if (Interior is { IsVehicle: true } m) foreach (var v in m.Movers) { var (a, b) = v.Mesh.Extent(); lo = Vector3.Min(lo, a + v.Pivot); hi = Vector3.Max(hi, b + v.Pivot); }
        return (lo, hi);
    }

    /// <summary>Records a socket at a local position, through the current transform (so mirrored parts register twice).</summary>
    public void Socket(string kind, Vector3 p, Vector3 dir, float size) =>
        Sockets.Add(new(kind, Mesh.ToShip(p), Mesh.DirToShip(dir), size));

    public const float DeckHeadroom = 2.6f, DeckPitch = 3.2f;

    /// <summary>Stacks deck reserves through a hull wherever it is wide and long enough to walk in.</summary>
    public void ReserveDecks(Hull hull, float bottom, float top, float z0, float z1, float wall = 0.6f, float minWidth = 2.4f)
    {
        for (float y = bottom; y + DeckHeadroom <= top; y += DeckPitch)
        {
            const int n = 48;
            float step = (z1 - z0) / n, area = 0, max = 0, a = float.NaN, e = 0;
            for (int i = 0; i < n; i++)
            {
                float z = z0 + (i + .5f) * step;
                float w = 2 * (MathF.Min(hull.HalfWidthAt(z, y), hull.HalfWidthAt(z, y + DeckHeadroom)) - wall);
                if (w < minWidth) continue;
                if (float.IsNaN(a)) a = z - step / 2;
                e = z + step / 2; area += w * step; max = MathF.Max(max, w);
            }
            if (area > 6) Decks.Add(new(Decks.Count, y, DeckHeadroom, a, e, max, area));
        }
    }

    /// <summary>
    /// Window rows at eye height of the reserved decks, in irregular runs. Both sides are identical.
    /// Runs break where the hull is busy with machinery.
    /// </summary>
    public void WindowRows(Hull hull, Rng rng, float proud, float z0, float z1, float w = 1.6f, float h = 0.7f, float runChance = 0.6f, Func<int, bool>? deckFilter = null, float pitch = 0)
    {
        if (pitch == 0) pitch = w * 1.7f;
        foreach (var d in Decks.Where(d => deckFilter?.Invoke(d.Index) ?? true))
        {
            float z = MathF.Max(z0, d.Z0 + w), end = MathF.Min(z1, d.Z1 - w);
            while (z < end)
            {
                int run = rng.Int(3, 9);
                bool lit = rng.Chance(runChance);
                for (int i = 0; i < run && z < end; i++, z += pitch)
                {
                    if (!lit || !hull.TryFindSide(z, d.FloorY + 1.55f, out int band, out float s) || hull.IsBusy(band, s, z, w * .6f)) continue;
                    // Stay off creases: a flat window across a bend would float.
                    if (hull.Breaks.Count < 14 && hull.Breaks.Any(q => MathF.Abs(q - z) < w * .6f)) continue;
                    var f = hull.FrameAt(band, s, z);
                    Mesh.Both(() => Mesh.With(f, () =>
                    {
                        ShipParts.Window(Mesh, w, h, proud);
                        Openings.Add(new(d.Index, Mesh.ToShip(Vector3.Zero), Mesh.DirToShip(Vector3.UnitY), w, h));
                    }));
                }
                z += pitch * rng.Range(0.5f, 2.5f);
            }
        }
    }

    public void NavLights(Vector3 p, float size)
    {
        Mesh.At(p, () => Mesh.Block(Surf.LightRed, new(0, -size / 2, 0), size, size, size * 1.6f, size * .3f));
        Mesh.At(p with { X = -p.X }, () => Mesh.Block(Surf.LightGreen, new(0, -size / 2, 0), size, size, size * 1.6f, size * .3f));
        Sockets.Add(new("nav_light", p, Vector3.UnitX, size));
        Sockets.Add(new("nav_light", p with { X = -p.X }, -Vector3.UnitX, size));
    }
}
