using System.Numerics;

namespace BadDerelict.Core.Interiors;

public sealed record WalkReport(bool Ok, int Rooms, float WalkableArea, List<string> Unreachable, List<string> StairsOnlyUnreachable, List<string> UnreachableSlots, int Leaks, Vector3? FirstLeak);

/// <summary>
/// Walks the ship the way a player would: a 1.8 m body on a grid, using only the collision boxes.
/// It knows nothing about the plan, so it catches planning, building and furnishing mistakes alike.
/// </summary>
public sealed class Walker
{
    public const float Step = .32f, Cell = .2f;
    /// <summary>Broad characters have broad shoulders, not broad feet: obstacles up to knee height, such as the next stairs, are tested with ordinary feet.</summary>
    private const float Knee = .62f, Feet = .24f;
    private readonly float Radius, Height; private readonly Body body;
    private readonly InteriorModel m; private readonly Dictionary<(int, int), List<Box>> _grid = [];

    /// <param name="who">Body to walk with; an ordinary person if left out.</param>
    /// <param name="extra">Obstacles that are not part of the ship, such as a parked craft.</param>
    public Walker(InteriorModel model, Body? who = null, IEnumerable<Box>? extra = null)
    {
        m = model; body = who ?? Body.Person; Radius = body.Radius; Height = body.Height;
        // Doors open for people. Hangar doors do not: outside is a long way down.
        var gates = m.Movers.Where(v => v.Kind is "hangar_door" or "craft" or "escape_pod").SelectMany(v => v.Solids.Select(q => new Box(q.Min + v.Pivot, q.Max + v.Pivot)));
        foreach (var s in m.Solids.Concat(gates).Concat(m.Ramps.SelectMany(r => r.Steps())).Concat(extra ?? []))
            for (int x = F(s.Min.X - Radius); x <= F(s.Max.X + Radius); x++) for (int z = F(s.Min.Z - Radius); z <= F(s.Max.Z + Radius); z++)
                { if (!_grid.TryGetValue((x, z), out var l)) _grid[(x, z)] = l = []; l.Add(s); }
    }
    private static int F(float v) => (int)MathF.Floor(v);

    /// <summary>Floor height when stepping to (x, z) from height y, or null if blocked or a drop.</summary>
    public float? StepTo(float x, float z, float y)
    {
        if (!_grid.TryGetValue((F(x), F(z)), out var l)) return null;
        float g = float.MinValue;
        foreach (var s in l) if (x >= s.Min.X && x <= s.Max.X && z >= s.Min.Z && z <= s.Max.Z && s.Max.Y <= y + Step && s.Max.Y > g) g = s.Max.Y;
        if (g < y - Step) return null;
        foreach (var s in l) { float r = s.Max.Y < g + Knee ? Feet : Radius; if (x + r > s.Min.X && x - r < s.Max.X && z + r > s.Min.Z && z - r < s.Max.Z && s.Max.Y > g + Step + .02f && s.Min.Y < g + Height) return null; }
        return g;
    }

    /// <summary>Every place reachable from the start.</summary>
    public HashSet<(int x, int z, int y)> Explore(bool lifts = true, bool ladders = true)
    {
        static (int, int, int) K(int x, int z, float y) => (x, z, (int)MathF.Round(y * 4));
        var seen = new HashSet<(int, int, int)>(); var q = new Queue<(int x, int z, float y)>();
        void Add(Vector3 p) { int x = (int)MathF.Round(p.X / Cell), z = (int)MathF.Round(p.Z / Cell); for (int dx = -2; dx <= 2; dx++) for (int dz = -2; dz <= 2; dz++) if (StepTo((x + dx) * Cell, (z + dz) * Cell, p.Y) is { } g && seen.Add(K(x + dx, z + dz, g))) { q.Enqueue((x + dx, z + dz, g)); return; } }
        Add(m.Start);
        while (q.Count > 0)
        {
            while (q.Count > 0)
            {
                var (x, z, y) = q.Dequeue();
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) if (StepTo((x + dx) * Cell, (z + dz) * Cell, y) is { } g && seen.Add(K(x + dx, z + dz, g))) q.Enqueue((x + dx, z + dz, g));
            }
            bool At(Vector3 p) { int x = (int)MathF.Round(p.X / Cell), z = (int)MathF.Round(p.Z / Cell), y = (int)MathF.Round(p.Y * 4); for (int a = -2; a <= 2; a++) for (int c = -2; c <= 2; c++) for (int e = -1; e <= 1; e++) if (seen.Contains((x + a, z + c, y + e))) return true; return false; }
            if (ladders) foreach (var l in m.Ladders) { var top = l.Foot + l.Facing * 1.3f; top.Y = l.TopY; if (At(l.Foot) && !At(top)) Add(top); else if (At(top) && !At(l.Foot)) Add(l.Foot); }
            if (lifts) foreach (var l in m.Lifts)
            {
                // Reaching any landing means you can call the car and get out at every other one.
                var outs = m.Doors.Where(d => d.A == l.Room || d.B == l.Room).Select(d => d.Position + (d.A == l.Room ? d.Normal : -d.Normal) * (body.Threshold + .05f)).ToList();
                if (outs.Any(At)) foreach (var o in outs) if (!At(o)) Add(o);
            }
        }
        return seen;
    }

    /// <summary>Metres on foot between two places, by the stairs only. Null if there is no way.</summary>
    public float? Distance(Vector3 from, Vector3 to)
    {
        static (int, int, int) K(int x, int z, float y) => (x, z, (int)MathF.Round(y * 4));
        int x0 = (int)MathF.Round(from.X / Cell), z0 = (int)MathF.Round(from.Z / Cell); if (StepTo(x0 * Cell, z0 * Cell, from.Y) is not { } y0) return null;
        var q = new PriorityQueue<(int x, int z, float y, float d), float>(); q.Enqueue((x0, z0, y0, 0), 0); var done = new HashSet<(int, int, int)>();
        while (q.TryDequeue(out var p, out _))
        {
            if (!done.Add(K(p.x, p.z, p.y))) continue; if (Vector2.Distance(new(p.x * Cell, p.z * Cell), new(to.X, to.Z)) < .4f && MathF.Abs(p.y - to.Y) < .4f) return p.d;
            for (int a = -1; a <= 1; a++) for (int c = -1; c <= 1; c++)
                if ((a, c) != (0, 0) && StepTo((p.x + a) * Cell, (p.z + c) * Cell, p.y) is { } g && !done.Contains(K(p.x + a, p.z + c, g))) { float d = p.d + new Vector3(a * Cell, g - p.y, c * Cell).Length(); q.Enqueue((p.x + a, p.z + c, g, d), d); }
        }
        return null;
    }

    public WalkReport Report()
    {
        var full = Explore(); var stairs = Explore(false, false);
        var inside = m.Rooms.Select(r => r.Box.Grow(.12f)).Concat(m.Doors.Select(d => new Box(d.Position - new Vector3(.2f), d.Position + new Vector3(.2f)).Grow(d.Width / 2))).Concat(m.Windows.Where(w => w.IsGate).Select(w => w.Tunnel.Grow(.5f))).Concat(m.Ramps.Select(r => r.Area.Grow(.12f))).ToList();
        int leaks = 0; Vector3? first = null; var hit = new HashSet<int>();
        var onFoot = new HashSet<int>();
        foreach (var (x, z, y) in full) { var p = new Vector3(x * Cell, y / 4f + .3f, z * Cell); if (In(p) is { } r) hit.Add(r.Id); else if (!inside.Any(b => b.Contains(p))) { leaks++; first ??= p; } }
        foreach (var (x, z, y) in stairs) { var p = new Vector3(x * Cell, y / 4f + .3f, z * Cell); if (In(p) is { } r) onFoot.Add(r.Id); }
        Room? In(Vector3 p) => m.Rooms.Where(r => r.Box.Contains(p)).OrderByDescending(r => r.Visiting).FirstOrDefault();
        bool Near(Slot s) { int x = (int)MathF.Round(s.Position.X / Cell), z = (int)MathF.Round(s.Position.Z / Cell), y = (int)MathF.Round(m.Rooms[s.Room].Floor * 4); for (int a = -9; a <= 9; a++) for (int c = -9; c <= 9; c++) for (int e = -1; e <= 1; e++) if (full.Contains((x + a, z + c, y + e))) return true; return false; }
        List<string> Names(HashSet<int> h) => m.Rooms.Where(r => !h.Contains(r.Id) && r.Kind != "lift").Select(r => $"{r.Kind} {r.Id}").ToList();
        // A cargo slot sits on top of its stack and a lift car may be parked between floors: neither needs standing room. A dock in use has a craft on it.
        var lost = m.Slots.Where(s => s.Kind is not ("cargo" or "wall_panel" or "lift_car" or "cargo_door") && !(m.DockTaken && s.Kind == "dock") && !Near(s)).Select(s => $"{s.Kind} in {m.Rooms[s.Room].Kind} {s.Room}").ToList();
        var un = Names(hit); var st = Names(onFoot);
        return new(un.Count == 0 && st.Count == 0 && lost.Count == 0 && leaks == 0, m.Rooms.Count, MathF.Round(full.Count * Cell * Cell), un, st, lost, leaks, first);
    }
}
