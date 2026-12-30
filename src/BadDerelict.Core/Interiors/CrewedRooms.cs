using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Interiors;

/// <summary>
/// Rooms a crew works in, rather than walks past: a station for everybody, on every seed. Required things come first and must fit;
/// decoration follows and gives way.
/// </summary>
public sealed partial class Furnisher
{
    private bool CrewedRoom()
    {
        switch (room.Kind)
        {
            case "bridge": StarMapBridge(); break;
            case "armoury": Row(m.Crew, room.Walls[room.Box.Centre.X > 0 ? 1 : 0], 1.02f, .8f, KitBay); Must(2, GunRackFits); Table(2, .9f, 0, .95f); BenchSeat(); BenchSeat(); Crates(); break;
            case "workshop": Must(3, () => Placed(Workbench)); Must(1, () => Placed(Machine)); Workbench(); Machine(); MachineIsland(1.4f, 1.3f, 2.2f); Shelf(); Cabinet(); Crates(); Drums(); break;
            case "clone bay": Row(m.Crew / 2, room.Walls[room.Box.Centre.X > 0 ? 1 : 0], 1.6f, 1.5f, CloneTank); Row(m.Crew - m.Crew / 2, room.Walls[2], 1.6f, 1.5f, CloneTank); Must(1, () => Placed(() => Console(1.6f))); MedBed(); MedBed(); Cabinet(); Lockers(2); Tank(); break;
            case "mess hall": Must(1, () => Placed(Counter)); Must((m.Crew + 7) / 8, () => Table(2.4f, .85f, 4)); Table(1.6f, .8f, 2); Counter(); Vending(); Fridge(); Sofa(); Pot(); break;
            case "crew quarters": Muster("spawn", 1.25f); Must((m.Crew + 1) / 2, () => Placed(Bunk)); Must((m.Crew + 3) / 4, () => Placed(() => Lockers(4))); Desk(); Shelf(); Pot(); break;
            case "engine room": Must(1, () => Placed(() => Console(2.2f))); EngineRoom(); break;
            case "hangar": ParkingBay(); break;
            case "cockpit": Cockpit(); break;
            case "troop bay": TroopBay(); break;
            case "escape pod": EscapePodCabin(); break;
            default: return false;
        }
        return true;
    }

    private void Must(int n, Func<bool> place) { for (int i = 0; i < n; i++) if (!place()) throw new InvalidOperationException($"The {room.Kind} has no room for everything it must have."); }
    /// <summary>Runs a placement that does not say whether it worked, and finds out.</summary>
    private bool Placed(Action place) { int n = room.Furniture.Count; place(); return room.Furniture.Count > n; }
    private bool GunRackFits() => Placed(GunRack);

    /// <summary>Evenly spaced along one wall, as close to its middle as the doors allow.</summary>
    private void Row(int n, Wall w, float pitch, float depth, Func<Wall, float, int, bool> place)
    {
        var shifts = new List<float> { 0 }; for (float d = .2f; d < w.Length; d += .2f) { shifts.Add(d); shifts.Add(-d); }
        foreach (float d in shifts) { float a = w.Length / 2 + d - pitch * n / 2, e = a + pitch * n; var all = Box.Of(w.Point(a, .01f), w.Point(e, 2, depth)); var front = Box.Of(w.Point(a, .01f), w.Point(e, 2, depth + m.Body.Stand + m.Body.Clear + .2f)); if (!w.Free(a, e, .06f, 0, 2.2f) || room.KeepClear.Any(q => q.Overlaps(all, .01f)) || room.Furniture.Any(q => q.Overlaps(front, .01f)) || stands.Any(q => all.Grow(m.Body.Clear + .2f).Contains(q))) continue; for (int i = 0; i < n; i++) if (!place(w, a + pitch * (i + .5f), i)) throw new InvalidOperationException($"Station {i + 1} in the {room.Kind} at {a:0.0} of {w.Length:0.0} in {room.Box} is blocked: {string.Join(" / ", stands)}"); return; }
        throw new InvalidOperationException($"No wall in the {room.Kind} is long enough for {n} stations.");
    }
    private Matrix4x4 At(Wall w, float u) => Shapes.Frame(w.Point(u, 0, .08f), w.U, Vector3.UnitY, w.Normal);

    /// <summary>Open locker with a suit, a helmet shelf and the owner's number.</summary>
    private bool KitBay(Wall w, float u, int i) => Try(At(w, u), V(1, 2.4f, .7f), false, true, () =>
    {
        foreach (float x in new[] { -.47f, .47f }) b.Block(Surf.Trim, V(x, 0, .35f), .06f, 2.4f, .68f, .02f); b.Block(Surf.Hull, V(0, 2.16f, .33f), .88f, .24f, .62f, .02f);
        b.With(Matrix4x4.CreateTranslation(0, 0, .04f), SuitStand);
        b.With(Shapes.Frame(V(0, 2.28f, .65f), -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitX), () => { b.Block(Surf.Accent, V(0, 0, 0), .2f, .01f, .3f); b.At(V(0, .014f, 0), () => ShipParts.Marking(b, $"{i + 1}", .16f, Surf.Dark)); });
    }, [new("locker", V(0, 0, .7f + m.Body.Stand), In)]);

    /// <summary>Glass cylinder with somebody nearly finished in it, or not yet started.</summary>
    private bool CloneTank(Wall w, float u, int i) => Try(At(w, u), V(1.5f, 2.5f, 1.4f), false, true, () =>
    {
        void Tall(Surf s, float y0, float y1, float rad, int segs = 20) => b.Cylinder(s, V(0, y0, .7f), V(0, y1, .7f), rad, segs, .05f);
        b.Block(Surf.Trim, V(0, 0, .68f), 1.46f, .16f, 1.36f, .05f); Tall(Surf.Hull, .16f, .5f, .62f); Tall(Surf.Accent, .5f, .56f, .6f); Tall(Surf.GlowSoft, .56f, .6f, .5f); Tall(Surf.Hull, 2.1f, 2.44f, .62f); Tall(Surf.GlowSoft, 2.06f, 2.1f, .5f);
        foreach (float a in new[] { 45f, 135, 225, 315 }) { float q = a * MathF.PI / 180; b.Beam(Surf.Trim, V(MathF.Sin(q) * .56f, .5f, .7f + MathF.Cos(q) * .56f), V(MathF.Sin(q) * .56f, 2.12f, .7f + MathF.Cos(q) * .56f), .07f, .07f, 0); }
        b.With(Shapes.Frame(V(0, .6f, .7f), Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY), () => b.Lathe(Surf.Clear, [new(.54f, 0), new(.54f, 1.46f)], 20));
        float grown = r.Range(.55f, 1); if (r.Chance(.7f)) { float y = .72f; b.Tank(Surf.Decal, V(0, y + .75f * grown, .7f), V(0, y + 1.28f * grown, .7f), .15f, 12); b.Tank(Surf.Decal, V(0, y + 1.08f * grown, .72f), V(0, y + 1.34f * grown, .72f), .11f, 12); foreach (float x in new[] { -.075f, .075f }) b.Tank(Surf.Decal, V(x, y, .7f), V(x, y + .82f * grown, .7f), .065f, 8); foreach (float x in new[] { -.19f, .19f }) b.Tank(Surf.Decal, V(x, y + .6f * grown, .72f), V(x * .9f, y + 1.18f * grown, .7f), .045f, 8); }
        b.Beam(Surf.Dark, V(.45f, 1.2f, 1.3f), V(.45f, 1.2f, 1.36f), .3f, .36f, .05f); b.Beam(Surf.Screen, V(.45f, 1.2f, 1.36f), V(.45f, 1.2f, 1.365f), .24f, .28f, 0);
        Tube(Surf.Metal, [V(-.45f, 2.3f, .5f), V(-.45f, 2.3f, .05f)], .06f);
    }, [new("clone_tank", V(0, 0, 1.4f + m.Body.Stand), In)]);

    /// <summary>One clear standing place per crew member in the middle of the room, in two ranks.</summary>
    private void Muster(string kind, float pitch)
    {
        int cols = (m.Crew + 1) / 2; var c = room.Box.Centre with { Y = room.Floor };
        for (int i = 0; i < m.Crew; i++)
        {
            float s = i % 2 == 0 ? -1 : 1; var p = c + V((i / 2 - (cols - 1) / 2f) * pitch, 0, s * pitch / 2);
            m.Slots.Add(new(room.Id, kind, p, V(0, 0, 1))); stands.Add(p); room.KeepClear.Add(Box.Of(p - V(pitch / 2, 0, pitch / 2), p + V(pitch / 2, 2.4f, pitch / 2)));
        }
    }

    /// <summary>A round star map with space for the whole crew around it, helm under the viewport, duty consoles along the sides.</summary>
    private void StarMapBridge()
    {
        const float rad = 1.35f; float ring = MathF.Max(rad + .45f + m.Body.Radius, m.Crew * 1.15f / MathF.Tau), keep = ring + m.Body.Radius + .1f; var c = V(room.Box.Centre.X, room.Floor, room.Box.Min.Z + keep + .9f);
        Must(1, () => Try(Matrix4x4.CreateTranslation(c), V(rad * 2, 1, rad * 2), true, false, () =>
        {
            void Disc(Surf s, float y0, float y1, float q, int segs = 28) => b.Cylinder(s, V(0, y0, 0), V(0, y1, 0), q, segs, .04f);
            Disc(Surf.Dark, 0, .1f, .95f); Disc(Surf.Trim, .1f, .72f, .7f); Disc(Surf.Hull, .72f, .92f, rad); Disc(Surf.Accent, .92f, .95f, rad - .06f); Disc(Surf.Dark, .95f, .965f, rad - .14f);
            foreach (float q in new[] { .45f, .8f, 1.1f }) b.With(Shapes.Frame(V(0, .967f, 0), Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY), () => b.ArcBand(Surf.Screen, q, .015f, .008f, 0, 360, 32));
            for (int i = 0; i < 6; i++) b.With(Matrix4x4.CreateRotationY(i * MathF.PI / 6), () => b.Beam(Surf.Screen, V(0, .97f, -1.15f), V(0, .97f, 1.15f), .01f, .004f, 0));
            // The map itself: a handful of stars held up over the table on their survey lines
            for (int i = 0; i < 22; i++) { float a = r.Range(0, MathF.Tau), q = 1.05f * MathF.Sqrt(r.Next()), h = r.Range(1.15f, 1.75f), s = r.Range(.012f, .035f); var p = V(MathF.Sin(a) * q, h, MathF.Cos(a) * q); b.Beam(Surf.Screen, p with { Y = .97f }, p, .005f, .005f, 0); b.Block(i % 7 == 3 ? Surf.LightRed : i % 5 == 1 ? Surf.LightGreen : Surf.LightWhite, p, s * 2, s * 2, s * 2); }
        }, [new("star_map", V(0, .95f, 0), Out)], [new(V(-rad, 0, -rad * .5f), V(rad, 1, rad * .5f)), new(V(-rad * .5f, 0, -rad), V(rad * .5f, 1, rad))]));
        for (int i = 0; i < m.Crew; i++) { float a = MathF.Tau * (i + .5f) / m.Crew; var d = V(MathF.Sin(a), 0, MathF.Cos(a)); m.Slots.Add(new(room.Id, "star_map_place", c + d * ring, -d)); stands.Add(c + d * ring); }
        room.KeepClear.Add(Box.Of(c - V(keep, 0, keep), c + V(keep, 2.4f, keep)));
        var f = room.Walls[3]; Must(1, () => Helm(f, f.Length / 2 - 1.5f)); Must(1, () => Helm(f, f.Length / 2 + 1.5f));
        Console(2.2f); Console(2.2f); Console(1.6f); Rack(); Rack(); Lockers(2);
    }

    /// <summary>Marked spot for one visiting craft, with everything else pushed against the walls.</summary>
    private void ParkingBay()
    {
        var dock = m.Dock ?? throw new InvalidOperationException("A crewed hangar needs a dock."); var n = dock.Forward; var side = Vector3.Cross(Vector3.UnitY, n); var g = dock.Ground; float w = dock.Size.X, l = dock.Size.Z, y = room.Floor;
        var box = dock.Craft(); var lane = Box.Of(g - side * (w / 2 + .2f), g + side * (w / 2 + .2f) + n * 40 + V(0, dock.Size.Y, 0)); // nothing may stand between the craft and the gate
        room.KeepClear.Add(box.Grow(.2f)); room.KeepClear.Add(lane); room.KeepClear.Add(dock.Ramp); room.Furniture.Add(box); // so that people are routed around it
        foreach (float s in new[] { -1f, 1f }) stands.Add(g + side * s * (w / 2 + .2f + m.Body.Clear)); stands.Add(g + n * (l / 2 + .2f + m.Body.Clear)); stands.Add(dock.Ramp.Centre with { Y = y });
        m.Slots.Add(new(room.Id, "dock", g, n)); m.Slots.Add(new(room.Id, "ramp", g - n * (l / 2 + m.Body.Stand), n));
        // Paint: corner brackets, centre line, hatched ramp zone, a number
        void Line(Surf s, Vector3 p, Vector3 q, float t) { var d = q - p; bool alongX = MathF.Abs(d.X) > MathF.Abs(d.Z); var c = (p + q) / 2; b.Block(s, c with { Y = y }, alongX ? MathF.Abs(d.X) : t, .006f, alongX ? t : MathF.Abs(d.Z)); }
        Vector3 P(float a, float e) => g + side * a + n * e; float hw = w / 2, hl = l / 2;
        foreach (float a in new[] { -1f, 1f }) foreach (float e in new[] { -1f, 1f }) { Line(Surf.Accent, P(a * hw, e * hl), P(a * (hw - 1.8f), e * hl), .2f); Line(Surf.Accent, P(a * hw, e * hl), P(a * hw, e * (hl - 2.6f)), .2f); }
        for (float e = -hl + .6f; e < hl - .8f; e += 1.6f) Line(Surf.Decal, P(0, e), P(0, e + .9f), .14f);
        for (int i = 0; i < 7; i++) Line(i % 2 == 0 ? Surf.Accent : Surf.Dark, P(-1.6f, -hl - .35f - i * .35f), P(1.6f, -hl - .35f - i * .35f), .35f);
        b.With(Shapes.Frame(P(0, hl - 2.4f) + V(0, .008f, 0), side, Vector3.UnitY, n), () => b.With(Matrix4x4.CreateRotationY(-MathF.PI / 2), () => ShipParts.Marking(b, "01", 1.6f, Surf.Accent)));
        Must(1, () => Placed(() => Console(1.6f))); Workbench(); Many(2, Crates); Many(2, Drums); Lockers(4); Shelf(); Machine(); Crates(); Suit(); Suit();
    }

    /// <summary>The car is a mover standing at the lowest landing; its shaft stays empty.</summary>
    private void MovingLift(List<Door> doors)
    {
        var (lo, hi) = (room.Box.Min, room.Box.Max); var c = room.Box.Centre with { Y = lo.Y }; var stops = doors.Select(d => d.Position.Y).Distinct().Order().ToArray(); m.Lifts.Add(new(room.Id, room.Box, stops));
        foreach (float z in new[] { lo.Z + .1f, hi.Z - .1f }) b.Beam(Surf.Metal, V(c.X, lo.Y, z), V(c.X, hi.Y, z), .14f, .1f); foreach (float s in stops) m.Lights.Add(new(room.Id, V(c.X, s + 2.1f, c.Z), V(1, .92f, .8f), 4, 4, false));
        float w = room.Box.Size.X - .06f, l = room.Box.Size.Z - .4f; const float h = 2.55f;
        var car = new Mover("lift_car", "lift_car", "lift", c) { Rooms = [room.Id], Stops = [.. stops.Select(s => s - lo.Y)] }; var q = car.Mesh; q.MinSize = b.MinSize;
        q.Beam(Surf.Floor, V(-w / 2, .02f, 0), V(w / 2, .02f, 0), l, .04f, 0); q.Beam(Surf.Trim, V(-w / 2, h, 0), V(w / 2, h, 0), l, .12f, 0); q.Beam(Surf.Lamp, V(-.5f, h - .07f, 0), V(.5f, h - .07f, 0), .4f, .02f, 0);
        foreach (float s in new[] { -1f, 1f }) { q.Beam(Surf.Wall, V(-w / 2, h / 2, s * l / 2), V(w / 2, h / 2, s * l / 2), .06f, h, 0); q.Beam(Surf.Accent, V(-w / 2 + .1f, 1, s * (l / 2 - .06f)), V(w / 2 - .1f, 1, s * (l / 2 - .06f)), .05f, .06f); car.Solids.Add(Box.Of(V(-w / 2, 0, s * l / 2 - .04f), V(w / 2, h, s * l / 2 + .04f))); }
        car.Solids.Add(new(V(-w / 2, -.1f, -l / 2), V(w / 2, .04f, l / 2))); car.Solids.Add(new(V(-w / 2, h - .06f, -l / 2), V(w / 2, h + .06f, l / 2))); m.Movers.Add(car);
    }
}
