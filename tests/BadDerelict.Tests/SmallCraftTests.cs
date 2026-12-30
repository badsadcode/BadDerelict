using System.Numerics;
using System.Text;
using System.Text.Json;
using BadDerelict.Core;
using BadDerelict.Core.Export;
using BadDerelict.Core.Families;
using BadDerelict.Core.Interiors;
using BadDerelict.Render;

namespace BadDerelict.Tests;

/// <summary>Dropships, on their own and in a hangar, and escape pods.</summary>
public class SmallCraftTests
{
    private const int Craft = 40, Mums = 10;
    private static ShipModel Drop(string yard, ulong seed, int detail = 0, string? parts = null) => Family.Build(new(yard, ShipClass.Dropship, seed, null, parts) { Detail = detail });
    /// <summary>"grubb" is the freighter, "grubb warship" the armed one.</summary>
    private static ShipModel Mother(string yard, ulong seed, bool craft, bool pods, int detail = 0, string? parts = null) =>
        Family.Build(new(yard.Split(' ')[0], yard.EndsWith("warship") ? ShipClass.Warship : ShipClass.Freighter, seed, "mothership", parts) { Detail = detail, WithDropship = craft, WithPods = pods });
    private static TheoryData<string, ulong> Each(IEnumerable<string> yards, int seeds) { var d = new TheoryData<string, ulong>(); foreach (string y in yards) for (ulong i = 1; i <= (ulong)seeds; i++) d.Add(y, i); return d; }
    private static IEnumerable<string> Yards => Family.All.Select(f => f.Key);
    private static IEnumerable<string> Mothers => Family.All.SelectMany(f => new[] { f.Key, f.Key + " warship" });
    public static TheoryData<string, ulong> Dropships() => Each(Yards, Craft);
    public static TheoryData<string, ulong> Motherships() => Each(Mothers, Mums);
    public static TheoryData<string, ulong> FewMotherships() => Each(Mothers, 4);
    private static readonly Body[] Bodies = [Body.Person, Body.Bulky];

    [Theory] [MemberData(nameof(Dropships))]
    public void DropshipFitsTheHangarAndSeatsEight(string yard, ulong seed)
    {
        var s = Drop(yard, seed); var m = s.Interior!; var (lo, hi) = s.Bounds(); var size = DropshipPlan.Size;
        Assert.True(lo.Y > -.02f && lo.Y < .12f, $"stands at {lo.Y}"); Assert.True(hi.Y <= size.Y + .01f, $"{hi.Y} m tall"); Assert.True(MathF.Max(hi.X, -lo.X) <= size.X / 2 + .01f, $"{hi.X} m to the side"); Assert.True(hi.Z <= size.Z / 2 + .01f && lo.Z >= -size.Z / 2 - .01f, $"from {lo.Z} to {hi.Z}");
        Assert.Equal(["cockpit", "troop_bay"], m.Rooms.Select(r => r.Name).Order()); Assert.Equal(8, m.Slots.Count(q => q.Kind == "seat")); Assert.Equal(2, m.Slots.Count(q => q.Kind == "pilot_seat"));
        foreach (var body in Bodies) { var w = new Walker(m, body).Report(); Assert.True(w.Ok, JsonSerializer.Serialize(w)); }
        Assert.Contains(s.Sockets, k => k.Kind == "engine"); Assert.Equal(s.Sockets.Count, Drop(yard, seed, 1).Sockets.Count);
        Assert.True(new Renderer(s, 16).BackfaceRatio(8000) is var bad && bad < .01f, $"{string.Join(",", s.Parts.Values)}: {bad} inside-out faces");
        // Nothing of the outside is in the cabin or where the ramp swings
        var ramp = m.Movers.Single(v => v.Kind == "ramp"); foreach (float open in new[] { 0, .3f, .6f, 1 }) Assert.DoesNotContain(ramp.Solids, q => s.Mesh.AnyInside(Swept(ramp, q, open)));
    }

    /// <summary>A small box in the middle of a turning part.</summary>
    private static Box Swept(Mover v, Box q, float open) { var c = Vector3.Transform(q.Centre, v.Pose(open)); return new Box(c, c).Grow(.3f); }

    [Theory] [MemberData(nameof(Dropships))]
    public void DropshipSkinIsClosed(string yard, ulong seed)
    {
        var s = Drop(yard, seed); var m = s.Interior!; var holes = m.Windows.Select(w => w.Tunnel.Grow(.35f)).ToList();
        foreach (var r in m.Rooms) foreach (float z in Enumerable.Range(0, 40).Select(i => r.Box.Min.Z + .05f + i * .15f).Where(z => z < r.Box.Max.Z)) foreach (float side in new[] { -1f, 1f })
            foreach (var (y, dir) in new[] { (r.Box.Max.Y, new Vector3(side, 1, 0)), (r.Box.Max.Y - .3f, new(side, .3f, 0)), (r.Floor, new(side, -1, 0)), (r.Floor + .6f, new(side, 0, 0)), (r.Box.Max.Y, new(side * .2f, 1, 0)) })
            {
                var p = new Vector3(side * (r.Box.Max.X - .02f), y, z) + Vector3.Normalize(dir) * .03f; if (holes.Any(h => h.Contains(p))) continue;
                Assert.False(s.Mesh.IsClear(p, Vector3.Normalize(dir), 9), $"{string.Join(",", s.Parts.Values)}: {r.Name} shows at {p}");
            }
    }

    [Fact]
    public void DropshipPartsVaryAndCanBeChosen()
    {
        foreach (string yard in Yards)
        {
            var all = Enumerable.Range(1, 60).Select(i => Drop(yard, (ulong)i, 2)).ToList(); Assert.True(all.Select(s => string.Join(",", s.Parts.Values)).Distinct().Count() > 38, yard);
            foreach (var slot in all[0].Parts.Keys) { var options = all.Select(s => s.Parts[slot]).Distinct().ToList(); Assert.True(options.Count >= 3, slot); foreach (string o in options) Assert.Equal(o, Drop(yard, 5, 2, $"{slot}={o}").Parts[slot]); }
            Assert.Throws<ArgumentException>(() => Drop(yard, 1, 0, "wheels=99")); Assert.Throws<ArgumentException>(() => Drop(yard, 1, 0, "gear=99"));
        }
    }

    [Fact]
    public void SmallCraftNeedAMothership()
    {
        Assert.Throws<ArgumentException>(() => Family.Build(new("grubb", ShipClass.Freighter, 1) { WithDropship = true })); Assert.Throws<ArgumentException>(() => Family.Build(new("choir", ShipClass.Warship, 1) { WithPods = true }));
        Assert.Contains("does not fit", Assert.Throws<ArgumentException>(() => Mother("grubb", 1, true, false, 0, "craft=8x5x2.5")).Message);
    }

    [Theory] [MemberData(nameof(Motherships))]
    public void MothershipWorksWithBoth(string yard, ulong seed)
    {
        var plain = Mother(yard, seed, false, false); var s = Mother(yard, seed, true, true); var m = s.Interior!; Assert.Equal(plain.Name, s.Name); Assert.Equal(plain.Parts, s.Parts);
        Assert.Equal(m.Rooms.Count, m.Rooms.Select(r => r.Name).Distinct().Count()); Assert.Equal(m.Slots.Count, m.Slots.Select(q => q.Name).Distinct().Count()); Assert.Equal(m.Movers.Count, m.Movers.Select(v => v.Name).Distinct().Count());
        Assert.Equal(plain.Interior!.Rooms.Select(r => (r.Name, r.Box)), m.Rooms.Take(plain.Interior.Rooms.Count).Select(r => (r.Name, r.Box)));
        foreach (var body in Bodies) { var w = new Walker(m, body).Report(); Assert.True(w.Ok, JsonSerializer.Serialize(w)); }
        var dock = DockCheck.Run(s)!; Assert.True(dock.Ok, JsonSerializer.Serialize(dock));
        Assert.Contains(m.Rooms, r => r.Name == "dropship_troop_bay"); Assert.Equal(16, m.Slots.Count(q => q.Name!.StartsWith("escape_pod_") && q.Kind == "seat"));
        foreach (var r in m.Rooms.Where(r => !r.Visiting)) foreach (var q in m.Rooms.Where(q => q.Id < r.Id && !q.Visiting)) Assert.False(r.Box.Overlaps(q.Box, .01f), $"{r.Name} and {q.Name}");
        Assert.True(new Renderer(s, 16).BackfaceRatio(15000) < .01f, "inside-out faces");
    }

    /// <summary>All the way out, over the whole width of a pod, nothing of the ship is in the way. And the berth has no gaps into the hull.</summary>
    [Theory] [MemberData(nameof(Motherships))]
    public void PodsFlyFree(string yard, ulong seed)
    {
        var s = Mother(yard, seed, false, true); var m = s.Interior!; Assert.Equal(4, m.Pods.Count);
        foreach (var p in m.Pods)
        {
            var side = Vector3.Cross(Vector3.UnitY, p.Out);
            for (float a = -1.4f; a < 1.5f; a += .35f) for (float y = -1.4f; y < 1.5f; y += .35f) { if (MathF.Abs(a) + MathF.Abs(y) > 2.3f) continue; Assert.True(s.Mesh.IsClear(p.Shell.Pivot + p.Out * .3f + side * a + new Vector3(0, y, 0), p.Out, EscapePod.Flight + 5), $"{string.Join(",", s.Parts.Values)}: {p.Room.Name} is blocked"); }
            foreach (var d in new[] { side, -side, Vector3.UnitY, -Vector3.UnitY }) for (float x = .1f; x < p.Skin; x += .3f) Assert.False(s.Mesh.IsClear(p.Shell.Pivot + p.Out * x, d, 1.9f), $"{p.Room.Name} has a gap in its berth");
        }
    }

    [Theory] [MemberData(nameof(FewMotherships))]
    public void LevelsOfDetailAgree(string yard, ulong seed)
    {
        var a = Mother(yard, seed, true, true); int hull = a.Mesh.TriangleCount;
        for (int d = 1; d <= ShipRecipe.Shell; d++)
        {
            var s = Mother(yard, seed, true, true, d); var m = s.Interior!; Assert.Equal(a.Interior!.Rooms.Select(r => (r.Name, r.Box)), m.Rooms.Select(r => (r.Name, r.Box))); Assert.Equal(a.Interior.Slots, m.Slots); Assert.Equal(a.Interior.Solids, m.Solids);
            Assert.Equal(a.Interior.Movers.Select(v => (v.Name, v.Pivot)), m.Movers.Select(v => (v.Name, v.Pivot))); foreach (var (v, q) in a.Interior.Movers.Zip(m.Movers)) Assert.Equal(v.Solids, q.Solids);
            if (d < ShipRecipe.Shell) { Assert.True(s.Mesh.TriangleCount < hull * .6f, $"level {d}: {s.Mesh.TriangleCount} of {hull}"); hull = s.Mesh.TriangleCount; }
        }
        string craft = yard.Split(' ')[0]; int full = Drop(craft, seed).Mesh.TriangleCount; for (int d = 1; d < ShipRecipe.Shell; d++) { int n = Drop(craft, seed, d).Mesh.TriangleCount; Assert.True(n < full * .6f, $"dropship level {d}: {n} of {full}"); full = n; }
    }

    /// <summary>Whoever moves the node of a pod moves its cabin, seats, lamp and hatch.</summary>
    [Fact]
    public void ExportedPodsKeepTheirCabin()
    {
        foreach (string yard in Yards)
        {
            var s = Mother(yard, 2, true, true); var glb = GlbExporter.Write(s, 16); var nodes = JsonDocument.Parse(Encoding.UTF8.GetString(glb, 20, BitConverter.ToInt32(glb, 12))).RootElement.GetProperty("nodes").EnumerateArray().ToList();
            string Name(JsonElement n) => n.GetProperty("name").GetString()!; IEnumerable<JsonElement> Kids(JsonElement n) => n.TryGetProperty("children", out var c) ? c.EnumerateArray().Select(i => nodes[i.GetInt32()]) : []; Vector3 At(JsonElement n) => n.TryGetProperty("translation", out var t) ? new(t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle()) : default;
            Assert.Equal(nodes.Count, nodes.Select(Name).Distinct().Count());
            foreach (var p in s.Interior!.Pods)
            {
                var pod = nodes.Single(n => Name(n) == p.Room.Name); var cabin = Kids(pod).Single(n => Name(n) == "room_" + p.Room.Name); Assert.Equal(2, Kids(pod).Count(n => Name(n).Contains("_hatch_")));
                var seat = Kids(cabin).Single(n => Name(n) == p.Room.Name + "_seat_1"); Assert.True(p.Room.Box.Contains(At(pod) + At(cabin) + At(seat)), $"{Name(seat)} is not in its pod");
            }
            Assert.Contains(nodes, n => Name(n) == "dropship_hull"); Assert.Contains(nodes, n => Name(n) == "dropship_ramp");
            using var json = JsonDocument.Parse(GlbExporter.Sidecar(s)); Assert.NotEmpty(json.RootElement.GetProperty("interior").GetProperty("ramps").EnumerateArray());
        }
    }

    [Fact]
    public void RampComesDownForWhoeverIsNearAndTheCabinCanBeWalkedInto()
    {
        var m = Drop("grubb", 1).Interior!; var e = new Explorer(m); e.Visit(m.Rooms.Single(r => r.Name == "troop_bay")); var ramp = m.Ramps.Single(); var way = new Vector2(0, -1);
        for (int i = 0; i < 600 && e.Feet.Y > ramp.Foot.Y + .2f; i++) { e.Walk(way * .05f); e.Advance(1 / 30f); } Assert.True(e.Feet.Y <= ramp.Foot.Y + .2f, $"stuck at {e.Feet}");
        for (int i = 0; i < 600 && e.Room?.Name != "troop_bay"; i++) { e.Walk(-way * .05f); e.Advance(1 / 30f); } Assert.Equal("troop_bay", e.Room?.Name);
    }

    [Fact]
    public void PassengersFlyWithTheirPodAndCannotStepOut()
    {
        var m = Mother("kestrane", 3, false, true).Interior!; var e = new Explorer(m); var pod = m.Pods[0]; e.Visit(pod.Room); for (int i = 0; i < 60; i++) e.Advance(1 / 30f); Assert.Same(pod, e.Pod); var before = e.Eye;
        e.PodsWanted = true; for (int i = 0; i < 600; i++) { e.Walk(new Vector2(-pod.Out.X, 0) * .05f); e.Advance(1 / 30f); }
        Assert.Same(pod, e.Pod); Assert.InRange(Vector3.Dot(e.Eye - before, pod.Out), EscapePod.Flight - 3, EscapePod.Flight + 3); Assert.False(e.BigPartsMoving);
        foreach (var v in m.Movers.Where(v => v.Carrier == pod.Shell)) Assert.True(Vector3.Distance(e.PoseOf(v).Translation, v.Pivot) > EscapePod.Flight - 1, v.Name);
        // Back home the hatch works again
        e.PodsWanted = false; for (int i = 0; i < 900 && e.Pod != null; i++) { e.Advance(1 / 30f); if (!e.BigPartsMoving) e.Walk(new Vector2(-pod.Out.X, 0) * .05f); } Assert.Equal("corridor", e.Room?.Kind);
        // Somebody who stayed on the ship cannot walk into the empty berth
        e.PodsWanted = true; for (int i = 0; i < 600; i++) { e.Walk(new Vector2(pod.Out.X, 0) * .05f); e.Advance(1 / 30f); } Assert.Null(e.Pod);
    }
}
