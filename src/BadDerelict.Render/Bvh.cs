using System.Numerics;

namespace BadDerelict.Render;

/// <summary>Binned-SAH bounding volume hierarchy over a triangle soup.</summary>
public sealed class Bvh
{
    private struct Node { public Vector3 Min, Max; public int Left, Start, Count; }

    private readonly Node[] _n; private int _used = 1;
    private readonly int[] _idx;
    private readonly Vector3[] _a, _e1, _e2;

    public Bvh(Vector3[] p) // three positions per triangle
    {
        int n = p.Length / 3;
        _idx = Enumerable.Range(0, n).ToArray(); _n = new Node[Math.Max(2, n * 2)];
        var lo = new Vector3[n]; var hi = new Vector3[n]; var c = new Vector3[n];
        for (int i = 0; i < n; i++) { lo[i] = Vector3.Min(p[i * 3], Vector3.Min(p[i * 3 + 1], p[i * 3 + 2])); hi[i] = Vector3.Max(p[i * 3], Vector3.Max(p[i * 3 + 1], p[i * 3 + 2])); c[i] = (lo[i] + hi[i]) / 2; }
        Split(0, 0, n, lo, hi, c);
        _a = new Vector3[n]; _e1 = new Vector3[n]; _e2 = new Vector3[n];
        for (int i = 0; i < n; i++) { int t = _idx[i] * 3; _a[i] = p[t]; _e1[i] = p[t + 1] - p[t]; _e2[i] = p[t + 2] - p[t]; }
    }

    private void Split(int node, int start, int count, Vector3[] lo, Vector3[] hi, Vector3[] c)
    {
        Vector3 mn = new(float.MaxValue), mx = new(float.MinValue), cmn = mn, cmx = mx;
        for (int i = start; i < start + count; i++) { int t = _idx[i]; mn = Vector3.Min(mn, lo[t]); mx = Vector3.Max(mx, hi[t]); cmn = Vector3.Min(cmn, c[t]); cmx = Vector3.Max(cmx, c[t]); }
        _n[node] = new Node { Min = mn, Max = mx, Start = start, Count = count };
        if (count <= 4) return;
        const int bins = 12;
        float best = Area(mx - mn) * count; int axis = -1, cut = 0;
        for (int ax = 0; ax < 3; ax++)
        {
            float ext = cmx[ax] - cmn[ax]; if (ext < 1e-6f) continue;
            var bl = new Vector3[bins]; var bh = new Vector3[bins]; var bc = new int[bins];
            Array.Fill(bl, new(float.MaxValue)); Array.Fill(bh, new(float.MinValue));
            for (int i = start; i < start + count; i++) { int t = _idx[i], b = Math.Min(bins - 1, (int)((c[t][ax] - cmn[ax]) / ext * bins)); bl[b] = Vector3.Min(bl[b], lo[t]); bh[b] = Vector3.Max(bh[b], hi[t]); bc[b]++; }
            var ra = new float[bins]; var rc = new int[bins];
            Vector3 l = new(float.MaxValue), h = new(float.MinValue); int k = 0;
            for (int b = bins - 1; b > 0; b--) { l = Vector3.Min(l, bl[b]); h = Vector3.Max(h, bh[b]); k += bc[b]; ra[b] = k == 0 ? 0 : Area(h - l); rc[b] = k; }
            l = new(float.MaxValue); h = new(float.MinValue); k = 0;
            for (int b = 1; b < bins; b++)
            {
                l = Vector3.Min(l, bl[b - 1]); h = Vector3.Max(h, bh[b - 1]); k += bc[b - 1];
                if (k == 0 || rc[b] == 0) continue;
                float cost = Area(h - l) * k + ra[b] * rc[b];
                if (cost < best) (best, axis, cut) = (cost, ax, b);
            }
        }
        if (axis < 0) return;
        float e = cmx[axis] - cmn[axis]; int m = start;
        for (int i = start; i < start + count; i++) if (Math.Min(bins - 1, (int)((c[_idx[i]][axis] - cmn[axis]) / e * bins)) < cut) { (_idx[i], _idx[m]) = (_idx[m], _idx[i]); m++; }
        if (m == start || m == start + count) return;
        int left = _used; _used += 2;
        _n[node].Left = left; _n[node].Count = 0;
        Split(left, start, m - start, lo, hi, c); Split(left + 1, m, start + count - m, lo, hi, c);
    }

    private static float Area(Vector3 d) => d.X * d.Y + d.Y * d.Z + d.Z * d.X;

    /// <summary>Closest hit (or any hit, for shadow rays). Returns the source triangle index or -1.</summary>
    public int Hit(Vector3 o, Vector3 d, ref float tMax, out float u, out float v, bool any = false)
    {
        u = v = 0; int hit = -1;
        var inv = Vector3.One / d;
        Span<int> stack = stackalloc int[96]; int sp = 0; stack[sp++] = 0;
        while (sp > 0)
        {
            ref readonly var n = ref _n[stack[--sp]];
            if (Box(n, o, inv, tMax) == float.MaxValue) continue;
            if (n.Count > 0)
            {
                for (int i = n.Start; i < n.Start + n.Count; i++)
                {
                    var p = Vector3.Cross(d, _e2[i]); float det = Vector3.Dot(_e1[i], p);
                    if (MathF.Abs(det) < 1e-12f) continue;
                    float f = 1 / det; var s = o - _a[i]; float uu = f * Vector3.Dot(s, p); if (uu < 0 || uu > 1) continue;
                    var q = Vector3.Cross(s, _e1[i]); float vv = f * Vector3.Dot(d, q); if (vv < 0 || uu + vv > 1) continue;
                    float t = f * Vector3.Dot(_e2[i], q);
                    if (t > 0 && t < tMax) { tMax = t; u = uu; v = vv; hit = _idx[i]; if (any) return hit; }
                }
                continue;
            }
            float a = Box(_n[n.Left], o, inv, tMax), b = Box(_n[n.Left + 1], o, inv, tMax);
            int near = n.Left, far = n.Left + 1; if (b < a) { (a, b) = (b, a); (near, far) = (far, near); }
            if (b < float.MaxValue) stack[sp++] = far;
            if (a < float.MaxValue) stack[sp++] = near;
        }
        return hit;
    }

    private static float Box(in Node n, Vector3 o, Vector3 inv, float tMax)
    {
        var a = (n.Min - o) * inv; var b = (n.Max - o) * inv;
        var l = Vector3.Min(a, b); var h = Vector3.Max(a, b);
        float t0 = MathF.Max(MathF.Max(l.X, l.Y), l.Z), t1 = MathF.Min(MathF.Min(h.X, h.Y), h.Z);
        return t1 >= MathF.Max(t0, 0) && t0 < tMax ? MathF.Max(t0, 0) : float.MaxValue;
    }
}
