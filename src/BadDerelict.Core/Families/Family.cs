using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;

namespace BadDerelict.Core.Families;

/// <summary>A fictional shipyard: its own shapes, proportions, engines and colours.</summary>
public abstract partial class Family
{
    public abstract string Key { get; }
    public abstract string Name { get; }
    public abstract ShipModel Build(ShipClass cls, ulong seed);

    /// <summary>Selectable layouts for a class. Empty when the yard has a single design.</summary>
    public virtual IReadOnlyList<string> Designs(ShipClass cls) => [];
    /// <summary>The layouts a seed may land on when none is asked for.</summary>
    public virtual IReadOnlyList<string> SeedDesigns(ShipClass cls) => Designs(cls);
    /// <summary>Whether a design is put together from parts by the seed, which also decides if it has room for an interior.</summary>
    public virtual bool IsAssembled(string? design) => false;
    /// <summary>Builds a recipe whose design, if any, is known to exist.</summary>
    protected virtual ShipModel BuildDesign(ShipRecipe r) => r.Parts is null ? Build(r.Class, r.Seed) : throw new ArgumentException($"{Name} ships are not assembled from parts, so there is nothing to choose.");

    public static readonly IReadOnlyList<Family> All = [new Grubb(), new Kestrane(), new Choir(), new Halvorn()];

    public static Family Find(string key) => All.FirstOrDefault(f => f.Key == key)
        ?? throw new ArgumentException($"Unknown family '{key}'. Available: {string.Join(", ", All.Select(f => f.Key))}");

    /// <summary>Lands eight people and fits the hangar of a mothership. See <see cref="DropshipYard"/>.</summary>
    protected abstract ShipModel Dropship(ShipRecipe r);

    /// <summary>Drives on wheels. The design is one of <see cref="Vehicles"/>. See <see cref="VehicleYard"/>.</summary>
    protected abstract ShipModel Vehicle(ShipRecipe r);

    public static ShipModel Build(ShipRecipe r)
    {
        var f = Find(r.Family);
        if (r.WithDropship && r.Design != Mothership) throw new ArgumentException("Only a mothership has a hangar to park a dropship in. Add the design 'mothership'.");
        if (r.WithPods && r.Design != Mothership) throw new ArgumentException("Only motherships have berths for escape pods. Add the design 'mothership'.");
        if (r.Class == ShipClass.Dropship && r.Design is null) return f.Dropship(r);
        if (r.Class == ShipClass.Vehicle && r.Design is null) r = r with { Design = new Rng(r.Seed).Fork(f.Key + "vehicle design").Pick(Vehicles) };
        if (r.Class == ShipClass.Vehicle && Vehicles.Contains(r.Design)) return f.Vehicle(r);
        if (r.Design is not { } d) return f.BuildDesign(r);
        var known = f.Designs(r.Class);
        return known.Contains(d) ? f.BuildDesign(r)
            : throw new ArgumentException($"Unknown design '{d}' for {f.Key} {r.Class.ToString().ToLowerInvariant()}. Available: {(known.Count > 0 ? string.Join(", ", known) : "none")}");
    }

    protected static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// <summary>Panels every band of a hull; per-band overrides win over the base style. Null leaves a band for the caller.</summary>
    protected static void DressAll(MeshBuilder b, Hull h, Rng rng, Style st, float z0, float z1, Dictionary<int, Style?>? over = null)
    {
        Style? For(int band) => over != null && over.TryGetValue(band, out var s) ? s : st;
        foreach (int band in new[] { Hull.Top, Hull.Bottom })
            if (For(band) is { } s) h.Dress(b, rng, s, band, z0, z1);
        ulong side = rng.NextU64();
        // Same stream on both sides: ships are built symmetrical, asymmetry is added on purpose.
        foreach (bool mirror in new[] { false, true })
            b.With(Matrix4x4.CreateScale(mirror ? -1 : 1, 1, 1), () =>
            {
                var r = new Rng(side);
                for (int i = 0; i < h.Points - 1; i++) if (For(i) is { } s) h.Dress(b, r, s, i, z0, z1);
            });
    }

    /// <summary>Framed glazing: every facet of the hull becomes a pane.</summary>
    protected static void Canopy(MeshBuilder b, Hull h, float frame, Surf rim, IEnumerable<int>? bands = null)
    {
        var use = (bands ?? Enumerable.Range(0, h.Points - 1).Append(Hull.Top)).ToArray();
        void Panes(int band)
        {
            foreach (var c in h.Area(band, h.Z0, h.Z1).SplitZ([.. h.Breaks]))
            {
                if (c.Width < 0.02f) continue;
                c.Step(b, rim, frame * .5f, frame * .35f).Step(b, rim, frame * .4f, 0).Step(b, rim, frame * .1f, -frame * .3f).Fill(b, Surf.Glass);
            }
        }
        foreach (int band in use.Where(q => q < 0)) Panes(band);
        b.Both(() => { foreach (int band in use.Where(q => q >= 0)) Panes(band); });
    }

    /// <summary>Machinery facing astern (or ahead), centred at p; keeps big end caps from reading as blank walls.</summary>
    protected static void EndDetail(MeshBuilder b, Rng rng, Vector3 p, float w, float h, float depth, bool bow = false, float density = 1)
    {
        float d = bow ? 1 : -1;
        b.With(Shapes.Frame(p, V(0, -d, 0), V(0, 0, d), V(-1, 0, 0)), () => Parts.Greebles.Patch(b, rng, h, w, depth, density));
    }

    /// <summary>Hull number on both flanks at height y.</summary>
    protected static void FlankMarking(MeshBuilder b, Hull h, string text, float z, float y, float size, float lift, Surf surf = Surf.Decal)
    {
        if (!h.TryFindSide(z, y, out int band, out float s)) return;
        // A blank backing plate keeps the paint readable where it lands on machinery.
        float w = text.Length * .8f * size;
        b.Both(() => b.With(h.FrameAt(band, s, z), () =>
        {
            b.Block(Surf.Hull, V(0, -size * .1f, 0), size * 1.35f, lift + size * .1f, w + size * .2f, size * .04f);
            b.At(V(0, lift + size * .008f, 0), () => Parts.ShipParts.Marking(b, text, size, surf));
        }));
    }
}
