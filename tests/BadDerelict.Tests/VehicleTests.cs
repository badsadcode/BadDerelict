using System.Numerics;
using System.Text;
using System.Text.Json;
using BadDerelict.Core;
using BadDerelict.Core.Export;
using BadDerelict.Core.Families;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Vehicles;
using BadDerelict.Render;

namespace BadDerelict.Tests;

/// <summary>Scouts, rovers and haulers of every yard. Everything is measured on the finished triangles, not on what the builder believes.</summary>
public class VehicleTests
{
    private static readonly int Seeds = int.TryParse(Environment.GetEnvironmentVariable("VEHICLE_SEEDS"), out int n) ? n : 16;
    private static readonly string[] Kinds = [Family.Scout, Family.Rover, Family.HeavyHauler];
    private static ShipModel Car(string yard, string kind, ulong seed, int detail = 0, string? parts = null) => Family.Build(new(yard, ShipClass.Vehicle, seed, kind, parts) { Detail = detail });
    private static string What(ShipModel s) => $"{s.Recipe.Family} {s.Recipe.Design} {s.Recipe.Seed} ({string.Join(",", s.Parts.Select(p => $"{p.Key}={p.Value}"))})";
    public static TheoryData<string, string, ulong> Vehicles() => Some(Seeds);
    public static TheoryData<string, string, ulong> Few() => Some(4);
    private static TheoryData<string, string, ulong> Some(int seeds) { var d = new TheoryData<string, string, ulong>(); foreach (var f in Family.All) foreach (string k in Kinds) for (ulong i = 1; i <= (ulong)seeds; i++) d.Add(f.Key, k, i); return d; }
    private static MeshBuilder Placed(InteriorModel m, Mover v, float doors, Drive drive) => v.Placed(InteriorModel.PoseOf(v, q => q.Kind == "door" ? doors : 0, drive));
    private static IEnumerable<Vector3> Around(int n) { for (int i = 0; i < n; i++) { float y = 1 - 2 * (i + .5f) / n, r = MathF.Sqrt(1 - y * y), a = i * 2.399963f; yield return new(r * MathF.Cos(a), y, r * MathF.Sin(a)); } }
    private static List<Vector3> Eyes(InteriorModel m) => m.Slots.Where(q => q.Kind.EndsWith("_seat")).Select(q => q.Position + new Vector3(0, InteriorModel.SeatedEye, 0) + q.Forward * .02f).ToList();

    [Theory] [MemberData(nameof(Vehicles))]
    public void StandsOnItsWheelsAndFitsAHangar(string yard, string kind, ulong seed)
    {
        var s = Car(yard, kind, seed); var m = s.Interior!; var (lo, hi) = s.Bounds(); var size = MothershipPlan.DefaultCraft;
        Assert.True(MathF.Max(hi.X, -lo.X) <= size.X / 2 && hi.Y <= size.Y && MathF.Max(hi.Z, -lo.Z) <= size.Z / 2, $"{What(s)}: {lo} to {hi}"); Assert.True(lo.Y is > -.04f and < .02f, $"{What(s)} stands at {lo.Y}");
        Assert.Equal(m.Movers.Count, m.Movers.Select(v => v.Name).Distinct().Count()); Assert.Equal(m.Slots.Count, m.Slots.Select(v => v.Name).Distinct().Count());
        Assert.Equal(1, m.Slots.Count(q => q.Kind == "driver_seat")); Assert.True(m.Slots.Count(q => q.Kind.EndsWith("_seat")) >= 2); Assert.Contains(m.Movers, v => v.Kind == "door"); Assert.Contains(m.Slots, q => q.Kind == "entry"); Assert.Contains(s.Sockets, k => k.Kind == "engine");
        Assert.InRange(m.Wheels.Count, 4, 8); foreach (var w in m.Wheels) { Assert.Equal(w.Radius, w.Centre.Y, 3); Assert.Contains(m.Movers, v => v.Name == w.Name); }
        // Wheels of one side do not touch each other
        foreach (var g in m.Wheels.GroupBy(w => w.Centre.X > 0)) { var row = g.OrderBy(w => w.Centre.Z).ToList(); for (int i = 1; i < row.Count; i++) Assert.True(row[i].Centre.Z - row[i - 1].Centre.Z > row[i].Radius * 2 + .02f, What(s)); }
        Assert.True(new Renderer(s, 16).BackfaceRatio(8000) is var bad && bad < .01f, $"{What(s)}: {bad} inside-out faces");
    }

    /// <summary>At full lock and full travel, no tyre touches the bodywork or a door, open or shut.</summary>
    [Theory] [MemberData(nameof(Vehicles))]
    public void WheelsTurnFreely(string yard, string kind, ulong seed)
    {
        var s = Car(yard, kind, seed); var m = s.Interior!; var doors = m.Movers.Where(v => v.Kind == "door").SelectMany(v => new[] { Placed(m, v, 0, default), Placed(m, v, .5f, default), Placed(m, v, 1, default) }).ToList();
        foreach (var steer in new[] { -1f, 0, 1 }) foreach (float bounce in new[] { -1f, 1 }) foreach (var v in m.Movers.Where(v => v.Turns == Turns.Wheel && v.Pivot.X > 0))
        {
            var w = v.Wheel!; var pose = InteriorModel.PoseOf(v, _ => 0, new(steer, bounce, 0)); const int n = 20;
            foreach (float x in new[] { -.48f, 0, .48f }) for (int i = 0; i < n; i++)
            {
                Vector3 P(int k) { float a = MathF.Tau * k / n; return Vector3.Transform(new(x * w.Width, (w.Radius + .01f) * MathF.Cos(a), (w.Radius + .01f) * MathF.Sin(a)), pose); }
                var from = P(i); var d = P(i + 1) - from; float l = d.Length(); d /= l; Assert.True(s.Mesh.IsClear(from, d, l), $"{What(s)}: {w.Name} rubs at {from}, steer {steer}, bounce {bounce}"); Assert.True(doors.All(q => q.IsClear(from, d, l)), $"{What(s)}: {w.Name} hits a door at {from}, steer {steer}");
            }
        }
    }

    /// <summary>Follows points of every door along its swing.</summary>
    [Theory] [MemberData(nameof(Vehicles))]
    public void DoorsSwingFree(string yard, string kind, ulong seed)
    {
        var s = Car(yard, kind, seed); var m = s.Interior!;
        foreach (var v in m.Movers.Where(v => v.Kind == "door"))
        {
            var points = v.Mesh.Build(1).SelectMany(q => q.Vertices).Select(q => q.Position).Distinct().ToList(); points = [.. points.Where((_, i) => i % (points.Count / 160 + 1) == 0)];
            foreach (var p in points)
            {
                // Right beside the hinge things may touch, as they do
                var arm = p - v.Axis * Vector3.Dot(p, v.Axis); if (arm.Length() < .12f) continue; Vector3 At(float t) => Vector3.Transform(p, InteriorModel.PoseOf(v, _ => t, default)); const int n = 14; var last = At(.1f);
                for (int i = 1; i <= n; i++) { var now = At(.1f + .9f * i / n); var d = now - last; float l = d.Length(); if (l > 1e-4f) Assert.True(s.Mesh.IsClear(last, d / l, l), $"{What(s)}: {v.Name} hits something at {last}, open {.1f + .9f * i / n}"); last = now; Assert.True(now.Y > -.02f, $"{What(s)}: {v.Name} digs into the ground"); }
            }
        }
    }

    /// <summary>The cabin has no holes, nothing from outside pokes in, heads fit under the roof and the driver sees the road.</summary>
    [Theory] [MemberData(nameof(Vehicles))]
    public void CabinIsClosedAndHasAView(string yard, string kind, ulong seed)
    {
        var s = Car(yard, kind, seed); var m = s.Interior!; var room = new MeshBuilder(); room.Append(m.Rooms[0].Mesh); foreach (var v in m.Movers.Where(v => v.Kind == "door")) room.Append(Placed(m, v, 0, default)); var eyes = Eyes(m); int open = 0, all = 0;
        foreach (var eye in eyes) foreach (var d in Around(160))
        {
            float inside = room.Reach(eye, d, 30), hull = s.Mesh.Reach(eye, d, 30); all++; if (inside >= 30) { open++; Assert.True(hull < 6, $"{What(s)}: a hole in the direction {d}"); }
            // The jamb behind the gap of a door does not count: it has the lining right beside it
            else if (hull < inside - .02f) Assert.True(Around(26).Any(q => room.Reach(eye + d * hull, q, .02f, true) < .02f), $"{What(s)}: something pokes into the cabin at {eye + d * hull}");
        }
        Assert.True(open <= all * .012f, $"{What(s)}: {open} of {all} views leave through a gap");
        foreach (var eye in eyes) foreach (var d in Around(40)) if (d.Y > -.2f) Assert.True(room.Reach(eye, d, .5f) > .1f, $"{What(s)}: head at {eye} touches the cabin");
        // The road, somewhere between 9 and 30 m ahead
        var driver = eyes[0]; Assert.True(new[] { 9f, 13, 20, 30 }.Any(z => { var d = new Vector3(driver.X * .6f, 0, driver.Z + z) - driver; float l = d.Length(); d /= l; return room.Reach(driver, d, l, true, false) >= l && s.Mesh.IsClear(driver, d, l); }), $"{What(s)}: the driver cannot see the road");
    }

    [Theory] [MemberData(nameof(Few))]
    public void LevelsOfDetailAgree(string yard, string kind, ulong seed)
    {
        var a = Car(yard, kind, seed); int hull = a.Mesh.TriangleCount, gear = a.Interior!.Movers.Sum(v => v.Mesh.TriangleCount);
        for (int d = 1; d <= ShipRecipe.Shell; d++)
        {
            var s = Car(yard, kind, seed, d); var m = s.Interior!; Assert.Equal(a.Interior.Slots, m.Slots); Assert.Equal(a.Interior.Solids, m.Solids); Assert.Equal(a.Interior.Wheels, m.Wheels); Assert.Equal(a.Interior.Rooms.Select(r => r.Box), m.Rooms.Select(r => r.Box)); Assert.Equal(a.Sockets.Count, s.Sockets.Count);
            Assert.Equal(a.Interior.Movers.Select(v => (v.Name, v.Pivot, v.Axis, v.Angle)), m.Movers.Select(v => (v.Name, v.Pivot, v.Axis, v.Angle)));
            if (d < ShipRecipe.Shell) { int n = m.Movers.Sum(v => v.Mesh.TriangleCount); Assert.True(s.Mesh.TriangleCount < hull * .72f && n < gear * .75f, $"{What(s)} level {d}: hull {s.Mesh.TriangleCount} of {hull}, movers {n} of {gear}"); hull = s.Mesh.TriangleCount; gear = n; }
        }
    }

    [Fact]
    public void PartsVaryAndCanBeChosen()
    {
        foreach (var f in Family.All) foreach (string kind in Kinds)
        {
            var all = Enumerable.Range(1, 60).AsParallel().Select(i => Car(f.Key, kind, (ulong)i, 2)).ToList(); Assert.True(all.Select(s => string.Join(",", s.Parts.Values)).Distinct().Count() > 30, $"{f.Key} {kind}");
            foreach (var slot in all[0].Parts.Keys) { var options = all.Select(s => s.Parts[slot]).Distinct().ToList(); Assert.True(options.Count >= 2, slot); foreach (string o in options) Assert.Equal(o, Car(f.Key, kind, 5, 2, $"{slot}={o}").Parts[slot]); }
            Assert.Throws<ArgumentException>(() => Car(f.Key, kind, 1, 0, "sails=big")); Assert.Throws<ArgumentException>(() => Car(f.Key, kind, 1, 0, "tyres=square"));
        }
        Assert.Throws<ArgumentException>(() => Car("grubb", "submarine", 1));
    }

    /// <summary>Wheels stay upright whatever the arm does, and both halves of a damper stay in line.</summary>
    [Theory] [MemberData(nameof(Few))]
    public void SuspensionMoves(string yard, string kind, ulong seed)
    {
        var m = Car(yard, kind, seed).Interior!; Matrix4x4 At(Mover v, Drive d) => InteriorModel.PoseOf(v, _ => 0, d);
        foreach (var v in m.Movers) Assert.True(Vector3.Distance(At(v, default).Translation, v.Pivot) < 1e-3f, v.Name);
        foreach (var v in m.Movers.Where(v => v.Turns == Turns.Wheel))
        {
            var w = v.Wheel!; foreach (float bounce in new[] { -1f, 1 }) { var p = At(v, new(0, bounce, 0)); Assert.InRange((p.Translation.Y - v.Pivot.Y) * bounce, w.Travel * .75f, w.Travel * 1.25f); Assert.True(Vector3.Distance(Vector3.TransformNormal(Vector3.UnitX, p), Vector3.UnitX) < 1e-3f, w.Name); }
            var turned = Vector3.TransformNormal(Vector3.UnitZ, At(v, new(1, 0, 0))); Assert.Equal(w.Steer, MathF.Atan2(turned.X, turned.Z) * 180 / MathF.PI, 1);
            var rolled = Vector3.TransformNormal(Vector3.UnitY, At(v, new(0, 0, .1f))); Assert.True(rolled.Z > 0, "rolls forward");
        }
        foreach (var v in m.Movers.Where(v => v.Turns == Turns.Damper))
        {
            Assert.Equal(v, v.Aim!.Aim); foreach (float bounce in new[] { -1f, 1 }) { var here = At(v, new(0, bounce, 0)); var there = At(v.Aim, new(0, bounce, 0)).Translation; var was = Vector3.Normalize(v.Aim.Pivot - v.Pivot); Assert.True(Vector3.Dot(Vector3.Normalize(Vector3.TransformNormal(was, here)), Vector3.Normalize(there - here.Translation)) > .999f, v.Name); }
        }
    }

    /// <summary>In the file, a wheel hangs on its hub and the hub on its arm, so that a game only has to turn nodes.</summary>
    [Theory] [MemberData(nameof(Few))]
    public void FilesCarryTheRunningGear(string yard, string kind, ulong seed)
    {
        var s = Car(yard, kind, seed); var m = s.Interior!; var nodes = Nodes(GlbExporter.Write(s, 16)); var by = nodes.ToDictionary(n => n.GetProperty("name").GetString()!); var parent = new Dictionary<int, int>();
        for (int i = 0; i < nodes.Count; i++) if (nodes[i].TryGetProperty("children", out var kids)) foreach (var k in kids.EnumerateArray()) Assert.True(parent.TryAdd(k.GetInt32(), i), "a node hangs in two places");
        Vector3 At(int i) => (nodes[i].TryGetProperty("translation", out var t) ? new Vector3(t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle()) : default) + (parent.TryGetValue(i, out int p) ? At(p) : default);
        foreach (var v in m.Movers)
        {
            int i = nodes.IndexOf(by[v.Name]); Assert.True(Vector3.Distance(At(i), v.Pivot) < 1e-3f, $"{v.Name} is at {At(i)}, not {v.Pivot}"); Assert.Equal(v.Carrier?.Name ?? "movers", nodes[parent[i]].GetProperty("name").GetString()); Assert.True(nodes[i].TryGetProperty("mesh", out _), v.Name + " is empty");
            var extras = nodes[i].GetProperty("extras"); Assert.True(extras.TryGetProperty(v.Turns switch { Turns.Suspension => "travel", Turns.Hub => "steer", Turns.Wheel => "radius", Turns.Damper => "lookAt", _ => "angle" }, out var data), v.Name);
            if (v.Turns == Turns.Damper) Assert.Contains(data.GetString()!, by.Keys);
        }
        using var json = JsonDocument.Parse(GlbExporter.Sidecar(s)); Assert.Equal(m.Wheels.Count, json.RootElement.GetProperty("interior").GetProperty("wheels").GetArrayLength());
        // Coarse versions are interchangeable, node by node; the collision file has a box for each wheel and door
        foreach (int d in new[] { 1, 2 }) Assert.Equal(by.Keys.Order(), Nodes(GlbExporter.Write(Car(yard, kind, seed, d), 16)).Select(n => n.GetProperty("name").GetString()!).Order());
        var solid = Nodes(GlbExporter.WriteCollision(Car(yard, kind, seed, ShipRecipe.Shell))).Select(n => n.GetProperty("name").GetString()!).ToList(); foreach (var v in m.Movers.Where(v => v.Kind is "door" or "wheel")) Assert.Contains("collision_" + v.Name, solid);
        static List<JsonElement> Nodes(byte[] glb) => JsonDocument.Parse(Encoding.UTF8.GetString(glb, 20, BitConverter.ToInt32(glb, 12))).RootElement.GetProperty("nodes").EnumerateArray().ToList();
    }

    /// <summary>Walk up, get in, try every seat, get out again, for every door.</summary>
    [Theory] [MemberData(nameof(Few))]
    public void OneCanGetInAndOut(string yard, string kind, ulong seed)
    {
        var m = Car(yard, kind, seed).Interior!; var e = new Explorer(m); int seats = m.Slots.Count(q => q.Kind.EndsWith("_seat")); void Wait(float t) { for (; t > 0; t -= 1 / 60f) e.Advance(1 / 60f); }
        Assert.Null(e.Seat); Assert.Equal(0, e.Feet.Y, 2); Assert.NotNull(e.Hint); Assert.NotNull(e.Facing); Wait(2); var door = m.Movers.First(v => v.Kind == "door"); Assert.NotEqual(door.Pose(0), e.PoseOf(door));
        Assert.True(e.Go(1)); Wait(3); Assert.NotNull(e.Seat); Assert.False(e.Travelling); Assert.Equal(door.Pose(0), e.PoseOf(door)); var sat = new HashSet<string>();
        for (int i = 0; i < seats; i++) { sat.Add(e.Seat!.Name!); var at = e.Eye; e.Walk(new(1, 1)); Assert.Equal(at, e.Eye); Assert.True(e.Go(-1)); Wait(1.5f); } Assert.Equal(seats, sat.Count);
        Assert.True(e.Go(1)); Wait(3); Assert.Null(e.Seat); Assert.Equal(0, e.Feet.Y, 2); Assert.Null(e.Room);
        // The ground ends somewhere, and nobody walks through the bodywork
        for (int i = 0; i < 40; i++) { e.Walk(new Vector2(MathF.Cos(i * 2.4f), MathF.Sin(i * 2.4f)) * 6); Assert.True(new Vector2(e.Feet.X, e.Feet.Z).Length() < Explorer.GroundRadius(m)); Assert.DoesNotContain(m.Solids, q => q.Max.Y > .5f && q.Min.Y < 1.6f && q.Contains(e.Feet with { Y = Math.Clamp(1, q.Min.Y, q.Max.Y) })); }
        // Pushed down on its springs, the wheels still touch the ground
        e.DriveWanted = new(1, 1, 0); Wait(2); Assert.True(e.GroundHeight > .03f); e.DriveWanted = default; Wait(2); Assert.Equal(0, e.GroundHeight, 3);
    }
}
