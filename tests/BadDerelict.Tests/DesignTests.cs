using BadDerelict.Core;
using BadDerelict.Core.Export;
using BadDerelict.Core.Families;
using BadDerelict.Render;

namespace BadDerelict.Tests;

/// <summary>Every selectable layout, not just the ones the default seeds happen to pick.</summary>
public class DesignTests
{
    public static TheoryData<string, ShipClass, string> All()
    {
        var d = new TheoryData<string, ShipClass, string>();
        foreach (var f in Family.All) foreach (var c in Enum.GetValues<ShipClass>()) foreach (var k in f.Designs(c)) d.Add(f.Key, c, k);
        return d;
    }

    [Theory, MemberData(nameof(All))]
    public void LayoutIsSoundAcrossSeeds(string family, ShipClass cls, string design) => Parallel.For(1, 6, seed =>
    {
        var s = Family.Build(new(family, cls, (ulong)seed, design));
        Assert.InRange(s.Mesh.TriangleCount, 3000, 230_000);
        Assert.All(s.SubMeshes, m => Assert.True(m.Vertices.All(v => float.IsFinite(v.Position.LengthSquared()) && MathF.Abs(v.Normal.Length() - 1) < .01f)));
        Assert.True(new Renderer(s, 16).BackfaceRatio(15000) < .01f, $"inside-out faces, seed {seed}");
        Assert.Contains(s.Sockets, k => k.Kind == "engine");
        foreach (var o in s.Openings.Where(o => o.Deck >= 0)) Assert.InRange(o.Position.Y, s.Decks[o.Deck].FloorY, s.Decks[o.Deck].FloorY + s.Decks[o.Deck].Headroom);
        // Fighters have no decks, and the windows of vehicles are cut by BodyShell and checked in VehicleTests
        if (cls is not (ShipClass.Fighter or ShipClass.Vehicle)) Assert.NotEmpty(s.Openings);
    });

    [Theory, MemberData(nameof(All))]
    public void LayoutIsDeterministic(string family, ShipClass cls, string design)
    {
        var r = new ShipRecipe(family, cls, 9, design);
        Assert.Equal(GlbExporter.Write(Family.Build(r), 16), GlbExporter.Write(Family.Build(r), 16));
    }
}
