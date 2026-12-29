using System.Numerics;
using System.Text;
using System.Text.Json;
using BadDerelict.Core;
using BadDerelict.Core.Export;
using BadDerelict.Core.Families;
using BadDerelict.Core.Interiors;
using BadDerelict.Render;

namespace BadDerelict.Tests;

public class InteriorTests
{
    private static ShipModel Ship(ulong seed) { var s = Family.Build(new("halvorn", ShipClass.Freighter, seed, "bulk")); s.BuildInterior(); return s; }

    [Theory] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(7)] [InlineData(8)]
    public void EveryRoomCanBeWalkedTo(ulong seed)
    {
        var s = Ship(seed); var r = new Walker(s.Interior!).Report();
        Assert.True(r.Ok, JsonSerializer.Serialize(r));
        Assert.DoesNotContain(s.Interior!.Rooms, q => q.Kind == "?");
        foreach (var kind in new[] { "bridge", "engine room", "cargo hold", "loading bay", "mess hall", "med bay", "captain", "stairs", "lift" }) Assert.Contains(s.Interior!.Rooms, q => q.Kind == kind);
    }

    private static ShipModel Other(string what, ulong seed)
    {
        var s = Family.Build(what switch { "hauler" => new("grubb", ShipClass.Freighter, seed), "lifter" => new("halvorn", ShipClass.Freighter, seed, "lifter"), "bulk" => new("halvorn", ShipClass.Freighter, seed, "bulk"), "assembled" => new("halvorn", ShipClass.Warship, seed), _ => new ShipRecipe("halvorn", ShipClass.Warship, seed, "monolith") });
        s.BuildInterior(); return s;
    }

    [Theory] [CombinatorialShips(1, 2, 3, 4, 5, 6, 7, 8)]
    public void OtherShipsCanBeWalkedToo(string what, ulong seed)
    {
        var s = Other(what, seed); var m = s.Interior!; var r = new Walker(m).Report();
        Assert.True(r.Ok, JsonSerializer.Serialize(r)); Assert.DoesNotContain(m.Rooms, q => q.Kind == "?");
        foreach (var kind in new[] { "bridge", "captain", "engine room", "mess hall" }) Assert.Contains(m.Rooms, q => q.Kind == kind);
        for (int i = 0; i < m.Rooms.Count; i++) for (int j = 0; j < i; j++) Assert.False(m.Rooms[i].Box.Overlaps(m.Rooms[j].Box, .01f), $"{m.Rooms[i].Kind} {i} and {m.Rooms[j].Kind} {j}");
        Assert.True(m.Windows.Count >= 4, $"only {m.Windows.Count} real windows");
        if (what == "monolith") { Assert.Equal(2, m.Windows.Count(w => w.IsField)); Assert.True(m.Slots.Count(q => q.Kind == "fighter") >= 4); }
    }

    /// <summary>Looking outward from behind any wall there must be hull. A room that pokes through its armour leaves a hole here.</summary>
    [Theory] [CombinatorialShips(2, 4, 5, 6, 7, 8)] [InlineData("bulk", 1ul)] [InlineData("bulk", 2ul)] [InlineData("assembled", 36ul)] [InlineData("assembled", 48ul)] [InlineData("assembled", 73ul)] [InlineData("assembled", 77ul)] [InlineData("assembled", 100ul)]
    public void NoRoomPokesThroughTheHull(string what, ulong seed)
    {
        var s = Other(what, seed); var m = s.Interior!; var rd = new Renderer(s, 16); var bad = new List<string>();
        foreach (var r in m.Rooms)
        {
            var (c, h) = (r.Box.Centre, r.Box.Size / 2);
            foreach (var n in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ })
            {
                var u = MathF.Abs(n.Y) > .5f ? Vector3.UnitX : Vector3.UnitY; var v = Vector3.Cross(n, u);
                for (int i = -2; i <= 2; i++) for (int j = -2; j <= 2; j++)
                {
                    var p = c + (n * (Vector3.Abs(n) * h).Length() + u * (Vector3.Abs(u) * h).Length() * (i * .47f + .013f) + v * (Vector3.Abs(v) * h).Length() * (j * .47f + .017f)) + n * .02f; // off-centre: a ray exactly along the hull's centre seam slips through
                    if (m.Doors.Any(d => Vector3.Distance(d.Position + new Vector3(0, d.Height / 2, 0), p) < MathF.Max(d.Width, d.Height) * .75f) || m.Windows.Any(w => w.Tunnel.Grow(.3f).Contains(p)) || rd.Clearance(p, n) < 199) continue;
                    bad.Add($"{r.Kind} {r.Id} at {p} facing {n}");
                }
            }
        }
        Assert.True(bad.Count == 0, $"{bad.Count}: " + string.Join("; ", bad.Take(14)));
    }

    [Theory] [InlineData(1)] [InlineData(4)] [InlineData(7)]
    public void RoomsDoNotOverlapAndStayInsideTheHull(ulong seed)
    {
        var s = Ship(seed); var rooms = s.Interior!.Rooms; var (lo, hi) = s.Bounds();
        for (int i = 0; i < rooms.Count; i++) { Assert.True(new Box(lo, hi).Contains(rooms[i].Box.Min) && new Box(lo, hi).Contains(rooms[i].Box.Max)); for (int j = 0; j < i; j++) Assert.False(rooms[i].Box.Overlaps(rooms[j].Box, .01f), $"{rooms[i].Kind} {i} and {rooms[j].Kind} {j}"); }
        Assert.True(new Renderer(s, 16).BackfaceRatio(15000) < .01f);
    }

    [Fact]
    public void WindowsAreRealHolesYouCanSeeSpaceThrough()
    {
        var s = Ship(1); var m = s.Interior!; Assert.True(m.Windows.Count >= 15); var rd = new Renderer(s, 16); int open = 0;
        foreach (var w in m.Windows)
        {
            // From just inside the pane, straight out: nothing may be in the way for most of them.
            var o = s.Openings[w.Opening]; var n = Vector3.Normalize(o.Normal with { Y = 0 }); var c = w.Tunnel.Centre;
            if (rd.Clearance(c, n) >= 60) open++;
            Assert.True(rd.Clearance(c, -n) > MathF.Abs(Vector3.Dot(w.Tunnel.Size, n)) / 2, "window tunnel does not reach its room");
        }
        Assert.True(open >= m.Windows.Count * .9f, $"{open} of {m.Windows.Count} windows have a clear view");
    }

    // The walker is only worth something if it notices broken ships.
    [Fact]
    public void WalkerNoticesABlockedDoor()
    {
        var m = Ship(1).Interior!; var room = m.Rooms.First(r => r.Kind == "med bay");
        foreach (var d in m.Doors.Where(d => d.A == room.Id || d.B == room.Id)) m.Solids.Add(new(d.Position - new Vector3(1, 0, 1), d.Position + new Vector3(1, 2.2f, 1)));
        var r = new Walker(m).Report(); Assert.False(r.Ok); Assert.Contains($"med bay {room.Id}", r.Unreachable);
    }

    [Fact]
    public void WalkerNoticesMissingStairs()
    {
        var m = Ship(1).Interior!; var shafts = m.Rooms.Where(r => r.Kind == "stairs").ToList();
        m.Solids.RemoveAll(s => shafts.Any(r => r.Box.Grow(-.05f).Overlaps(s)));
        var r = new Walker(m).Report(); Assert.False(r.Ok); Assert.Empty(r.Unreachable); Assert.NotEmpty(r.StairsOnlyUnreachable); // lifts still work
    }

    [Fact]
    public void WalkerNoticesAHoleInAWall()
    {
        var m = Ship(1).Interior!; var room = m.Rooms.First(r => r.Kind == "bridge"); var c = room.Box.Centre;
        m.Solids.RemoveAll(s => s.Max.X > room.Box.Max.X && s.Size.X < .3f && MathF.Abs(s.Centre.Z - c.Z) < 9 && s.Min.Y >= room.Floor - .01f && s.Max.Y < room.Box.Max.Y + .1f);
        m.Solids.Add(new(new(room.Box.Max.X, room.Floor - .2f, room.Box.Min.Z), new(room.Box.Max.X + 3, room.Floor, room.Box.Max.Z)));
        Assert.True(new Walker(m).Report().Leaks > 0);
    }

    [Fact]
    public void ExportCarriesRoomsLightsAndSlots()
    {
        var s = Ship(2); var g = GlbExporter.Write(s, 16); Assert.Equal(g, GlbExporter.Write(Ship(2), 16));
        using var j = JsonDocument.Parse(Encoding.UTF8.GetString(g, 20, BitConverter.ToInt32(g, 12))); var names = j.RootElement.GetProperty("nodes").EnumerateArray().Select(n => n.GetProperty("name").GetString()!).ToList();
        Assert.Equal(s.Interior!.Rooms.Count, names.Count(n => n.StartsWith("room_"))); Assert.Equal(s.Interior.Lights.Count, names.Count(n => n.StartsWith("light_"))); Assert.Equal(s.Interior.Slots.Count, names.Count(n => n.StartsWith("slot_")));
        using var side = JsonDocument.Parse(GlbExporter.Sidecar(s)); Assert.Equal(s.Interior.Solids.Count, side.RootElement.GetProperty("interior").GetProperty("collision").GetArrayLength());
    }

    [Fact]
    public void ShipsWithoutInteriorsSaySo() => Assert.Contains("no interior", Assert.Throws<ArgumentException>(() => Family.Build(new("grubb", ShipClass.Fighter, 1)).BuildInterior()).Message);
}

/// <summary>Every new layout at each of the given seeds.</summary>
public sealed class CombinatorialShipsAttribute(params int[] seeds) : Xunit.Sdk.DataAttribute
{
    public override IEnumerable<object[]> GetData(System.Reflection.MethodInfo m) => from w in new[] { "hauler", "lifter", "monolith" } from s in seeds select new object[] { w, (ulong)s };
}
