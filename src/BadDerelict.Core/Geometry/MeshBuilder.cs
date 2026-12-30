using System.Numerics;

namespace BadDerelict.Core.Geometry;

/// <summary>Surface roles. A family's palette decides what each one actually looks like.</summary>
public enum Surf
{
    Hull, Accent, Dark, Metal, Mech, Glass, Window, Glow, GlowSoft, LightRed, LightGreen, LightWhite, Decal,
    // Interior roles. Clear is see-through glass; everything else is opaque.
    Wall, WallDark, Floor, Trim, Lamp, Screen, Fabric, Plant, Clear, GlowGrow, LightCase,
    // Vehicles
    Rubber,
}

public struct Vertex
{
    public Vector3 Position, Normal;
    public Vector2 Uv;
    public float Tint;
}

public sealed class SubMesh
{
    public required Surf Surface;
    public required Vertex[] Vertices;
    public required int[] Indices;
}

/// <summary>
/// Collects polygons under a transform stack. Conventions: metres, +Y up, +Z forward (bow),
/// counter-clockwise winding seen from outside.
/// </summary>
public sealed class MeshBuilder
{
    private struct Tri
    {
        public Vector3 A, B, C, N;
        public Surf Surface;
        public float Tint, SmoothCos;
    }

    private readonly List<Tri> _tris = [];
    private readonly Stack<(Matrix4x4 m, bool flip)> _stack = new();
    private Matrix4x4 _m = Matrix4x4.Identity;
    private bool _flip;

    /// <summary>Brightness multiplier stamped on new geometry; gives neighbouring plates slight variation.</summary>
    public float Tint = 1f;
    /// <summary>Edges between faces meeting at less than this angle are shaded smooth.</summary>
    public float SmoothDegrees = 28f;

    /// <summary>
    /// For levels of detail: solids smaller than this are left out, and what remains gets no bevels and fewer sides.
    /// The code that draws a ship runs exactly as at full detail, so every level has everything in the same place. Zero keeps all.
    /// </summary>
    public float MinSize;
    internal bool Skips(float a, float b, float c)
    {
        if (MinSize <= 0) return false; float big = MathF.Max(a, MathF.Max(b, c)), mid = MathF.Max(MathF.Min(a, b), MathF.Min(MathF.Max(a, b), c));
        return big < MinSize || mid < MinSize * .15f; // long but thin: rails, cables, painted lines
    }
    internal int Sides(int n) => MinSize <= 0 ? n : Math.Max(6, n / (MinSize > 1 ? 3 : 2));

    public int TriangleCount => _tris.Count;
    public bool IsMirrored => _flip;

    public void With(Matrix4x4 local, Action body)
    {
        _stack.Push((_m, _flip));
        _m = local * _m;
        if (local.GetDeterminant() < 0) _flip = !_flip;
        body();
        (_m, _flip) = _stack.Pop();
    }

    /// <summary>Runs the body twice: as is, and mirrored to the other side of the ship.</summary>
    public void Both(Action body)
    {
        body();
        With(Matrix4x4.CreateScale(-1, 1, 1), body);
    }

    public void At(Vector3 p, Action body) => With(Matrix4x4.CreateTranslation(p), body);

    public Vector3 ToShip(Vector3 p) => Vector3.Transform(p, _m);
    public Vector3 DirToShip(Vector3 d) => Vector3.Normalize(Vector3.TransformNormal(d, _m));

    public void Tri3(Surf surf, Vector3 a, Vector3 b, Vector3 c)
    {
        a = Vector3.Transform(a, _m); b = Vector3.Transform(b, _m); c = Vector3.Transform(c, _m);
        if (_flip) (b, c) = (c, b);
        var n = Vector3.Cross(b - a, c - a);
        float len = n.Length();
        if (len < 1e-7f) return; // degenerate: happens by design where insets clamp to a corner
        _tris.Add(new Tri { A = a, B = b, C = c, N = n / len, Surface = surf, Tint = Tint, SmoothCos = MathF.Cos(SmoothDegrees * MathF.PI / 180f) });
    }

    public void Quad(Surf surf, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        // Split along the shorter diagonal; behaves better on twisted quads.
        if (Vector3.DistanceSquared(a, c) <= Vector3.DistanceSquared(b, d)) { Tri3(surf, a, b, c); Tri3(surf, a, c, d); }
        else { Tri3(surf, a, b, d); Tri3(surf, b, c, d); }
    }

    /// <summary>Fan around the centroid. Fine for convex and mildly star-shaped outlines.</summary>
    public void Fan(Surf surf, IReadOnlyList<Vector3> ring)
    {
        var c = Vector3.Zero;
        foreach (var p in ring) c += p;
        c /= ring.Count;
        for (int i = 0; i < ring.Count; i++) Tri3(surf, c, ring[i], ring[(i + 1) % ring.Count]);
    }

    /// <summary>
    /// Removes everything inside the given ship-space boxes, slicing triangles that straddle a face.
    /// This is how window holes and rooms are cut out of the hull. Cut edges are left open.
    /// </summary>
    public void Subtract(IReadOnlyList<Interiors.Box> boxes)
    {
        foreach (var box in boxes)
        {
            var add = new List<Tri>(); int keep = 0;
            for (int i = 0; i < _tris.Count; i++)
            {
                var t = _tris[i]; var lo = Vector3.Min(t.A, Vector3.Min(t.B, t.C)); var hi = Vector3.Max(t.A, Vector3.Max(t.B, t.C));
                if (!box.Overlaps(new(lo - new Vector3(1e-4f), hi + new Vector3(1e-4f)))) { _tris[keep++] = t; continue; }
                var poly = new List<Vector3> { t.A, t.B, t.C };
                // Peel off the part outside each face in turn; what survives all six is inside and dropped.
                for (int f = 0; f < 6 && poly.Count > 2; f++)
                {
                    int ax = f / 2; bool max = f % 2 == 1; float plane = max ? box.Max[ax] : box.Min[ax]; float D(Vector3 p) => max ? p[ax] - plane : plane - p[ax];
                    Emit(Clip(poly, D, true)); poly = Clip(poly, D, false);
                }
                void Emit(List<Vector3> p)
                {
                    for (int k = 1; k + 1 < p.Count; k++)
                    {
                        var n = Vector3.Cross(p[k] - p[0], p[k + 1] - p[0]); if (n.Length() < 1e-6f) continue;
                        add.Add(t with { A = p[0], B = p[k], C = p[k + 1] });
                    }
                }
            }
            _tris.RemoveRange(keep, _tris.Count - keep); _tris.AddRange(add);
        }
    }

    /// <summary>The part of a polygon on one side of a plane, given as signed distance.</summary>
    private static List<Vector3> Clip(List<Vector3> p, Func<Vector3, float> d, bool positive)
    {
        var o = new List<Vector3>(); float s = positive ? 1 : -1;
        for (int i = 0; i < p.Count; i++)
        {
            var (a, b) = (p[i], p[(i + 1) % p.Count]); float da = d(a) * s, db = d(b) * s;
            if (da >= 0) o.Add(a); if (da > 0 && db < 0 || da < 0 && db > 0) o.Add(Vector3.Lerp(a, b, da / (da - db)));
        }
        return o;
    }

    /// <summary>Copies another finished mesh in under the current transform.</summary>
    public void Append(MeshBuilder other)
    {
        foreach (var t in other._tris)
        {
            var (p, q, r) = (Vector3.Transform(t.A, _m), Vector3.Transform(t.B, _m), Vector3.Transform(t.C, _m)); if (_flip) (q, r) = (r, q);
            _tris.Add(t with { A = p, B = q, C = r, N = Vector3.Normalize(Vector3.Cross(q - p, r - p)) });
        }
    }

    /// <summary>True when any part of the surface lies inside the box.</summary>
    public bool AnyInside(Interiors.Box box)
    {
        foreach (var t in _tris)
        {
            if (!box.Overlaps(new(Vector3.Min(t.A, Vector3.Min(t.B, t.C)) - new Vector3(1e-4f), Vector3.Max(t.A, Vector3.Max(t.B, t.C)) + new Vector3(1e-4f)))) continue;
            var poly = new List<Vector3> { t.A, t.B, t.C };
            for (int f = 0; f < 6 && poly.Count > 2; f++) { int ax = f / 2; bool max = f % 2 == 1; float plane = max ? box.Max[ax] : box.Min[ax]; poly = Clip(poly, p => max ? p[ax] - plane : plane - p[ax], false); }
            if (poly.Count > 2) return true;
        }
        return false;
    }

    public (Vector3 min, Vector3 max) Extent() => _tris.Aggregate((new Vector3(float.MaxValue), new Vector3(float.MinValue)), (e, t) => (Vector3.Min(e.Item1, Vector3.Min(t.A, Vector3.Min(t.B, t.C))), Vector3.Max(e.Item2, Vector3.Max(t.A, Vector3.Max(t.B, t.C)))));

    /// <summary>Drops every triangle of one surface that lies completely inside the box.</summary>
    public void Remove(Surf surf, Interiors.Box box) => _tris.RemoveAll(t => t.Surface == surf && box.Contains(t.A) && box.Contains(t.B) && box.Contains(t.C));

    /// <summary>True when a ray in ship space meets nothing up to the given distance. Brute force: for a handful of checks while building.</summary>
    public bool IsClear(Vector3 o, Vector3 d, float max) => Reach(o, d, max, true) >= max;

    /// <summary>How far a ray gets, at most <paramref name="max"/>.</summary>
    /// <param name="any">Any hit will do, not only the nearest.</param>
    /// <param name="glass">Whether clear panes stop it.</param>
    public float Reach(Vector3 o, Vector3 d, float max, bool any = false, bool glass = true)
    {
        foreach (var t in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_tris))
        {
            if (!glass && t.Surface == Surf.Clear) continue;
            var e1 = t.B - t.A; var e2 = t.C - t.A; var p = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, p); if (MathF.Abs(det) < 1e-9f) continue;
            var s = o - t.A; float u = Vector3.Dot(s, p) / det; if (u < 0 || u > 1) continue; var q = Vector3.Cross(s, e1); float v = Vector3.Dot(d, q) / det; if (v < 0 || u + v > 1) continue;
            float h = Vector3.Dot(e2, q) / det; if (h > 0 && h < max) { max = h; if (any) return h; }
        }
        return max;
    }

    /// <summary>Resolves normals and UVs. <paramref name="texScale"/> is metres per texture tile.</summary>
    public List<SubMesh> Build(float texScale)
    {
        // Smooth normals: average faces touching the same point whose angle is under the threshold.
        var byPoint = new Dictionary<(int, int, int), List<int>>();
        static (int, int, int) Key(Vector3 p) => ((int)MathF.Round(p.X * 500), (int)MathF.Round(p.Y * 500), (int)MathF.Round(p.Z * 500));
        for (int i = 0; i < _tris.Count; i++)
            foreach (var p in new[] { _tris[i].A, _tris[i].B, _tris[i].C })
            {
                var k = Key(p);
                if (!byPoint.TryGetValue(k, out var l)) byPoint[k] = l = [];
                if (l.Count == 0 || l[^1] != i) l.Add(i);
            }

        Vector3 NormalAt(in Tri t, Vector3 p)
        {
            var sum = Vector3.Zero;
            foreach (int i in byPoint[Key(p)])
            {
                var o = _tris[i];
                if (o.Surface == t.Surface && Vector3.Dot(o.N, t.N) >= t.SmoothCos)
                    sum += Vector3.Cross(o.B - o.A, o.C - o.A);
            }
            return sum.LengthSquared() > 1e-14f ? Vector3.Normalize(sum) : t.N;
        }

        var result = new List<SubMesh>();
        foreach (var group in _tris.GroupBy(t => t.Surface).OrderBy(g => g.Key))
        {
            var verts = new List<Vertex>();
            var idx = new List<int>();
            var seen = new Dictionary<Vertex, int>();
            foreach (var t in group)
                foreach (var p in new[] { t.A, t.B, t.C })
                {
                    var v = new Vertex { Position = p, Normal = NormalAt(t, p), Uv = Project(p, t.N) / texScale, Tint = t.Tint };
                    if (!seen.TryGetValue(v, out int id)) { seen[v] = id = verts.Count; verts.Add(v); }
                    idx.Add(id);
                }
            result.Add(new SubMesh { Surface = group.Key, Vertices = verts.ToArray(), Indices = idx.ToArray() });
        }
        return result;
    }

    /// <summary>World-scale box projection, so texel density matches across every part and ship.</summary>
    private static Vector2 Project(Vector3 p, Vector3 n)
    {
        var a = Vector3.Abs(n);
        if (a.X >= a.Y && a.X >= a.Z) return new(p.Z, -p.Y);
        if (a.Y >= a.Z) return new(p.Z, p.X);
        return new(p.X, -p.Y);
    }
}
