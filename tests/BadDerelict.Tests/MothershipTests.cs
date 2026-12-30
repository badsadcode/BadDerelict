using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using BadDerelict.Core;
using BadDerelict.Core.Export;
using BadDerelict.Core.Families;
using BadDerelict.Core.Interiors;
using BadDerelict.Render;

namespace BadDerelict.Tests;

/// <summary>What a game may rely on when it asks for a mothership, whatever the yard and the seed. "grubb" is the freighter, "grubb warship" the armed one.</summary>
public class MothershipTests
{
    private static ShipModel Ship(string yard, ulong seed, int detail = 0, string? parts = null) => Family.Build(new(yard.Split(' ')[0], Class(yard), seed, "mothership", parts) { Detail = detail });
    private static ShipClass Class(string yard) => yard.EndsWith("warship") ? ShipClass.Warship : ShipClass.Freighter;
    private static readonly string[] All = [.. Family.All.SelectMany(f => new[] { f.Key, f.Key + " warship" })];
    private static TheoryData<string, ulong> Each(int seeds) { var d = new TheoryData<string, ulong>(); foreach (string y in All) for (ulong i = 1; i <= (ulong)seeds; i++) d.Add(y, i); return d; }
    public static TheoryData<string, ulong> Seeds() => Each(24);
    public static TheoryData<string, ulong> FewSeeds() => Each(6);
    public static TheoryData<string> Yards() => new(All);
    private static readonly string[] Required = ["bridge", "armoury", "workshop", "clone_bay", "mess_hall", "crew_quarters", "engine_room", "hangar", "stairs", "lift"];
    private static readonly string[] Always =
    [
        .. Enumerable.Range(1, 8).SelectMany(i => new[] { $"crew_quarters_spawn_{i}", $"armoury_locker_{i}", $"clone_bay_clone_tank_{i}", $"bridge_star_map_place_{i}" }), "bridge_star_map_1", "hangar_dock_1", "hangar_ramp_1",
        "workshop_workbench_1", "workshop_workbench_2", "workshop_workbench_3", "engine_room_console_1", "mess_hall_counter_1",
    ];

    [Theory] [MemberData(nameof(Seeds))]
    public void ServesItsCrew(string yard, ulong seed)
    {
        var s = Ship(yard, seed); var m = s.Interior!; Assert.All(Required, n => Assert.Contains(m.Rooms, r => r.Name == n)); Assert.All(Always, n => Assert.Contains(m.Slots, q => q.Name == n));
        Assert.Equal(m.Rooms.Count, m.Rooms.Select(r => r.Name).Distinct().Count()); Assert.Equal(m.Slots.Count, m.Slots.Select(q => q.Name).Distinct().Count()); Assert.Equal(m.Movers.Count, m.Movers.Select(v => v.Name).Distinct().Count());
        for (int i = 0; i < m.Rooms.Count; i++) for (int j = 0; j < i; j++) Assert.False(m.Rooms[i].Box.Overlaps(m.Rooms[j].Box, .01f), $"{m.Rooms[i].Name} and {m.Rooms[j].Name}");
        foreach (var body in new[] { Body.Person, m.Body }) { var w = new Walker(m, body).Report(); Assert.True(w.Ok, JsonSerializer.Serialize(w)); }
        var dock = DockCheck.Run(s)!; Assert.True(dock.Ok, JsonSerializer.Serialize(dock)); Assert.InRange(dock.BridgeToArmoury!.Value, 5, 60); Assert.InRange(dock.ArmouryToHangar!.Value, 5, 30);
        var (lo, hi) = s.Bounds(); Assert.InRange(hi.Z - lo.Z, 98, Class(yard) == ShipClass.Warship ? 170 : 150);
    }

    /// <summary>From just outside every room there has to be hull on the way to space.</summary>
    [Theory] [MemberData(nameof(Seeds))]
    public void RoomsStayInsideTheHull(string yard, ulong seed)
    {
        var s = Ship(yard, seed); var m = s.Interior!; var holes = m.Windows.Select(w => w.Tunnel.Grow(.6f)).ToList();
        foreach (var r in m.Rooms.Where(r => !r.Exposed))
            foreach (var w in r.Walls) for (float u = .3f; u < w.Length; u += 1.1f) foreach (float v in new[] { .1f, r.Box.Size.Y - .1f })
            {
                var p = w.Point(u, v, -.12f); if (m.Rooms.Any(q => q.Box.Grow(.25f).Contains(p - w.Normal * .3f)) || holes.Any(h => h.Contains(p))) continue;
                Assert.False(s.Mesh.IsClear(p, -w.Normal, 60), $"{r.Name} shows at {p}");
            }
    }

    /// <summary>A window is no use when armour lies over it. The view may end at another part of the ship, but not right behind the glass.</summary>
    [Theory] [MemberData(nameof(Seeds))]
    public void WindowsAreNotCovered(string yard, ulong seed)
    {
        var s = Ship(yard, seed); var m = s.Interior!;
        foreach (var w in m.Windows.Where(w => !w.IsGate))
        {
            var o = s.Openings[w.Opening]; var t = w.Tunnel; var side = Vector3.Cross(Vector3.UnitY, o.Normal); int seen = 0;
            foreach (float u in new[] { -.3f, 0, .3f }) foreach (float v in new[] { -.3f, 0, .3f }) if (s.Mesh.IsClear(t.Centre + side * u * o.Width + Vector3.UnitY * v * o.Height, o.Normal, Vector3.Dot(t.Size, Vector3.Abs(o.Normal)) / 2 + 2.5f)) seen++;
            Assert.True(seen >= 3, $"{m.Rooms[w.Room].Name} at {o.Position}: {seen} of 9 clear");
        }
    }

    [Theory] [MemberData(nameof(FewSeeds))]
    public void MovingPartsAreShutThenOutOfTheWay(string yard, ulong seed)
    {
        var m = Ship(yard, seed).Interior!; Assert.Equal(2, m.Movers.Count(v => v.Kind == "hangar_door")); Assert.Single(m.Movers, v => v.Kind == "lift_car");
        Assert.All(m.Movers, v => Assert.True(v.Mesh.TriangleCount > 0 && v.Solids.Count > 0, v.Name));
        foreach (var d in m.Doors.Where(d => d.HasLeaf))
        {
            var leaves = m.Movers.Where(v => v.Kind == "door" && v.Rooms[0] == d.A && v.Rooms[1] == d.B).ToList(); Assert.NotEmpty(leaves); var side = Vector3.Cross(Vector3.UnitY, d.Normal);
            float Covered(float open) => leaves.Sum(v => { var (lo, hi) = v.Placed(open).Extent(); float c = Vector3.Dot(d.Position, Vector3.Abs(side)), a = Vector3.Dot(lo, Vector3.Abs(side)) - c, e = Vector3.Dot(hi, Vector3.Abs(side)) - c; return MathF.Max(0, MathF.Min(e, d.Width / 2) - MathF.Max(a, -d.Width / 2)); });
            Assert.True(Covered(0) > d.Width - .05f, leaves[0].Name + " leaves a gap"); Assert.True(Covered(1) < .15f, leaves[0].Name + " does not open");
        }
        // The hangar doors open outward and never sweep through the hangar
        foreach (var v in m.Movers.Where(v => v.Kind == "hangar_door")) foreach (float o in new[] { 0, .25f, .5f, .75f, 1 }) Assert.False(v.Placed(o).AnyInside(m.Rooms[v.Rooms[0]].Box.Grow(-.02f)), v.Name);
    }

    [Theory] [MemberData(nameof(FewSeeds))]
    public void EveryDetailLevelHasTheSameRoomsAndMarkers(string yard, ulong seed)
    {
        var full = Ship(yard, seed); int hull = full.Mesh.TriangleCount, rooms = full.Interior!.Rooms.Sum(r => r.Mesh.TriangleCount);
        for (int d = 1; d <= ShipRecipe.Shell; d++)
        {
            var s = Ship(yard, seed, d); var m = s.Interior!; Assert.Equal(full.Interior.Rooms.Select(r => (r.Name, r.Box)), m.Rooms.Select(r => (r.Name, r.Box))); Assert.Equal(full.Interior.Slots, m.Slots); Assert.Equal(full.Interior.Solids, m.Solids);
            Assert.Equal(full.Interior.Movers.Select(v => (v.Name, v.Pivot)), m.Movers.Select(v => (v.Name, v.Pivot))); Assert.Equal(full.Openings, s.Openings);
            if (d == ShipRecipe.Shell) continue; // nobody sees that one
            int h = s.Mesh.TriangleCount, i = m.Rooms.Sum(r => r.Mesh.TriangleCount); Assert.True(h < hull * .6f, $"level {d}: hull {h} of {hull}"); Assert.True(i < rooms * .75f, $"level {d}: rooms {i} of {rooms}"); (hull, rooms) = (h, i);
        }
    }

    [Theory] [MemberData(nameof(FewSeeds))]
    public void GeometryIsSound(string yard, ulong seed)
    {
        var s = Ship(yard, seed); Assert.All(s.SubMeshes, m => Assert.All(m.Vertices, v => Assert.True(float.IsFinite(v.Position.LengthSquared()) && MathF.Abs(v.Normal.Length() - 1) < .01f)));
        Assert.True(new Renderer(s, 16).BackfaceRatio(15000) < .01f, "inside-out faces"); Assert.Contains(s.Sockets, k => k.Kind == "engine"); Assert.Single(s.Sockets, k => k.Kind == "hangar");
    }

    public static TheoryData<string, ulong> ArmedSeeds() { var d = new TheoryData<string, ulong>(); foreach (var f in Family.All) for (ulong i = 1; i <= Guns; i++) d.Add(f.Key + " warship", i); return d; }
    private const ulong Guns = 24;

    /// <summary>The armed ones have something to fire, at every level of detail, and none of it is aimed at the ship itself.</summary>
    [Theory] [MemberData(nameof(ArmedSeeds))]
    public void GunsPointAwayFromTheShip(string yard, ulong seed)
    {
        var s = Ship(yard, seed); var guns = s.Sockets.Where(k => k.Kind is "weapon" or "turret" or "point_defence").ToList(); Assert.True(guns.Count >= 4, $"{guns.Count} guns"); Assert.Equal(guns, Ship(yard, seed, 1).Sockets.Where(k => k.Kind is "weapon" or "turret" or "point_defence"));
        foreach (var g in guns.Where(g => g.Kind == "weapon")) Assert.True(s.Mesh.IsClear(g.Position + g.Direction * (g.Size * .5f + .3f), g.Direction, 200), $"{string.Join(",", s.Parts.Values)}: weapon at {g.Position} is blocked");
        foreach (var g in guns) Assert.False(s.Interior!.Rooms.Any(r => r.Box.Contains(g.Position)), $"gun at {g.Position} is indoors");
    }

    [Theory] [MemberData(nameof(Yards))]
    public void SeedsChangeTheOutline(string yard)
    {
        var all = Enumerable.Range(1, 40).Select(i => Ship(yard, (ulong)i, 2)).ToList(); Assert.True(all.Select(s => string.Join(",", s.Parts.Values)).Distinct().Count() > 34);
        foreach (var slot in all[0].Parts.Keys) Assert.True(all.Select(s => s.Parts[slot]).Distinct().Count() >= 3, slot);
    }

    [Theory] [MemberData(nameof(Yards))]
    public void HasToBeAskedFor(string yard)
    {
        var f = Family.Find(yard.Split(' ')[0]); Assert.Contains("mothership", f.Designs(Class(yard))); Assert.DoesNotContain("mothership", f.SeedDesigns(Class(yard)));
        Assert.Throws<ArgumentException>(() => Ship(yard, 1, 0, "craft=90x9x4")); Assert.Throws<ArgumentException>(() => Ship(yard, 1, 0, "hangar=roof")); Assert.Throws<ArgumentException>(() => Ship(yard, 1, 0, "wheels=4"));
    }

    public static TheoryData<string, string> Crafts() { var d = new TheoryData<string, string>(); foreach (string y in All) foreach (string c in new[] { "13x9.4x4.4", "8x5x2.5", "18x14x4.5", "16x6x3" }) d.Add(y, c); return d; }

    /// <summary>Every nose has to stay out of the way, so all of them are tried with every craft.</summary>
    [Theory] [MemberData(nameof(Crafts))]
    public void HangarFollowsTheCraft(string yard, string craft)
    {
        foreach (string gate in new[] { "bow", "port", "starboard" })
        {
            var tried = new HashSet<string>(); string slot = yard == "choir" ? "head" : "nose";
            for (ulong seed = 1; seed <= 24 && tried.Count < 4; seed++)
            {
                var hull = Ship(yard, seed, ShipRecipe.Shell, $"craft={craft},hangar={gate}"); if (!tried.Add(hull.Parts[slot])) continue; Assert.Equal(gate, hull.Parts["hangar"]);
                var s = Ship(yard, seed, 0, $"craft={craft},hangar={gate}"); var d = DockCheck.Run(s)!; Assert.True(d.Ok, $"{gate} {hull.Parts[slot]} seed {seed} " + JsonSerializer.Serialize(d));
            }
            Assert.True(tried.Count >= 3);
        }
    }

    /// <summary>Half of Europe writes 9,4 for 9.4. The PC's regional settings must not change a ship or refuse its recipe.</summary>
    [Fact]
    public void RegionalSettingsDoNotMatter()
    {
        static (byte[] Glb, string Json, string Plan) Export() { var s = Ship("grubb", 3, 0, "craft=13x9.4x4.4"); return (GlbExporter.Write(s, 16), GlbExporter.Sidecar(s), DeckPlan.Svg(s)); }
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; var plain = Export();
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pl-PL"); Assert.Equal("9,4", 9.4f.ToString()); var polish = Export();
            Assert.Equal(plain.Glb, polish.Glb); Assert.Equal(plain.Json, polish.Json); Assert.Equal(plain.Plan, polish.Plan);
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Theory] [MemberData(nameof(Yards))]
    public void FilesShareTheirNodeNames(string yard)
    {
        static List<string> Names(byte[] glb) => JsonDocument.Parse(Encoding.UTF8.GetString(glb, 20, BitConverter.ToInt32(glb, 12))).RootElement.GetProperty("nodes").EnumerateArray().Select(n => n.GetProperty("name").GetString()!).ToList();
        var a = Names(GlbExporter.Write(Ship(yard, 1), 16)); var other = Names(GlbExporter.Write(Ship(yard == "grubb" ? "choir warship" : "grubb", 2), 16)); // names hold across yards too
        Assert.Equal(a, Names(GlbExporter.Write(Ship(yard, 1, 1), 16))); Assert.Equal(a.Count, a.Distinct().Count());
        foreach (string n in new[] { "hull", "rooms", "movers", "sockets", "hangar_door_upper", "hangar_door_lower", "lift_car", "room_bridge" }.Concat(Always)) { Assert.Contains(n, a); Assert.Contains(n, other); }
        Assert.Equal(a.Where(n => n.StartsWith("door_") || n.StartsWith("room_")).Order(), other.Where(n => n.StartsWith("door_") || n.StartsWith("room_")).Order());
        var c = Names(GlbExporter.WriteCollision(Ship(yard, 1, ShipRecipe.Shell))); foreach (string n in new[] { "collision_hull", "collision_room_bridge", "collision_hangar_door_upper", "collision_lift_car" }) Assert.Contains(n, c);
    }
}
