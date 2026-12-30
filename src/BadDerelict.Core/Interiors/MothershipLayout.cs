using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;

namespace BadDerelict.Core.Interiors;

/// <summary>
/// The numbers that the hull and the rooms of a mothership have to agree on. z = 0 is the wall between the hangar (bow side) and the house.
/// </summary>
/// <param name="Craft">Largest craft the hangar takes: width, height, length.</param>
/// <param name="Gate">Direction the craft leaves in: bow (+Z), port (+X) or starboard (-X).</param>
/// <param name="Side">Which side of the shaft the armoury is on.</param>
/// <param name="Tube">Length of the passage between house and engine room.</param>
public sealed record MothershipPlan(Vector3 Craft, Vector3 Gate, float Side, float Tower, float Bridge, float Tube)
{
    public const float Low = -3.6f, Aft = -21, Level = 2.8f, Walk = 2.6f, Nose = 2, RampRoom = 5, EngineHalf = 6.5f, EngineLen = 15, EngineTall = 8.5f;
    public static readonly Vector3 DefaultCraft = new(9.4f, 4.4f, 13);
    public bool ToBow => Gate.Z > .5f;
    /// <summary>Hangar box, big enough to walk around the craft and lower a ramp behind it.</summary>
    public float HangarHalf => ToBow ? MathF.Max(7.3f, Craft.X / 2 + Walk) : (Craft.Z + RampRoom + Nose) / 2;
    public float HangarLen => ToBow ? Craft.Z + RampRoom + Nose : MathF.Max(11, Craft.X + 2 * Walk);
    public float HangarTall => Craft.Y + 1.5f;
    public float House => MathF.Max(10, ToBow ? 0 : HangarHalf);
    public float GateWide => Craft.X + 2.6f;
    public float GateTall => Craft.Y + 1.1f;
    public float EngineFront => Aft - .2f - Tube;
}

public sealed partial class Planner
{
    private Room Named(string name, string kind, float x0, float x1, float y, float h, float z0, float z1) { var r = Add(kind, MathF.Min(x0, x1), MathF.Max(x0, x1), y, h, z0, z1); r.Name = name; return r; }

    /// <summary>
    /// Home of a small crew. One shaft joins everything: hangar, armoury and workshop at its foot, mess and quarters above, bridge on top.
    /// Every room below exists on every seed; the seed mirrors the plan, turns the hangar and stretches what does not matter.
    /// </summary>
    /// <param name="gate">Where the hangar's outer skin is, along the gate's direction.</param>
    /// <param name="pods">Shape of the escape pods; null for a ship without any.</param>
    public InteriorModel Mothership(MothershipPlan p, Hull house, Hull tower, float gate, PodShape? pods = null, int crew = 8)
    {
        m = new() { Crew = crew, Body = Body.Bulky }; const float low = MothershipPlan.Low, h = MothershipPlan.Level, aft = MothershipPlan.Aft, sh = 1.6f, inX = sh + Gap, dw = 1.4f, dh = 2.4f, row = -8.6f, cross = row - Gap - 2.4f; float s = p.Side, H = p.House, mid = low + Pitch, top = low + 2 * Pitch, T = p.Tower;
        Door Pass(Room a, Room b, float x, float z, Vector3 n, float w = dw, bool leaf = true) => Connect(a, b, new(x, MathF.Max(a.Floor, b.Floor), z), n, w, dh, leaf);
        var stair = Named("stairs", "stairs", -sh, sh, low, 2 * Pitch + h, row, -2.9f); var lift = Named("lift", "lift", -sh, sh, low, 2 * Pitch + h, -2.7f, -Gap / 2);
        void Landing(Room r, float y, bool both = true) { float q = r.Box.Centre.X > 0 ? 1 : -1; Connect(stair, r, new(q * (sh + Gap / 2), y, row + .85f), X * q, 1.3f, dh); if (both) Connect(lift, r, new(q * (sh + Gap / 2), y, -1.4f), X * q, 1.4f, dh); }

        // Foot of the shaft: kit up on one side, tinker on the other, both open to the hangar
        var armoury = Named("armoury", "armoury", s * inX, s * H, low, h, row, -Gap / 2); var shop = Named("workshop", "workshop", -s * inX, -s * H, low, h, row, -Gap / 2);
        var hangar = Named("hangar", "hangar", -p.HangarHalf, p.HangarHalf, low, p.HangarTall, Gap / 2, Gap / 2 + p.HangarLen);
        Landing(armoury, low); Landing(shop, low); Pass(armoury, hangar, s * 4.7f, 0, Z, 2.2f); Pass(shop, hangar, -s * 4.7f, 0, Z, 2.2f);
        var lower = Named("lower_corridor", "corridor", -H, H, low, h, cross, row - Gap); Pass(lower, armoury, s * 4.6f, row - Gap / 2, Z); Pass(lower, shop, -s * 4.6f, row - Gap / 2, Z);
        var spine = Named("spine_corridor", "corridor", -1.2f, 1.2f, low, h, aft, cross - Gap); Pass(spine, lower, 0, cross - Gap / 2, Z, 1.8f, false);
        var clones = Named("clone_bay", "clone bay", s * 1.4f, s * H, low, h, aft, cross - Gap); Pass(lower, clones, s * 3.2f, cross - Gap / 2, -Z, 1.8f);
        float part = aft + 4.7f; var life = Named("life_support", "life support", -s * 1.4f, -s * H, low, h, aft, part - Gap / 2); var stores = Named("stores", "storage", -s * 1.4f, -s * H, low, h, part + Gap / 2, cross - Gap);
        Pass(spine, life, -s * 1.3f, aft + 2.3f, -s * X); Pass(lower, stores, -s * 5, cross - Gap / 2, -Z);
        // The long way aft
        float e1 = p.EngineFront; var engine = Named("engine_room", "engine room", -MothershipPlan.EngineHalf, MothershipPlan.EngineHalf, low, MothershipPlan.EngineTall, e1 - MothershipPlan.EngineLen, e1);
        var tube = Named("aft_passage", "corridor", -1.2f, 1.2f, low, h, e1 + Gap, aft - Gap); tube.Exposed = true; Pass(tube, spine, 0, aft - Gap / 2, Z, 1.8f); Pass(engine, tube, 0, e1 + Gap / 2, Z, 1.8f);

        // Living deck
        var mess = Named("mess_hall", "mess hall", s * inX, s * H, mid, h, row, -Gap / 2); var lounge = Named("lounge", "lounge", -s * inX, -s * H, mid, h, row, -Gap / 2); Landing(mess, mid); Landing(lounge, mid);
        var upper = Named("upper_corridor", "corridor", -H, H, mid, h, cross, row - Gap); Pass(upper, mess, s * 4.6f, row - Gap / 2, Z); Pass(upper, lounge, -s * 4.6f, row - Gap / 2, Z);
        var bunks = Named("crew_quarters", "crew quarters", s * .1f, s * H, mid, h, aft, cross - Gap); Pass(upper, bunks, s * 5, cross - Gap / 2, -Z, 1.8f);
        float half = -H / 2; var med = Named("med_bay", "med bay", -s * .1f, s * (half + .1f), mid, h, aft, cross - Gap); var wash = Named("washroom", "washroom", s * (half - .1f), -s * H, mid, h, aft, cross - Gap); Pass(upper, med, -s * (H / 4), cross - Gap / 2, -Z); Pass(upper, wash, -s * (H * .75f), cross - Gap / 2, -Z);

        // Tower: bridge over the hangar, straight off the shaft
        var lobby = Named("bridge_lobby", "lobby", s * inX, s * T, top, h, row, -Gap / 2); var cabin = Named("captain_cabin", "captain", -s * inX, -s * T, top, h, row, -Gap / 2); Landing(lobby, top);
        var bridge = Named("bridge", "bridge", -T, T, top, h, Gap / 2, Gap / 2 + p.Bridge); Pass(lobby, bridge, s * (inX + T) / 2, 0, Z, 1.8f); Pass(cabin, bridge, -s * (inX + T) / 2, 0, Z);
        Viewport(bridge, tower.Z1 + .35f, T - .9f);

        // Windows are planned rather than found, so every level of detail has the same ones
        foreach (var (r, zs) in new[] { (mess, new[] { -5.9f, -3.2f }), (lounge, [-5.9f, -3.2f]), (bunks, [-18.2f, -14.4f]), (shop, [-4.4f]), (wash, [-13]) }) foreach (float z in zs) Port(r, house, z, 1.7f);
        foreach (var r in new[] { lobby, cabin }) Port(r, tower, -4.4f, 1.8f); foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { .3f, .62f }) Port(bridge, tower, p.Bridge * z, 1.9f, x);

        if (pods != null) Pods(pods, house, lower, upper);

        // The dock
        var n = p.Gate; var floor = hangar.Box.Centre with { Y = low }; var g = floor + n * ((MothershipPlan.RampRoom - MothershipPlan.Nose) / 2); var side = Vector3.Cross(Vector3.UnitY, n); var tail = g - n * p.Craft.Z / 2;
        m.Dock = new(hangar.Id, g, n, p.Craft, Box.Of(tail - side * 1.8f - n * .1f, tail + side * 1.8f - n * (MothershipPlan.RampRoom - 1.4f) + Vector3.UnitY * 2.4f)); Gate(hangar, n, g, p.GateWide, p.GateTall, gate);
        m.LampColor = new(1, .8f, .55f); m.Start = new(bridge.Box.Centre.X, bridge.Floor, .1f + .9f); return m;
    }

    private void Port(Room r, Hull hull, float z, float w, float side = 0)
    {
        if (side == 0) side = r.Box.Centre.X > 0 ? 1 : -1; const float v0 = 1.15f, v1 = 2.05f; var wall = r.Walls[side > 0 ? 1 : 0]; float y = r.Floor + (v0 + v1) / 2, wx = wall.Origin.X, u = wall.UOf(new(wx, y, z)), a = r.Floor + v0, e = r.Floor + v1, x = 0;
        for (int i = 0; i <= 4; i++) x = MathF.Max(x, hull.HalfWidthAt(z, float.Lerp(a, e, i / 4f)));
        wall.Holes.Add(new(u - w / 2, u + w / 2, v0, v1, true)); ship.Openings.Add(new(-1, new(side * x, y, z), X * side, w, v1 - v0)); m.Windows.Add(new(ship.Openings.Count - 1, r.Id, Box.Of(new(wx, a, z - w / 2), new(side * x, e, z + w / 2)), .35f));
    }

    /// <summary>Opening from floor level through the skin, to be closed by doors.</summary>
    private void Gate(Room hall, Vector3 n, Vector3 at, float w, float h, float outside)
    {
        var wall = hall.Walls.First(q => Vector3.Dot(q.Normal, n) < -.9f); float u = wall.UOf(at); var side = MathF.Abs(n.X) > .5f ? Z : X; wall.Holes.Add(new(u - w / 2, u + w / 2, 0, h, true));
        var o = wall.Origin * Vector3.Abs(n) + at * Vector3.Abs(side) + new Vector3(0, hall.Floor, 0); var end = at * Vector3.Abs(side) + new Vector3(0, hall.Floor, 0) + n * outside;
        ship.Openings.Add(new(-1, end + new Vector3(0, h / 2, 0), n, w, h)); m.Windows.Add(new(ship.Openings.Count - 1, hall.Id, Box.Of(o - side * w / 2, end + side * w / 2 + new Vector3(0, h, 0)), .3f, true, true));
    }
}
