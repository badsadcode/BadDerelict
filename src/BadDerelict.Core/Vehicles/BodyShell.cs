using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Interiors;

namespace BadDerelict.Core.Vehicles;

/// <summary>Where a door is hung.</summary>
public enum Hinge { Front, Rear, Gull, Scissor, Canopy }

/// <summary>
/// Sheet metal with an inside. The skin of a hull is covered cell by cell: plates on the outside, trim on the inside, windows with a real
/// pane, and doors that are cut out of both and handed over as moving parts. Nothing is subtracted afterwards, so every edge fits.
/// Order: Window and Door, then Build.
/// </summary>
internal sealed class BodyShell
{
    private sealed record Pane(int Band, float Z0, float Z1, float S0, float S1);
    /// <param name="Whole">Takes the roof and both sides along: a canopy.</param>
    private sealed record Leaf(Mover Mover, int From, int To, float Z0, float Z1, float Side, bool Whole);
    private readonly record struct Rect(int Band, float S0, float S1, float Z0, float Z1);
    private const float Gap = .009f, Lean = .36f;

    private readonly MeshBuilder b; private readonly InteriorModel m; private readonly Rng rng; private readonly Style style; private readonly float thick;
    private readonly List<Pane> panes = []; private readonly List<Leaf> leaves = [];
    public Hull Outer { get; }
    /// <summary>The same shape, thinner by the wall. Only between <see cref="Z0"/> and <see cref="Z1"/>.</summary>
    public Hull Inner { get; }
    /// <summary>Ends of the cabin.</summary>
    public float Z0 { get; }
    public float Z1 { get; }
    /// <summary>Overrides the style of single bands on the outside.</summary>
    public Dictionary<int, Style> Bands { get; } = [];
    public Style? Doors { get; set; }
    public Surf Lining { get; set; } = Surf.WallDark;

    public BodyShell(MeshBuilder outside, InteriorModel model, Rng random, Hull outer, Style plates, float z0, float z1, float wall = .05f)
    {
        (b, m, rng, Outer, style, Z0, Z1, thick) = (outside, model, random, outer, plates, z0, z1, wall);
        float[] Station(float z) => [z, .. Thinner(outer.Section(z), wall).SelectMany(p => new[] { p.X, p.Y })];
        Inner = Hull.FromStations([.. outer.Breaks.Where(z => z > z0 + .001f && z < z1 - .001f).Prepend(z0).Append(z1).Select(Station)]);
    }

    /// <summary>Moves a half section inward by a wall, with mitred corners.</summary>
    private static Vector2[] Thinner(Vector2[] p, float t)
    {
        Vector2 Out(int i)
        {
            // Edge i runs from point i to the next one; the first and last edges cross the centreline
            Vector2 a = i < 0 ? p[0] * new Vector2(-1, 1) : p[i], c = i < 0 ? p[0] : i + 1 < p.Length ? p[i + 1] : p[^1] * new Vector2(-1, 1); var d = c - a;
            return d.Length() < .004f ? default : Vector2.Normalize(new(-d.Y, d.X));
        }
        return p.Select((q, i) =>
        {
            Vector2 u = Out(i - 1), v = Out(i); for (int k = i - 2; u == default && k >= -1; k--) u = Out(k); for (int k = i + 1; v == default && k < p.Length; k++) v = Out(k); if (u == default) u = v; if (v == default) v = u;
            var r = q - (u + v) * (t / MathF.Max(.35f, 1 + Vector2.Dot(u, v))); return r with { X = MathF.Max(.005f, r.X) };
        }).ToArray();
    }

    /// <summary>Glass in a band, on both sides of the vehicle unless it is the roof.</summary>
    public void Window(int band, float z0, float z1, float s0 = .1f, float s1 = .9f) => panes.Add(new(band, z0, z1, s0, s1));

    /// <summary>A door over some bands on one side. Windows inside it come along.</summary>
    /// <param name="side">1 for the left (+X), -1 for the right; ignored for a canopy.</param>
    public Mover Door(string name, int from, int to, float z0, float z1, Hinge hinge, float angle, float side = 1)
    {
        bool whole = hinge == Hinge.Canopy; if (whole) side = 1; float zm = (z0 + z1) / 2; int mid = (from + to) / 2;
        Vector3 P(int band, float s, float z) => Outer.P(band, s, z) * new Vector3(side, 1, 1);
        // Hung on the widest point, so nothing swings into the bodywork beside it
        Vector3 Hung(float z) => P(mid, .5f, z) with { X = side * Enumerable.Range(from, to - from + 1).Max(q => MathF.Max(Outer.P(q, 0, z).X, Outer.P(q, 1, z).X)) };
        var (pivot, axis) = hinge switch
        {
            Hinge.Front => (Hung(z1 - .015f), new Vector3(0, -side, 0)), Hinge.Rear => (Hung(z0 + .015f), new(0, side, 0)), Hinge.Gull => (P(from, 0, zm), new(0, 0, side)),
            // The post leans inwards, so the door rises as it swings out
            Hinge.Scissor => (Enumerable.Range(from, to - from + 1).SelectMany(q => new[] { P(q, 0, z1 - .015f), P(q, 1, z1 - .015f) }).MaxBy(p => p.X * side + p.Y * Lean), Vector3.Normalize(new(Lean, -side, 0))),
            // A lid opens like a clam, hinged ahead of the crew
            _ => (Outer.P(from, 0, z1) with { X = 0 }, Vector3.UnitX),
        };
        var v = new Mover(name, "door", name, pivot) { Rooms = [0], Axis = axis, Angle = angle }; v.Mesh.MinSize = b.MinSize; v.Mesh.SmoothDegrees = b.SmoothDegrees; leaves.Add(new(v, from, to, z0, z1, side, whole)); m.Movers.Add(v); return v;
    }

    public void Build()
    {
        var room = m.Rooms[0].Mesh; room.MinSize = b.MinSize; room.SmoothDegrees = b.SmoothDegrees;
        foreach (float side in new[] { 1f, -1f }) for (int band = 0; band < Outer.Points - 1; band++) Cover(band, side, room);
        Cover(Hull.Top, 0, room); Cover(Hull.Bottom, 0, room);
        foreach (var l in leaves) { Edge(l, b, 0, false); Edge(l, l.Mover.Mesh, Gap, true); Strip(l, room); Furnish(l); }
        foreach (float z in new[] { Z0, Z1 }) Wall(room, z);
    }

    private static Matrix4x4 Flip(float side) => side < 0 ? Matrix4x4.CreateScale(-1, 1, 1) : Matrix4x4.Identity;
    private Leaf? LeafAt(int band, float side, float z) => leaves.FirstOrDefault(l => z > l.Z0 && z < l.Z1 && (l.Whole ? band == Hull.Top || band >= l.From && band <= l.To : side == l.Side && band >= l.From && band <= l.To));

    private void Cover(int band, float side, MeshBuilder room)
    {
        var glass = panes.Where(p => p.Band == band).ToList(); var doors = leaves.Where(l => LeafAt(band, side, (l.Z0 + l.Z1) / 2) == l).ToList();
        float[] Cuts(IEnumerable<float> v) { var o = new List<float>(); foreach (float f in v.Order()) if (o.Count == 0 || f - o[^1] > .0005f) o.Add(f); return [.. o]; }
        var zs = Cuts(glass.SelectMany(p => new[] { p.Z0, p.Z1 }).Concat(doors.SelectMany(l => new[] { l.Z0, l.Z1 })).Append(Outer.Z0).Append(Outer.Z1).Append(Z0).Append(Z1)); var ss = Cuts(glass.SelectMany(p => new[] { p.S0, p.S1 }).Append(0).Append(1));
        for (int j = 0; j + 1 < ss.Length; j++)
        {
            (float from, Leaf? leaf, bool inside, bool glass)? run = null;
            for (int i = 0; i < zs.Length; i++)
            {
                float zm = i + 1 < zs.Length ? (zs[i] + zs[i + 1]) / 2 : float.NaN, sm = (ss[j] + ss[j + 1]) / 2;
                var now = float.IsNaN(zm) ? default((Leaf?, bool, bool)?) : (LeafAt(band, side, zm), zm > Z0 && zm < Z1, glass.Any(p => zm > p.Z0 && zm < p.Z1 && sm > p.S0 && sm < p.S1));
                if (run is { } r && (r.leaf, r.inside, r.glass) != now) { if (!r.glass) Solid(new(band, ss[j], ss[j + 1], r.from, zs[i]), side, r.leaf, r.inside, room, j); run = null; }
                if (run is null && now is var (l, q, g)) run = (zs[i], l, q, g);
            }
        }
        foreach (var p in glass) Glaze(p, side, LeafAt(band, side, (p.Z0 + p.Z1) / 2), room);
    }

    private void Solid(Rect c, float side, Leaf? leaf, bool inside, MeshBuilder room, int row)
    {
        if (leaf != null) c = Trim(leaf, c); var outside = leaf?.Mover.Mesh ?? b; var at = Flip(side) * (leaf is null ? Matrix4x4.Identity : Matrix4x4.CreateTranslation(-leaf.Mover.Pivot));
        // Both sides draw the same numbers, so the vehicle stays symmetrical
        var plates = leaf != null && Doors != null && c.Band >= 0 ? Doors : Bands.GetValueOrDefault(c.Band) ?? style;
        outside.With(at, () => Outer.Dress(outside, rng.Fork($"{c.Band} {row} {c.Z0:0.000}"), plates, c.Band, c.Z0, c.Z1, c.S0, c.S1)); if (!inside) return;
        var lining = leaf?.Mover.Mesh ?? room; var s = c.Band == Hull.Bottom ? Surf.Floor : c.Band == Hull.Top ? Surf.Wall : c.Band == 0 && leaf is null ? Surf.Trim : Lining;
        lining.With(at, () => { var z = Along(c); for (int i = 0; i + 1 < z.Length; i++) lining.Quad(s, Inner.P(c.Band, c.S1, z[i]), Inner.P(c.Band, c.S1, z[i + 1]), Inner.P(c.Band, c.S0, z[i + 1]), Inner.P(c.Band, c.S0, z[i])); });
    }

    private float[] Along(Rect c) => Outer.BreaksIn(c.Z0, c.Z1).Prepend(c.Z0).Append(c.Z1).ToArray();

    /// <summary>Leaves a hair of air around a door.</summary>
    private Rect Trim(Leaf l, Rect c)
    {
        float zm = (c.Z0 + c.Z1) / 2, ds = Gap / MathF.Max(.05f, Outer.Girth(c.Band, zm)); if (c.Z0 <= l.Z0 + .001f) c = c with { Z0 = c.Z0 + Gap }; if (c.Z1 >= l.Z1 - .001f) c = c with { Z1 = c.Z1 - Gap };
        if (!l.Whole && c.Band == l.From && c.S0 == 0) c = c with { S0 = ds }; if (c.Band == l.To && c.S1 == 1) c = c with { S1 = 1 - ds }; return c;
    }

    private void Glaze(Pane p, float side, Leaf? leaf, MeshBuilder room)
    {
        var outside = leaf?.Mover.Mesh ?? b; var lining = leaf?.Mover.Mesh ?? room; var at = Flip(side) * (leaf is null ? Matrix4x4.Identity : Matrix4x4.CreateTranslation(-leaf.Mover.Pivot)); Cell pane = default;
        outside.With(at, () =>
        {
            pane = Outer.Area(p.Band, p.Z0, p.Z1, p.S0, p.S1).Step(outside, Surf.Dark, .02f, .008f).Step(outside, Surf.Dark, .008f, -.016f);
        });
        // Panes belong to the cabin or the door: only those are drawn see-through
        lining.With(at, () =>
        {
            pane.Fill(lining, Surf.Clear); var z = Along(new(p.Band, 0, 1, pane.Z0, pane.Z1)); for (int i = 0; i + 1 < z.Length; i++) lining.Quad(Surf.Clear, pane.Point(pane.S1, z[i], pane.H), pane.Point(pane.S1, z[i + 1], pane.H), pane.Point(pane.S0, z[i + 1], pane.H), pane.Point(pane.S0, z[i], pane.H));
        });
        // Reveal from the lining to the pane
        lining.With(at, () =>
        {
            var z = Along(new(p.Band, 0, 1, p.Z0, p.Z1)); var loop = new List<(Vector3, Vector3)>(); float In(float q) => Math.Clamp(q, pane.Z0, pane.Z1);
            void Add(float s, float q, float ps) => loop.Add((Inner.P(p.Band, s, q), pane.Point(ps, q == p.Z0 ? pane.Z0 : q == p.Z1 ? pane.Z1 : In(q), pane.H)));
            foreach (float q in z) Add(p.S0, q, pane.S0); foreach (float q in z.Reverse()) Add(p.S1, q, pane.S1); Ribbon(lining, Surf.Trim, loop, true);
        });
    }

    /// <summary>The thickness of the wall around a door: on the body, or on the door itself.</summary>
    private void Edge(Leaf l, MeshBuilder q, float gap, bool own)
    {
        var loop = new List<(Vector3, Vector3)>(); float z0 = l.Z0 + gap, z1 = l.Z1 - gap; var z = Outer.BreaksIn(z0, z1).Prepend(z0).Append(z1).ToArray();
        void Add(int band, float s, float at, float side) { if (gap > 0) { float ds = gap / MathF.Max(.05f, Outer.Girth(band, at)); if (!l.Whole && band == l.From && s == 0) s = ds; if (band == l.To && s == 1) s = 1 - ds; } var k = new Vector3(side, 1, 1); loop.Add((Outer.P(band, s, at) * k, Inner.P(band, s, at) * k)); }
        if (l.Whole)
        {
            foreach (float at in z) Add(l.To, 1, at, 1); for (int i = l.To; i >= 0; i--) Add(i, 0, z1, 1); for (int i = 0; i <= l.To; i++) Add(i, 0, z1, -1); foreach (float at in z.Reverse()) Add(l.To, 1, at, -1); for (int i = l.To; i >= 0; i--) Add(i, 0, z0, -1); for (int i = 0; i <= l.To; i++) Add(i, 0, z0, 1);
        }
        else { foreach (float at in z) Add(l.From, 0, at, l.Side); for (int i = l.From + 1; i <= l.To; i++) Add(i, 0, z1, l.Side); foreach (float at in z.Reverse()) Add(l.To, 1, at, l.Side); for (int i = l.To; i > l.From; i--) Add(i, 0, z0, l.Side); }
        q.With(own ? Matrix4x4.CreateTranslation(-l.Mover.Pivot) : Matrix4x4.Identity, () => Ribbon(q, Surf.Dark, loop, !own));
        if (own) { var all = loop.SelectMany(p => new[] { p.Item1, p.Item2 }).Select(p => p - l.Mover.Pivot).ToList(); l.Mover.Solids.Add(new(all.Aggregate(Vector3.Min), all.Aggregate(Vector3.Max))); }
    }

    /// <summary>Seal behind the gap of a door, which would let you look straight through otherwise.</summary>
    private void Strip(Leaf l, MeshBuilder room)
    {
        const float Wide = .035f, Behind = .006f; Vector3 P(int band, float s, float z, float side) => (Inner.P(band, s, z) - Outer.Normal(band, Math.Clamp(s, .05f, .95f), z) * Behind) * new Vector3(side, 1, 1);
        void Both(Vector3 a, Vector3 c, Vector3 d, Vector3 e) { room.Quad(Surf.Dark, a, c, d, e); room.Quad(Surf.Dark, e, d, c, a); }
        void Lengthwise(int band, float s, float into, float side) { var z = Along(new(band, 0, 1, l.Z0, l.Z1)); float By(float at) => s + into * Wide / MathF.Max(.05f, Inner.Girth(band, at)); for (int i = 0; i + 1 < z.Length; i++) Both(P(band, s, z[i], side), P(band, s, z[i + 1], side), P(band, By(z[i + 1]), z[i + 1], side), P(band, By(z[i]), z[i], side)); }
        void Across(int band, float s0, float s1, float side) { foreach (var (at, into) in new[] { (l.Z0, Wide), (l.Z1, -Wide) }) Both(P(band, s0, at, side), P(band, s1, at, side), P(band, s1, at + into, side), P(band, s0, at + into, side)); }
        foreach (float side in l.Whole ? new[] { 1f, -1f } : new[] { l.Side }) { for (int i = l.From; i <= l.To; i++) Across(i, 0, 1, side); Lengthwise(l.To, 1, -1, side); if (!l.Whole) Lengthwise(l.From, 0, 1, side); }
        if (l.Whole) Across(Hull.Top, 0, 1, 1);
    }

    /// <summary>Closed strip between two loops, facing the middle or away from it.</summary>
    private static void Ribbon(MeshBuilder q, Surf s, List<(Vector3 A, Vector3 B)> loop, bool inward)
    {
        var c = loop.Aggregate(Vector3.Zero, (sum, p) => sum + p.A + p.B) / (loop.Count * 2);
        for (int i = 0; i < loop.Count; i++)
        {
            var (p, n) = (loop[i], loop[(i + 1) % loop.Count]); if (Vector3.DistanceSquared(p.A, n.A) < 1e-8f && Vector3.DistanceSquared(p.B, n.B) < 1e-8f) continue;
            var normal = Vector3.Cross(n.A - p.A, n.B - p.A) + Vector3.Cross(n.B - p.A, p.B - p.A); bool away = Vector3.Dot(normal, (p.A + n.A + p.B + n.B) / 4 - c) > 0;
            if (away != inward) q.Quad(s, p.A, n.A, n.B, p.B); else q.Quad(s, p.B, n.B, n.A, p.A);
        }
    }

    /// <summary>Grips inside and out.</summary>
    private void Furnish(Leaf l)
    {
        if (l.Whole) return; int band = Math.Max(l.From, l.To - 1); float z = l.Mover.Axis.Y * l.Side > .5f ? l.Z1 - .16f : l.Z0 + .16f; var q = l.Mover.Mesh; var side = new Vector3(l.Side, 1, 1);
        q.With(Flip(l.Side) * Matrix4x4.CreateTranslation(-l.Mover.Pivot), () =>
        {
            q.With(Outer.FrameAt(band, .3f, z), () => { q.Block(Surf.Dark, Vector3.Zero, .07f, .02f, .2f, .006f); q.Beam(Surf.Metal, new(.0f, .035f, -.075f), new(0, .035f, .075f), .022f, .02f); });
            var grip = Inner.P(band, .35f, z); q.Beam(Surf.Accent, grip + new Vector3(-.035f, 0, -.09f), grip + new Vector3(-.035f, 0, .09f), .03f, .03f); foreach (float e in new[] { -.08f, .08f }) q.Beam(Surf.Dark, grip + new Vector3(.01f, 0, e), grip + new Vector3(-.04f, 0, e), .02f, .02f);
        });
    }

    private Vector3[] Ring(Hull h, float z) { var half = h.Section(z); var ring = half.Concat(half.Reverse().Select(p => new Vector2(-p.X, p.Y))).Select(p => new Vector3(p, z)).ToList(); for (int i = ring.Count - 1; i > 0; i--) if (Vector3.Distance(ring[i], ring[i - 1]) < 1e-3f) ring.RemoveAt(i); return [.. ring]; }

    /// <summary>Bulkhead at one end of the cabin, seen from inside. The rear one can have a doorway.</summary>
    private void Wall(MeshBuilder room, float z)
    {
        bool front = z == Z1; var ring = Ring(Inner, z);
        if (front || back is not { } hole) { room.Fan(Lining, front ? ring : ring.Reverse().ToArray()); return; }
        Frame(room, Lining, ring, hole, z, 1);
    }

    private (float Half, float Low, float High)? back;
    /// <summary>Opens the tail: a gate in the end wall, hinged at its lower or upper edge. The wall itself is drawn here too.</summary>
    /// <param name="angle">Degrees it swings.</param>
    public Mover Tailgate(string name, float half, float low, float high, bool down, float angle, Surf wall, Surf gate)
    {
        back = (half, low, high); float z = Outer.Z0; var ring = Ring(Outer, z); Frame(b, wall, ring, back.Value, z, -1);
        Vector3[] Hole(float at, float g) => [new(-half + g, high - g, at), new(half - g, high - g, at), new(half - g, low + g, at), new(-half + g, low + g, at)];
        Ribbon(b, Surf.Dark, Hole(z, 0).Zip(Hole(Z0, 0)).ToList(), true);
        var v = new Mover(name, "door", name, new(0, down ? low : high, z)) { Rooms = [0], Axis = down ? -Vector3.UnitX : Vector3.UnitX, Angle = angle }; var q = v.Mesh; q.MinSize = b.MinSize; float w = half * 2, h = high - low, d = Z0 - z;
        q.At(-v.Pivot, () =>
        {
            q.Beam(gate, new(0, (low + high) / 2, z - .04f), new(0, (low + high) / 2, z - .004f), w + .08f, h + .08f, .1f); q.Beam(gate, new(0, (low + high) / 2, z - .01f), new(0, (low + high) / 2, z + d * .5f), w - .03f, h - .03f, 0); q.Beam(Surf.Trim, new(0, (low + high) / 2, z + d * .5f), new(0, (low + high) / 2, Z0), w - .03f, h - .03f, 0);
            foreach (float x in new[] { -half * .72f, half * .72f }) q.Beam(Surf.Dark, new(x, low + .07f, z - .055f), new(x, high - .07f, z - .055f), .1f, .05f);
            for (int i = 0; i < 6; i++) q.Beam(Surf.Dark, new(-half + .12f, low + h * (i + .7f) / 6.4f, Z0 + .004f), new(half - .12f, low + h * (i + .7f) / 6.4f, Z0 + .004f), .035f, .02f, 0);
            q.Beam(Surf.Accent, new(-half * .45f, (low + high) / 2, z - .055f), new(half * .45f, (low + high) / 2, z - .055f), h * .3f, .04f); q.Beam(Surf.Metal, new(-.12f, down ? high - .1f : low + .1f, z - .075f), new(.12f, down ? high - .1f : low + .1f, z - .075f), .03f, .03f);
        });
        float y = down ? h / 2 : -h / 2; v.Solids.Add(new(new(-half, y - h / 2, -.03f), new(half, y + h / 2, d))); m.Movers.Add(v); return v;
    }

    /// <summary>Flat wall between an outline and a rectangular hole in it.</summary>
    private static void Frame(MeshBuilder q, Surf s, Vector3[] ring, (float Half, float Low, float High) hole, float z, float facing)
    {
        var c = new Vector2(0, (hole.Low + hole.High) / 2); float hy = (hole.High - hole.Low) / 2; var outline = ring.Select(p => new Vector2(p.X, p.Y) - c).ToArray(); var corners = new Vector2[] { new(hole.Half, hy), new(hole.Half, -hy), new(-hole.Half, -hy), new(-hole.Half, hy) };
        static float Angle(Vector2 p) => MathF.Atan2(p.X, p.Y); static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
        Vector2 Hit(Vector2[] poly, Vector2 d) { float best = 0; for (int i = 0; i < poly.Length; i++) { Vector2 a = poly[i], e = poly[(i + 1) % poly.Length] - a; float k = Cross(d, e); if (MathF.Abs(k) < 1e-7f) continue; float t = Cross(a, e) / k, u = Cross(a, d) / k; if (t > best && u is > -.001f and < 1.001f) best = t; } return d * best; }
        var angles = outline.Concat(corners).Select(Angle).Order().ToList(); for (int i = angles.Count - 1; i > 0; i--) if (angles[i] - angles[i - 1] < 1e-4f) angles.RemoveAt(i);
        for (int i = 0; i < angles.Count; i++)
        {
            Vector3 P(Vector2[] poly, float a) => new(c + Hit(poly, new(MathF.Sin(a), MathF.Cos(a))), z); float a0 = angles[i], a1 = angles[(i + 1) % angles.Count];
            Vector3 o0 = P(outline, a0), o1 = P(outline, a1), h0 = P(corners, a0), h1 = P(corners, a1); if (facing > 0) q.Quad(s, o1, o0, h0, h1); else q.Quad(s, o0, o1, h1, h0);
        }
    }
}
