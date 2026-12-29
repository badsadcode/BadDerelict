using System.Numerics;
using System.Text;
using System.Text.Json;
using BadDerelict.Core;
using BadDerelict.Core.Export;
using BadDerelict.Core.Families;
using BadDerelict.Core.Geometry;
using BadDerelict.Render;

namespace BadDerelict.Tests;

public class ShipTests
{
    public static TheoryData<string, ShipClass> All()
    {
        var d = new TheoryData<string, ShipClass>();
        foreach (var f in Family.All) foreach (var c in Enum.GetValues<ShipClass>()) d.Add(f.Key, c);
        return d;
    }

    [Theory, MemberData(nameof(All))]
    public void SameSeedGivesIdenticalShip(string family, ShipClass cls)
    {
        var a = GlbExporter.Write(Family.Build(new(family, cls, 42)), 16);
        var b = GlbExporter.Write(Family.Build(new(family, cls, 42)), 16);
        Assert.Equal(a, b);
    }

    [Theory, MemberData(nameof(All))]
    public void SeedChangesTheShape(string family, ShipClass cls)
    {
        var a = Family.Build(new(family, cls, 1)).Bounds(); var b = Family.Build(new(family, cls, 2)).Bounds();
        Assert.True(Vector3.Distance(a.max - a.min, b.max - b.min) > 0.05f);
    }

    [Theory, MemberData(nameof(All))]
    public void GeometryIsSoundAcrossSeeds(string family, ShipClass cls)
    {
        Parallel.For(1, 7, seed =>
        {
            var s = Family.Build(new(family, cls, (ulong)seed));
            Assert.InRange(s.Mesh.TriangleCount, 3000, 200_000);
            Assert.All(s.SubMeshes, m => Assert.All(m.Vertices, v => Assert.True(float.IsFinite(v.Position.LengthSquared()) && MathF.Abs(v.Normal.Length() - 1) < 0.01f)));
            Assert.True(new Renderer(s, 16).BackfaceRatio(15000) < 0.01f, $"inside-out faces, seed {seed}");
            Assert.Contains(s.Sockets, k => k.Kind == "engine");
        });
    }

    [Theory, MemberData(nameof(All))]
    public void GlbContainerIsWellFormed(string family, ShipClass cls)
    {
        var g = GlbExporter.Write(Family.Build(new(family, cls, 3)), 16);
        Assert.Equal("glTF", Encoding.ASCII.GetString(g, 0, 4));
        Assert.Equal(g.Length, BitConverter.ToInt32(g, 8));
        using var json = JsonDocument.Parse(Encoding.UTF8.GetString(g, 20, BitConverter.ToInt32(g, 12)));
        Assert.NotEmpty(json.RootElement.GetProperty("materials").EnumerateArray());
    }

    [Theory]
    [InlineData("grubb", ShipClass.Freighter)] [InlineData("grubb", ShipClass.Warship)] [InlineData("kestrane", ShipClass.Freighter)]
    [InlineData("kestrane", ShipClass.Warship)] [InlineData("choir", ShipClass.Freighter)] [InlineData("choir", ShipClass.Warship)]
    public void BigShipsReserveWalkableDecksAndWindowsBelongToThem(string family, ShipClass cls)
    {
        var s = Family.Build(new(family, cls, 1));
        Assert.NotEmpty(s.Decks); Assert.NotEmpty(s.Openings);
        Assert.All(s.Decks, d => Assert.True(d.Headroom >= 2.5f && d.MaxWidth >= 2.4f));
        Assert.Contains(s.Openings, o => o.Deck >= 0);
        Assert.All(s.Openings.Where(o => o.Deck >= 0), o => { var d = s.Decks[o.Deck]; Assert.InRange(o.Position.Y, d.FloorY, d.FloorY + d.Headroom); });
    }

    [Fact]
    public void UnknownDesignIsRejectedWithTheValidOnes()
    {
        var e = Assert.Throws<ArgumentException>(() => Family.Build(new("halvorn", ShipClass.Warship, 1, "donut")));
        Assert.Contains("monolith", e.Message);
    }

    [Fact]
    public void SeedsReachEveryDesign()
    {
        foreach (var f in Family.All) foreach (var c in Enum.GetValues<ShipClass>())
            if (f.SeedDesigns(c) is { Count: > 1 } all)
                Assert.Equal(all.Order(), Enumerable.Range(1, all.Count * 6).AsParallel().Select(i => f.Build(c, (ulong)i).Recipe.Design!).Distinct().Order());
    }

    [Fact]
    public void PaintVariesAcrossSeeds()
    {
        foreach (var f in Family.All)
            Assert.True(Enumerable.Range(1, 24).Select(i => f.Build(ShipClass.Fighter, (ulong)i).Palette[Surf.Hull].Color).Distinct().Count() >= 4, f.Key);
    }

    [Fact]
    public void PaintSurvivesExportWithoutClipping()
    {
        foreach (var f in Family.All)
            for (ulong i = 1; i <= 24; i++)
            {
                var p = f.Build(ShipClass.Fighter, i).Palette;
                foreach (var s in new[] { Surf.Hull, Surf.Accent, Surf.Dark, Surf.Metal })
                    Assert.True(Vector3.Max(p[s].Color, Vector3.Zero) is var c && MathF.Max(c.X, MathF.Max(c.Y, c.Z)) * GlbExporter.MaxTint <= 1, $"{f.Key} {s}");
            }
    }

    [Fact]
    public void RendererActuallyDrawsSomething()
    {
        var img = new Renderer(Family.Build(new("kestrane", ShipClass.Fighter, 1)), 16).Render(new(64, 36, Look: Look.Silhouette, Samples: 1));
        Assert.True(img.Rgb.Distinct().Count() >= 2);
    }
}
