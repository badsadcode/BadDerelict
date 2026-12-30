using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Interiors;

/// <summary>
/// The numbers that the hull and the cabin of a dropship have to agree on. The ground is y = 0 and the origin lies below the middle of the
/// craft, so placing one on a mothership's dock marker parks it.
/// </summary>
/// <param name="Glass">Two points (z, y) on the slope of the windscreen, upper one first.</param>
public sealed record DropshipPlan(Vector2 GlassTop, Vector2 GlassFoot)
{
    /// <summary>Everything stays inside this box: width, height, length.</summary>
    public static readonly Vector3 Size = MothershipPlan.DefaultCraft;
    public const float Floor = .96f, Tall = 2.4f, Tail = -6, Aft = -5.7f, Wall = .5f, Front = 3.9f, BayHalf = 1.8f, CabHalf = 1.5f;
    public const float RampWide = 2.2f, RampTall = 2.2f, RampLong = 2.3f, RampThick = .16f, FootHeight = .15f;
    public const float GlassHalf = 1.2f, GlassLow = .9f, GlassHigh = 2.2f;
    /// <summary>Degrees the ramp swings, from upright to resting on the ground.</summary>
    public static readonly float RampAngle = 90 + MathF.Asin((Floor - FootHeight) / RampLong) * 180 / MathF.PI;
    /// <summary>Where the windscreen is at a height.</summary>
    public float GlassAt(float y) => float.Lerp(GlassTop.X, GlassFoot.X, (y - GlassTop.Y) / (GlassFoot.Y - GlassTop.Y));
}

public sealed partial class Planner
{
    /// <summary>Cockpit for two and a bay with a seat for everybody, open to the tail over a ramp. The same on every seed.</summary>
    public InteriorModel Dropship(DropshipPlan p, Hull body, int crew = 8)
    {
        const float y = DropshipPlan.Floor, h = DropshipPlan.Tall, wide = DropshipPlan.RampWide, tall = DropshipPlan.RampTall, tail = DropshipPlan.Tail, aft = DropshipPlan.Aft;
        m = new() { Crew = crew, Body = Body.Bulky };
        var bay = Named("troop_bay", "troop bay", -DropshipPlan.BayHalf, DropshipPlan.BayHalf, y, h, aft, DropshipPlan.Wall); var cab = Named("cockpit", "cockpit", -DropshipPlan.CabHalf, DropshipPlan.CabHalf, y, h, DropshipPlan.Wall + Gap, DropshipPlan.Front);
        Connect(bay, cab, new(0, y, DropshipPlan.Wall + Gap / 2), Z, 1.6f, 2.15f);

        // Windscreen: the pane replaces the sloping skin of the nose
        float low = y + DropshipPlan.GlassLow, high = y + DropshipPlan.GlassHigh, half = DropshipPlan.GlassHalf, z0 = p.GlassAt(low), z1 = p.GlassAt(high); var f = cab.Walls[3]; float um = f.Length / 2;
        f.Holes.Add(new(um - half, um + half, DropshipPlan.GlassLow, DropshipPlan.GlassHigh, true)); ship.Openings.Add(new(-1, new(0, (low + high) / 2, (z0 + z1) / 2), Z, half * 2, high - low));
        m.Windows.Add(new(ship.Openings.Count - 1, cab.Id, new(new(-half, low, DropshipPlan.Front), new(half, high, z0)), .3f) { Lean = z0 - z1 });
        foreach (float s in new[] { -1f, 1f }) { Port(cab, body, 2.75f, 1.2f, s); m.Windows[^1] = m.Windows[^1] with { Reach = .07f, Snug = true }; }

        // Tail ramp
        var back = bay.Walls[2]; back.Holes.Add(new(back.Length / 2 - wide / 2, back.Length / 2 + wide / 2, 0, tall, true)); ship.Openings.Add(new(-1, new(0, y + tall / 2, tail), -Z, wide, tall));
        m.Windows.Add(new(ship.Openings.Count - 1, bay.Id, new(new(-wide / 2, y, tail), new(wide / 2, y + tall, aft)), .5f, true, true) { IsRamp = true }); bay.KeepClear.Add(new(new(-1, y, aft), new(1, y + tall, aft + 1.3f)));
        float drop = y - DropshipPlan.FootHeight; m.Ramps.Add(new("ramp", new(0, y, tail), new(0, DropshipPlan.FootHeight, tail - MathF.Sqrt(DropshipPlan.RampLong * DropshipPlan.RampLong - drop * drop)), wide));
        m.Start = new(0, y, DropshipPlan.Wall + Gap + .8f); return m;
    }
}

public sealed partial class RoomBuilder
{
    /// <summary>Raked pane with a deep sill, which doubles as the top of the instrument panel.</summary>
    private void Windscreen(CutWindow c, Wall w, Hole h, float depth)
    {
        float top = depth - c.Lean; var up = Vector3.UnitY; Vector3 P(float u, float v, float d) => w.Point(u, v, -d);
        Face(b, Surf.WallDark, P(h.U0, h.V0, 0), P(h.U1, h.V0, 0), P(h.U1, h.V0, depth), P(h.U0, h.V0, depth), up); Face(b, Surf.WallDark, P(h.U0, h.V1, 0), P(h.U1, h.V1, 0), P(h.U1, h.V1, top), P(h.U0, h.V1, top), -up);
        foreach (float u in new[] { h.U0, h.U1 }) Face(b, Surf.WallDark, P(u, h.V0, 0), P(u, h.V0, depth), P(u, h.V1, top), P(u, h.V1, 0), u == h.U0 ? w.U : -w.U);
        const float back = .03f; Vector3 A = P(h.U0, h.V0, depth - back), B = P(h.U1, h.V0, depth - back), C = P(h.U1, h.V1, top - back), D = P(h.U0, h.V1, top - back); foreach (var n in new[] { w.Normal, -w.Normal }) Face(b, Surf.Clear, A, B, C, D, n);
        foreach (float t in new[] { .3f, .7f }) b.Beam(Surf.Dark, Vector3.Lerp(A, B, t), Vector3.Lerp(D, C, t), .07f, .12f, .1f);
        foreach (float t in new[] { .18f, .5f, .82f }) { var q = Vector3.Lerp(P(h.U0, h.V0, .22f), P(h.U1, h.V0, .22f), t); b.Block(Surf.Dark, q, .5f, .16f, .3f, .05f); }
    }

    /// <summary>Tail gate that swings down on its lower edge and becomes the way out. Its inner face is what people walk on.</summary>
    private void TailRamp(CutWindow c, Wall wall)
    {
        var t = c.Tunnel; var side = Vector3.UnitX; const float thick = DropshipPlan.RampThick; float w = t.Size.X, l = DropshipPlan.RampLong, inside = c.Tunnel.Size.Y - .03f; var way = m.Ramps[0];
        m.Solids.Add(new(t.Min - V(0, .2f, 0), t.Max with { Y = t.Min.Y })); m.Solids.Add(new(t.Min with { Y = t.Max.Y }, t.Max + V(0, .2f, 0))); m.Solids.Add(new(t.Min - side * .2f, t.Max with { X = t.Min.X })); m.Solids.Add(new(t.Min with { X = t.Max.X }, t.Max + side * .2f));
        var v = new Mover(way.Group, "ramp", way.Group, way.Top) { Rooms = [c.Room], Axis = -Vector3.UnitX, Angle = DropshipPlan.RampAngle }; v.Mesh.MinSize = ship.Mesh.MinSize * .4f; var q = v.Mesh;
        q.Beam(Surf.Trim, V(0, inside / 2, -.05f), V(0, inside / 2, -.005f), w - .04f, inside, 0); q.Beam(Surf.Hull, V(0, l / 2, -thick), V(0, l / 2, -.05f), w - .05f, l - .02f, 0); // the tongue on top reaches behind the lintel's outer lip
        for (int i = 0; i < 9; i++) q.Beam(Surf.Dark, V(-w / 2 + .3f, .22f + i * .21f, -.006f), V(w / 2 - .3f, .22f + i * .21f, -.006f), .02f, .05f, 0); // treads
        foreach (float s in new[] { -1f, 1f })
        {
            q.Beam(Surf.Accent, V(s * (w / 2 - .13f), .1f, -.004f), V(s * (w / 2 - .13f), inside - .08f, -.004f), .1f, .012f, 0); q.Beam(Surf.Dark, V(s * (w / 2 - .32f), .12f, -thick - .03f), V(s * (w / 2 - .32f), l - .2f, -thick - .03f), .16f, .08f, .1f);
            q.Cylinder(Surf.Metal, V(s * (w / 2 - .5f), .03f, -.08f), V(s * (w / 2 - .12f), .03f, -.08f), .07f, 10);
        }
        for (int i = 0; i < 3; i++) q.Beam(Surf.Dark, V(-w / 2 + .5f, .5f + i * .6f, -thick - .02f), V(w / 2 - .5f, .5f + i * .6f, -thick - .02f), .06f, .12f, 0);
        v.Solids.Add(new(V(-w / 2, 0, -thick), V(w / 2, l, 0))); m.Movers.Add(v);
    }
}

public sealed partial class Furnisher
{
    /// <summary>Two seats side by side under the windscreen.</summary>
    private void Cockpit()
    {
        var f = room.Walls[3]; foreach (float s in new[] { -1f, 1f }) Must(1, () => PilotStation(f, f.Length / 2 + s * .74f));
        float y = room.Floor; var c = room.Box.Centre; // switches overhead, between the two
        b.With(Shapes.Frame(V(0, room.Box.Max.Y - .02f, room.Box.Max.Z - .75f), Vector3.UnitX, -Vector3.UnitY, -Vector3.UnitZ), () => { b.Block(Surf.Trim, Vector3.Zero, .8f, .1f, .7f, .03f); for (int i = 0; i < 24; i++) b.Block(r.Pick(Surf.Dark, Surf.Dark, Surf.Decal, Surf.Accent, Surf.LightRed, Surf.LightGreen), V((i % 6 - 2.5f) * .115f, .1f, (i / 6 - 1.5f) * .15f), .05f, .02f, .06f); });
        SmallThings(3);
    }

    private bool PilotStation(Wall f, float u) => Try(Shapes.Frame(f.Point(u, 0, .08f), f.U, Vector3.UnitY, f.Normal), V(1.44f, 1.4f, 1.62f), false, false, () =>
    {
        ConsoleShape(1.4f, .78f); PilotSeat(V(0, 0, 1.1f), .8f); foreach (float x in new[] { -.33f, .33f }) Screen(x, .8f, .1f, .5f, .3f, false);
        b.Cylinder(Surf.Dark, V(0, .6f, .6f), V(0, .82f, .74f), .02f, 6); b.Beam(Surf.Dark, V(-.16f, .84f, .75f), V(.16f, .84f, .75f), .05f, .05f); // yoke
    }, [new("pilot_seat", V(0, .45f, 1.1f), In), new("console", V(0, .78f, .45f), Out)], [new(V(-.7f, 0, 0), V(.7f, .8f, .65f)), new(V(-.3f, 0, .82f), V(.3f, 1.1f, 1.56f))]);

    /// <summary>Crash seats in two rows facing each other, with the aisle to the ramp between them.</summary>
    private void TroopBay()
    {
        var ramp = V(0, room.Floor, room.Box.Min.Z + m.Body.Threshold); stands.Add(ramp); int half = (m.Crew + 1) / 2;
        Row(half, room.Walls[0], 1, .7f, (w, u, i) => CrashSeat(w, u, i + 1)); Row(m.Crew - half, room.Walls[1], 1, .7f, (w, u, i) => CrashSeat(w, u, half + i + 1));
        // Grab rails, and paint that says which way is out
        foreach (float x in new[] { -.62f, .62f }) { b.Cylinder(Surf.Accent, V(x, room.Floor + 2.2f, room.Box.Min.Z + .3f), V(x, room.Floor + 2.2f, room.Box.Max.Z - .3f), .025f, 8); for (float z = room.Box.Min.Z + .5f; z < room.Box.Max.Z; z += 1.3f) b.Beam(Surf.Dark, V(x, room.Floor + 2.2f, z), V(x, room.Box.Max.Y, z), .04f, .04f, 0); }
        foreach (float s in new[] { -1f, 1f }) b.Block(Surf.Accent, V(s * .86f, room.Floor + .002f, room.Box.Centre.Z), .06f, .004f, room.Box.Size.Z - .5f);
        for (int i = 0; i < 9; i++) b.Block(i % 2 == 0 ? Surf.Accent : Surf.Dark, V(-1 + i * .25f, room.Floor + .002f, room.Box.Min.Z + .2f), .25f, .004f, .3f);
        for (int i = 0; i < 3; i++) b.With(Matrix4x4.CreateTranslation(0, room.Floor + .002f, room.Box.Min.Z + 1.5f + i * 1.4f), () => { foreach (float s in new[] { -1f, 1f }) b.Beam(Surf.Decal, V(0, 0, -.22f), V(s * .24f, 0, .02f), .07f, .006f, 0); });
        SmallThings(6);
    }

    private bool CrashSeat(Wall w, float u, int number, bool roomy = true) => Try(Shapes.Frame(w.Point(u, 0, .08f), w.U, Vector3.UnitY, w.Normal), V(.98f, 1.75f, .7f), false, roomy, () =>
    {
        b.Beam(Surf.Trim, V(0, 1.05f, 0), V(0, 1.05f, .07f), .8f, 1.35f, .08f); b.Beam(Surf.Fabric, V(0, .45f, .1f), V(0, .43f, .62f), .56f, .13f, .3f); b.Beam(Surf.Fabric, V(0, .98f, .06f), V(0, .98f, .2f), .52f, .85f, .2f); b.Beam(Surf.Fabric, V(0, 1.58f, .06f), V(0, 1.58f, .19f), .32f, .24f, .3f);
        foreach (float x in new[] { -.33f, .33f })
        {
            b.Beam(Surf.Trim, V(x, .62f, .1f), V(x, .62f, .5f), .07f, .06f); b.Beam(Surf.Trim, V(x * .75f, .08f, .5f), V(x * .75f, .4f, .16f), .05f, .05f, 0);
            Tube(Surf.Accent, [V(x * .72f, 1.55f, .08f), V(x * .72f, 1.55f, .34f), V(x * .72f, .86f, .36f)], .032f); // shoulder bars
        }
        b.Beam(Surf.Dark, V(-.26f, .9f, .37f), V(.26f, .9f, .37f), .08f, .16f, .2f); b.Beam(Surf.Dark, V(0, .18f, .02f), V(0, .18f, .3f), .5f, .26f, .1f);
        b.With(Shapes.Frame(V(.36f, 1.55f, .075f), -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitX), () => ShipParts.Marking(b, $"{number}", .1f));
    }, [new("seat", V(0, .52f, .4f), Out)], [new(V(-.42f, 0, 0), V(.42f, 1.75f, .3f)), new(V(-.3f, 0, .3f), V(.3f, .52f, .66f))]);

    /// <summary>Narrow things for the wall that is left over. Whatever does not fit stays ashore.</summary>
    private void SmallThings(int n)
    {
        for (int i = 0; i < n; i++) switch (r.Int(0, 4))
        {
            case 0: Lockers(1); break;
            case 1: OnWall(.45f, 1.4f, .22f, false, () => { b.Beam(Surf.Dark, V(0, 1, 0), V(0, 1, .05f), .36f, .7f, .05f); b.Tank(Surf.LightCase, V(0, .74f, .12f), V(0, 1.22f, .12f), .075f, 12); b.Cylinder(Surf.Dark, V(0, 1.2f, .12f), V(0, 1.3f, .12f), .025f, 8); }, new Mark("extinguisher", V(0, 1, .15f), Out)); break;
            case 2: OnWall(.6f, 1.6f, .26f, false, () => { b.Block(Surf.Decal, V(0, 1, .1f), .55f, .5f, .2f, .04f); b.Beam(Surf.LightRed, V(-.13f, 1.25f, .2f), V(.13f, 1.25f, .2f), .02f, .08f, 0); b.Beam(Surf.LightRed, V(0, 1.12f, .2f), V(0, 1.38f, .2f), .08f, .02f, 0); }, new Mark("first_aid", V(0, 1.25f, .2f), Out)); break;
            case 3: OnWall(.7f, 1.9f, .36f, false, () => { b.Block(Surf.Dark, V(0, .1f, .05f), .68f, 1.75f, .08f, .02f); b.Block(Surf.Trim, V(0, .1f, .18f), .68f, .3f, .3f, .02f); for (int k = 0; k < 3; k++) { float x = -.2f + k * .2f; b.Beam(Surf.Dark, V(x, .42f, .2f), V(x, .85f, .18f), .05f, .13f); b.Beam(Surf.Metal, V(x, .82f, .18f), V(x, 1.5f, .15f), .045f, .05f); b.Beam(Surf.Accent, V(x, .8f, .22f), V(x, .95f, .22f), .055f, .07f); } b.Beam(Surf.Metal, V(-.32f, 1.35f, .18f), V(.32f, 1.35f, .18f), .02f, .03f); }, new Mark("weapon_rack", V(0, 1, .3f), Out)); break;
            default: OnWall(.55f, .6f, .5f, true, () => Box3(r.Pick(Surf.Metal, Surf.Accent, Surf.Hull), 0, 0, .25f, .5f, .45f, .45f), new Mark("loot", V(0, .45f, .25f), Out)); break;
        }
    }
}
