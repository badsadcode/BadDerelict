using System.Numerics;

namespace BadDerelict.Core.Geometry;

/// <summary>Reusable solids. Everything emits into the builder's current transform.</summary>
public static class Shapes
{
    public static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// <summary>Box with chamfered top edges, standing on y=0. The workhorse of greebles; has no bottom.</summary>
    public static void Block(this MeshBuilder b, Surf s, Vector3 basePos, float w, float h, float l, float chamfer = 0, Surf? top = null)
    {
        if (b.Skips(w, h, l)) return; if (b.MinSize > 0) chamfer = 0;
        float x = w / 2, z = l / 2, c = MathF.Min(chamfer, MathF.Min(MathF.Min(x, z), h) * 0.8f);
        Vector3[] Ring(float y, float i) =>
        [
            basePos + V(-x + i, y, -z + i), basePos + V(-x + i, y, z - i), basePos + V(x - i, y, z - i), basePos + V(x - i, y, -z + i),
        ];
        var r0 = Ring(0, 0); var r1 = Ring(h - c, 0); var r2 = Ring(h, c);
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            b.Quad(s, r0[i], r0[j], r1[j], r1[i]);
            if (c > 0) b.Quad(s, r1[i], r1[j], r2[j], r2[i]);
        }
        b.Quad(top ?? s, r2[0], r2[1], r2[2], r2[3]);
    }

    /// <summary>Closed box around a centre with all edges along Z chamfered.</summary>
    public static void Beam(this MeshBuilder b, Surf s, Vector3 from, Vector3 to, float w, float h, float chamfer = 0.15f)
    {
        if (b.Skips(w, h, Vector3.Distance(from, to))) return; if (b.MinSize > 0) chamfer = 0;
        float c = MathF.Min(w, h) * chamfer, x = w / 2, y = h / 2;
        // Bevels on thumb-thick rods cost more triangles than whole walls and never show.
        Vector2[] o = c == 0 || MathF.Min(w, h) < .07f ? [new(-x, y), new(x, y), new(x, -y), new(-x, -y)] : [new(-x + c, y), new(x - c, y), new(x, y - c), new(x, -y + c), new(x - c, -y), new(-x + c, -y), new(-x, -y + c), new(-x, y - c)];
        b.With(Look(from, to), () => b.Extrude(s, o, 0, Vector3.Distance(from, to)));
    }

    /// <summary>Extrudes an outline (clockwise seen from the bow) along +Z, capped at both ends.</summary>
    public static void Extrude(this MeshBuilder b, Surf s, IReadOnlyList<Vector2> o, float z0, float z1)
    {
        b.LoftRings(s, [o.Select(p => V(p.X, p.Y, z0)).ToArray(), o.Select(p => V(p.X, p.Y, z1)).ToArray()]);
    }

    /// <summary>Extrudes a side profile (z, y) across X, centred. Profile runs back-bottom → front-bottom → up → back-top.</summary>
    public static void Extrude2(this MeshBuilder b, Surf s, float w, IReadOnlyList<Vector2> o)
    {
        // Re-express the profile for Extrude, whose outline lives in the plane across its travel direction.
        b.With(Frame(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX), () => b.Extrude(s, o.Select(p => new Vector2(-p.X, p.Y)).ToArray(), -w / 2, w / 2));
    }

    /// <summary>Skins a series of rings. Rings run clockwise when looking from the last ring back at the first... i.e. top → right → bottom → left with travel along +Z.</summary>
    public static void LoftRings(this MeshBuilder b, Surf s, IReadOnlyList<Vector3[]> rings, bool capStart = true, bool capEnd = true)
    {
        for (int r = 0; r + 1 < rings.Count; r++)
        {
            var a = rings[r]; var c = rings[r + 1];
            for (int i = 0; i < a.Length; i++)
            {
                int j = (i + 1) % a.Length;
                b.Quad(s, a[i], c[i], c[j], a[j]);
            }
        }
        if (capStart) b.Fan(s, rings[0]);
        if (capEnd) b.Fan(s, rings[^1].Reverse().ToArray());
    }

    /// <summary>
    /// Revolves (radius, z) pairs around the Z axis, travelling +Z on the outside. Going back in -Z at a
    /// smaller radius produces an inside surface, which is how nozzles are made.
    /// </summary>
    public static void Lathe(this MeshBuilder b, Func<int, Surf> surf, IReadOnlyList<Vector2> profile, int segs = 20)
    {
        segs = b.Sides(segs);
        for (int i = 0; i + 1 < profile.Count; i++)
            for (int k = 0; k < segs; k++)
            {
                Vector3 P(Vector2 rz, int q)
                {
                    float a = MathF.Tau * (q % segs) / segs;
                    return V(MathF.Sin(a) * rz.X, MathF.Cos(a) * rz.X, rz.Y);
                }
                var (p, q2) = (profile[i], profile[i + 1]);
                b.Quad(surf(i), P(p, k), P(q2, k), P(q2, k + 1), P(p, k + 1));
            }
    }

    public static void Lathe(this MeshBuilder b, Surf s, IReadOnlyList<Vector2> profile, int segs = 20) => b.Lathe(_ => s, profile, segs);

    public static void Cylinder(this MeshBuilder b, Surf s, Vector3 from, Vector3 to, float r, int segs = 12, float chamfer = 0.1f)
    {
        if (b.Skips(r * 2, r * 2, Vector3.Distance(from, to))) return; if (b.MinSize > 0) chamfer = 0;
        float l = Vector3.Distance(from, to), c = r < .1f ? 0 : MathF.Min(r * chamfer, l * 0.4f);
        b.With(Look(from, to), () => b.Lathe(s, [new(0, 0), new(r - c, 0), new(r, c), new(r, l - c), new(r - c, l), new(0, l)], segs));
    }

    /// <summary>Capsule-ended pressure tank.</summary>
    public static void Tank(this MeshBuilder b, Surf s, Vector3 from, Vector3 to, float r, int segs = 18)
    {
        float l = Vector3.Distance(from, to);
        var p = new List<Vector2>();
        const int n = 5;
        float cap = MathF.Min(r * 0.8f, l / 2);
        for (int i = 0; i <= n; i++) { float a = MathF.PI / 2 * i / n; p.Add(new(r * MathF.Sin(a), cap * (1 - MathF.Cos(a)))); }
        for (int i = n; i >= 0; i--) { float a = MathF.PI / 2 * i / n; p.Add(new(r * MathF.Sin(a), l - cap * (1 - MathF.Cos(a)))); }
        b.With(Look(from, to), () => b.Lathe(s, p, segs));
    }

    /// <summary>Pipe along a polyline, with mitred joints.</summary>
    public static void Pipe(this MeshBuilder b, Surf s, IReadOnlyList<Vector3> path, float r, int segs = 6)
    {
        if (b.Skips(r * 2, r * 2, Vector3.Distance(path[0], path[^1]))) return;
        var rings = new List<Vector3[]>();
        for (int i = 0; i < path.Count; i++)
        {
            var din = i > 0 ? Vector3.Normalize(path[i] - path[i - 1]) : Vector3.Normalize(path[1] - path[0]);
            var dout = i + 1 < path.Count ? Vector3.Normalize(path[i + 1] - path[i]) : din;
            var d = Vector3.Normalize(din + dout);
            float mitre = 1f / MathF.Max(0.5f, Vector3.Dot(d, din));
            var (right, up) = Basis(d);
            rings.Add(Enumerable.Range(0, segs).Select(k =>
            {
                float a = MathF.Tau * k / segs;
                return path[i] + (right * MathF.Sin(a) + up * MathF.Cos(a)) * r * mitre;
            }).ToArray());
        }
        b.LoftRings(s, rings);
    }

    /// <summary>
    /// Sweeps a superellipse along a smooth path. size(t) gives half width/height; "up" fixes the roll.
    /// Exponent 2 is an ellipse, higher is boxier, lower gives knife edges.
    /// </summary>
    public static void Sweep(this MeshBuilder b, Func<float, Surf> surf, Func<float, Vector3> path, Func<float, Vector2> size,
        Func<float, Vector3> up, int steps = 32, int segs = 16, float exponent = 2f)
    {
        Vector3[] Ring(float t)
        {
            const float e = 0.002f;
            var d = Vector3.Normalize(path(MathF.Min(1, t + e)) - path(MathF.Max(0, t - e)));
            var right = Vector3.Normalize(Vector3.Cross(up(t), d));
            var u = Vector3.Cross(d, right);
            var h = size(t);
            return Enumerable.Range(0, segs).Select(k =>
            {
                float a = MathF.Tau * k / segs, sn = MathF.Sin(a), cs = MathF.Cos(a);
                float x = MathF.Sign(sn) * MathF.Pow(MathF.Abs(sn), 2 / exponent), y = MathF.Sign(cs) * MathF.Pow(MathF.Abs(cs), 2 / exponent);
                return path(t) + right * (x * h.X) + u * (y * h.Y);
            }).ToArray();
        }
        Vector3[] prev = Ring(0);
        b.Fan(surf(0), prev);
        for (int i = 1; i <= steps; i++)
        {
            var cur = Ring((float)i / steps);
            b.LoftRings(surf((i - 0.5f) / steps), [prev, cur], false, false);
            prev = cur;
        }
        b.Fan(surf(1), prev.Reverse().ToArray());
    }

    public static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float u = 1 - t;
        return a * (u * u * u) + b * (3 * u * u * t) + c * (3 * u * t * t) + d * (t * t * t);
    }

    /// <summary>
    /// Bevelled slab lofted from root to tip: wings, fins, pylons, radiators. Chord runs along Z.
    /// Each station is (leading edge point, trailing edge point, thickness); "n" is the slab's thickness direction.
    /// </summary>
    public static void Blade(this MeshBuilder b, Surf s, Vector3 n, params (Vector3 lead, Vector3 trail, float thick)[] st)
    {
        var span = st[^1].lead + st[^1].trail - st[0].lead - st[0].trail;
        // Keep faces pointing outward whichever way the blade grows.
        bool rev = Vector3.Dot(Vector3.Cross(n, st[0].lead - st[0].trail), span) > 0;
        var rings = st.Select(q =>
        {
            var c = q.trail - q.lead; var h = n * (q.thick / 2);
            Vector3[] r = [q.lead + h * 0.15f, q.lead + c * 0.14f + h, q.lead + c * 0.72f + h, q.trail + h * 0.2f, q.trail - h * 0.2f, q.lead + c * 0.72f - h, q.lead + c * 0.14f - h, q.lead - h * 0.15f];
            return rev ? r : r.Reverse().ToArray();
        }).ToArray();
        b.LoftRings(s, rings);
    }

    /// <summary>Arc of a ring in the XY plane with a rectangular, bevelled section. Angles in degrees, 0 = up, clockwise from the bow... towards +X.</summary>
    public static void ArcBand(this MeshBuilder b, Surf s, float radius, float w, float l, float a0, float a1, int segs)
    {
        if (b.Skips(w, l, radius)) return; segs = MathF.Abs(a1 - a0) < 90 ? segs : b.Sides(segs);
        float c = MathF.Min(w, l) * 0.2f;
        Vector2[] o = [new(-w / 2, -l / 2 + c), new(-w / 2, l / 2 - c), new(-w / 2 + c, l / 2), new(w / 2 - c, l / 2), new(w / 2, l / 2 - c), new(w / 2, -l / 2 + c), new(w / 2 - c, -l / 2), new(-w / 2 + c, -l / 2)];
        var rings = new List<Vector3[]>();
        for (int i = 0; i <= segs; i++)
        {
            float a = (a0 + (a1 - a0) * i / segs) * MathF.PI / 180;
            var dir = V(MathF.Sin(a), MathF.Cos(a), 0);
            rings.Add(o.Select(p => dir * (radius + p.X) + V(0, 0, p.Y)).ToArray());
        }
        bool full = MathF.Abs(a1 - a0) >= 359.9f;
        b.LoftRings(s, rings, !full, !full);
    }

    /// <summary>Transform taking +Z to the from→to direction, origin at from, keeping Y up where possible.</summary>
    public static Matrix4x4 Look(Vector3 from, Vector3 to)
    {
        var d = Vector3.Normalize(to - from);
        var (right, up) = Basis(d);
        return Frame(from, right, up, d);
    }

    public static Matrix4x4 Frame(Vector3 o, Vector3 x, Vector3 y, Vector3 z) =>
        new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, o.X, o.Y, o.Z, 1);

    private static (Vector3 right, Vector3 up) Basis(Vector3 d)
    {
        var hint = MathF.Abs(d.Y) > 0.95f ? Vector3.UnitZ : Vector3.UnitY;
        var right = Vector3.Normalize(Vector3.Cross(hint, d));
        return (right, Vector3.Cross(d, right));
    }
}
