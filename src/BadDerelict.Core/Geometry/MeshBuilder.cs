using System.Numerics;

namespace BadDerelict.Core.Geometry;

/// <summary>Surface roles. A family's palette decides what each one actually looks like.</summary>
public enum Surf
{
    Hull, Accent, Dark, Metal, Mech, Glass, Window, Glow, GlowSoft, LightRed, LightGreen, LightWhite, Decal,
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
