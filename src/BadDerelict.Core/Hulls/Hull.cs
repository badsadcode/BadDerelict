using System.Numerics;
using BadDerelict.Core.Geometry;

namespace BadDerelict.Core.Hulls;

/// <summary>
/// A lofted hull described by half cross-sections that vary along Z. The half profile runs from
/// the top centreline outward and down to the keel; the other half is mirrored.
/// The skin is not emitted in one go: callers cover it with <see cref="Cell"/>s, so plates,
/// recesses and window belts are part of the surface instead of boxes dropped on top.
/// </summary>
public sealed class Hull
{
    private readonly Func<float, Vector2[]> _section;
    private readonly float[] _breaks;
    private readonly List<(int band, float s0, float s1, float z0, float z1)> _busy = [];

    public float Z0 { get; }
    public float Z1 { get; }
    /// <summary>Points in the half profile. Side bands are 0..Points-2.</summary>
    public int Points { get; }

    public const int Top = -1, Bottom = -2;

    public Hull(float z0, float z1, IEnumerable<float> breaks, Func<float, Vector2[]> section)
    {
        (Z0, Z1, _section) = (z0, z1, section);
        _breaks = breaks.Append(z0).Append(z1).Where(z => z >= z0 && z <= z1).Distinct().Order().ToArray();
        Points = section(z0).Length;
    }

    /// <summary>Hull from keyframed curves: one (x, y) curve pair per profile point, over normalised length.</summary>
    public static Hull FromCurves(float z0, float z1, int smoothSteps, params (Curve x, Curve y)[] pts)
    {
        float T(float z) => (z - z0) / (z1 - z0);
        var times = smoothSteps > 0
            ? Enumerable.Range(0, smoothSteps + 1).Select(i => (float)i / smoothSteps)
            : pts.SelectMany(p => p.x.Times.Concat(p.y.Times)).Distinct();
        return new Hull(z0, z1, times.Select(t => z0 + t * (z1 - z0)), z => pts.Select(p => new Vector2(p.x.At(T(z)), p.y.At(T(z)))).ToArray());
    }

    /// <summary>Hull through explicit stations: z followed by x,y pairs from the top centreline to the keel.</summary>
    public static Hull FromStations(params float[][] st)
    {
        int n = (st[0].Length - 1) / 2; float z0 = st[0][0], z1 = st[^1][0];
        if (st.Any(q => q.Length != st[0].Length)) throw new ArgumentException("All stations need the same number of points.");
        return new Hull(z0, z1, st.Select(q => q[0]), z =>
        {
            int i = 0; while (i < st.Length - 2 && z > st[i + 1][0]) i++;
            float t = Math.Clamp((z - st[i][0]) / (st[i + 1][0] - st[i][0]), 0, 1);
            return Enumerable.Range(0, n).Select(k => new Vector2(float.Lerp(st[i][1 + 2 * k], st[i + 1][1 + 2 * k], t), float.Lerp(st[i][2 + 2 * k], st[i + 1][2 + 2 * k], t))).ToArray();
        });
    }

    public Vector2[] Section(float z) => _section(z);
    public IReadOnlyList<float> Breaks => _breaks;

    /// <summary>Surface point. s runs 0..1 per segment, and may span several segments when count > 1.</summary>
    public Vector3 P(int band, float s, float z)
    {
        var p = _section(z);
        Vector2 a, b; float u = s;
        if (band == Top) { b = p[0]; a = new(-b.X, b.Y); }
        else if (band == Bottom) { a = p[^1]; b = new(-a.X, a.Y); }
        else
        {
            int k = Math.Clamp(band + (int)MathF.Floor(s), 0, p.Length - 2);
            u = band + s - k;
            (a, b) = (p[k], p[k + 1]);
        }
        var q = Vector2.Lerp(a, b, u);
        return new(q.X, q.Y, z);
    }

    public Vector3 Normal(int band, float s, float z, float sMax = 1)
    {
        const float es = 0.01f; float ez = (Z1 - Z0) * 0.0005f;
        var ds = P(band, MathF.Min(sMax, s + es), z) - P(band, MathF.Max(0, s - es), z);
        var dz = P(band, s, MathF.Min(Z1, z + ez)) - P(band, s, MathF.Max(Z0, z - ez));
        var n = Vector3.Cross(dz, ds);
        return n.LengthSquared() < 1e-14f ? Vector3.UnitY : Vector3.Normalize(n);
    }

    /// <summary>Frame standing on the surface: +Y out, +Z towards the bow.</summary>
    public Matrix4x4 FrameAt(int band, float s, float z, float lift = 0)
    {
        var n = Normal(band, s, z);
        var fwd = Vector3.UnitZ - n * n.Z;
        fwd = fwd.LengthSquared() < 1e-4f ? Vector3.UnitY : Vector3.Normalize(fwd);
        return Shapes.Frame(P(band, s, z) + n * lift, Vector3.Cross(n, fwd), n, fwd);
    }

    public float Girth(int band, float z) => Vector3.Distance(P(band, 0, z), P(band, 1, z));

    public Cell Area(int band, float z0, float z1, float s0 = 0, float s1 = 1) => new(this, band, s0, s1, MathF.Max(z0, Z0), MathF.Min(z1, Z1), 0);

    internal IEnumerable<float> BreaksIn(float a, float b) => _breaks.Where(z => z > a + 0.001f && z < b - 0.001f);

    /// <summary>Marks an area as structurally busy so windows and markings avoid it.</summary>
    public void Occupy(Cell c) => _busy.Add((c.Band, c.S0, c.S1, c.Z0, c.Z1));
    public bool IsBusy(int band, float s, float z, float margin) =>
        _busy.Any(b => b.band == band && s >= b.s0 - 0.02f && s <= b.s1 + 0.02f && z > b.z0 - margin && z < b.z1 + margin);

    /// <summary>Half width available at height y, or 0 outside the hull.</summary>
    public float HalfWidthAt(float z, float y)
    {
        var p = _section(z);
        float w = 0;
        for (int i = 0; i + 1 < p.Length; i++)
        {
            float hi = MathF.Max(p[i].Y, p[i + 1].Y), lo = MathF.Min(p[i].Y, p[i + 1].Y);
            if (y > hi || y < lo || hi - lo < 1e-4f) continue;
            w = MathF.Max(w, float.Lerp(p[i].X, p[i + 1].X, (y - p[i].Y) / (p[i + 1].Y - p[i].Y)));
        }
        return w;
    }

    /// <summary>Finds the side band and s at height y. False if y misses the hull there.</summary>
    public bool TryFindSide(float z, float y, out int band, out float s)
    {
        var p = _section(z);
        float best = -1; band = 0; s = 0;
        for (int i = 0; i + 1 < p.Length; i++)
        {
            float dy = p[i + 1].Y - p[i].Y;
            // Skip near-flat bands: a window needs a wall, not a floor.
            if (MathF.Abs(dy) < 0.5f * MathF.Abs(p[i + 1].X - p[i].X)) continue;
            float u = (y - p[i].Y) / dy;
            if (u is < 0 or > 1) continue;
            float x = float.Lerp(p[i].X, p[i + 1].X, u);
            if (x > best) (best, band, s) = (x, i, u);
        }
        return best > 0;
    }

    /// <summary>Closes an end with a stepped cap: each step is (inset fraction toward centre, push along the end's outward axis).</summary>
    public void Cap(MeshBuilder b, bool bow, Surf rim, Surf face, params (float inset, float push)[] steps)
    {
        float z = bow ? Z1 : Z0, dir = bow ? 1 : -1;
        var half = _section(z);
        var ring = half.Concat(half.Reverse().Select(p => new Vector2(-p.X, p.Y))).ToList();
        for (int i = ring.Count - 1; i > 0; i--) if (Vector2.Distance(ring[i], ring[i - 1]) < 1e-3f) ring.RemoveAt(i);
        if (Vector2.Distance(ring[0], ring[^1]) < 1e-3f) ring.RemoveAt(ring.Count - 1);
        var c = new Vector2(0, (ring.Max(p => p.Y) + ring.Min(p => p.Y)) / 2);
        Vector3[] R(float inset, float push) => ring.Select(p => { var q = Vector2.Lerp(p, c, inset); return new Vector3(q.X, q.Y, z + dir * push); }).ToArray();
        var prev = R(0, 0);
        foreach (var (inset, push) in steps)
        {
            var next = R(inset, push);
            if (bow) b.LoftRings(rim, [prev, next], false, false); else b.LoftRings(rim, [next, prev], false, false);
            prev = next;
        }
        b.Fan(face, bow ? prev.Reverse().ToArray() : prev);
    }
}

/// <summary>
/// A rectangle of hull surface at some height above (or below) it. Cells split into smaller cells
/// and are finally filled. Because all of them sample the same hull, borders always meet.
/// </summary>
public readonly record struct Cell(Hull Hull, int Band, float S0, float S1, float Z0, float Z1, float H)
{
    public float Zm => (Z0 + Z1) / 2;
    public float Sm => (S0 + S1) / 2;
    public float Length => Z1 - Z0;
    public float Width => Hull.Girth(Band, Zm) * (S1 - S0);
    /// <summary>Narrowest end; tapered cells can pinch to nothing.</summary>
    public float MinWidth => MathF.Min(Hull.Girth(Band, Z0), Hull.Girth(Band, Z1)) * (S1 - S0);

    public Vector3 Point(float s, float z, float h) => Hull.P(Band, s, z) + Hull.Normal(Band, s, z) * h;
    public Matrix4x4 Frame(float s, float z) => Hull.FrameAt(Band, float.Lerp(S0, S1, s), float.Lerp(Z0, Z1, z), H);

    public IEnumerable<Cell> SplitZ(params float[] at)
    {
        float a = Z0;
        foreach (float z in at.Append(Z1)) if (z > a + 0.01f && z <= Z1 + 0.001f) { yield return this with { Z0 = a, Z1 = z }; a = z; }
    }

    public IEnumerable<Cell> SplitS(params float[] at)
    {
        float a = S0;
        foreach (float f in at.Append(1f)) { float s = S0 + (S1 - S0) * f; yield return this with { S0 = a, S1 = s }; a = s; }
    }

    public void Fill(MeshBuilder b, Surf surf)
    {
        var c = this;
        var zs = Hull.BreaksIn(Z0, Z1).Prepend(Z0).Append(Z1).ToArray();
        for (int i = 0; i + 1 < zs.Length; i++)
            b.Quad(surf, c.Point(S0, zs[i], H), c.Point(S0, zs[i + 1], H), c.Point(S1, zs[i + 1], H), c.Point(S1, zs[i], H));
    }

    /// <summary>
    /// Emits a border strip stepping inward by <paramref name="inset"/> metres and up by <paramref name="rise"/>
    /// (negative digs in), returning the remaining inner cell.
    /// </summary>
    public Cell Step(MeshBuilder b, Surf surf, float inset, float rise)
    {
        var o = this;
        float dz = MathF.Min(inset, Length * 0.45f);
        float girth0 = MathF.Max(0.01f, Width / MathF.Max(1e-4f, S1 - S0));
        float ds = MathF.Min(inset / girth0, (S1 - S0) * 0.45f);
        var n = new Cell(Hull, Band, S0 + ds, S1 - ds, Z0 + dz, Z1 - dz, H + rise);
        var zs = Hull.BreaksIn(Z0, Z1).Prepend(Z0).Append(Z1).ToArray();
        float In(float z) => Math.Clamp(z, n.Z0, n.Z1);
        // Breaks inside the margin would collapse into slivers; the clamp merges them.
        for (int i = 0; i + 1 < zs.Length; i++)
        {
            float a = zs[i], c = zs[i + 1], ia = i == 0 ? n.Z0 : In(a), ic = i + 2 == zs.Length ? n.Z1 : In(c);
            b.Quad(surf, o.Point(S0, a, H), o.Point(S0, c, H), n.Point(n.S0, ic, n.H), n.Point(n.S0, ia, n.H));
            b.Quad(surf, n.Point(n.S1, ia, n.H), n.Point(n.S1, ic, n.H), o.Point(S1, c, H), o.Point(S1, a, H));
        }
        b.Quad(surf, o.Point(S0, Z1, H), o.Point(S1, Z1, H), n.Point(n.S1, n.Z1, n.H), n.Point(n.S0, n.Z1, n.H));
        b.Quad(surf, o.Point(S1, Z0, H), o.Point(S0, Z0, H), n.Point(n.S0, n.Z0, n.H), n.Point(n.S1, n.Z0, n.H));
        return n;
    }
}
