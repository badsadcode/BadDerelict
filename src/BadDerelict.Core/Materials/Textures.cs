using System.Numerics;
using BadDerelict.Core.Geometry;

namespace BadDerelict.Core.Materials;

/// <summary>A seamless tiling PBR set. Color is a linear multiplier up to about 1; OrmMap is occlusion/roughness/metal (glTF order).</summary>
public sealed class TextureMaps(int size)
{
    public int Size { get; } = size;
    public Vector3[] Color { get; } = new Vector3[size * size];
    public Vector3[] Normal { get; } = new Vector3[size * size];
    /// <summary>x occlusion, y roughness multiplier, z metallic multiplier.</summary>
    public Vector3[] Orm { get; } = new Vector3[size * size];
}

/// <summary>Procedural texture sets, generated once per size.</summary>
public static class Textures
{
    private static readonly Dictionary<(TexSet, int), TextureMaps> Cache = [];

    public static TextureMaps Get(TexSet set, int size)
    {
        lock (Cache)
        {
            if (!Cache.TryGetValue((set, size), out var t)) Cache[(set, size)] = t = Make(set, size);
            return t;
        }
    }

    private static TextureMaps Make(TexSet set, int n)
    {
        var rng = new Rng(0xBAD1DEA5).Fork(set.ToString());
        var h = new float[n * n]; var val = new float[n * n]; var edge = new float[n * n];
        Array.Fill(val, 1f); Array.Fill(edge, 1e3f);
        var coarse = Noise(rng, n, 4, 5); var fine = Noise(rng, n, 32, 3);
        var streak = Noise(rng, n, 6, 4, 6);

        if (set is TexSet.Plating or TexSet.Machinery)
        {
            int depth = set == TexSet.Plating ? 4 : 7;
            float groove = n * (set == TexSet.Plating ? .0022f : .003f);
            SplitPanel(0, 0, n, n, depth);
            void SplitPanel(int x, int y, int w, int l, int d)
            {
                int min = n / (set == TexSet.Plating ? 14 : 28);
                if (d > 0 && Math.Max(w, l) > min * 2 && (d > 2 || rng.Chance(.75f)))
                {
                    float f = rng.Range(.28f, .72f);
                    if (w > l * rng.Range(.7f, 1.4f)) { int c = Math.Max(1, (int)(w * f)); SplitPanel(x, y, c, l, d - 1); SplitPanel(x + c, y, w - c, l, d - 1); }
                    else { int c = Math.Max(1, (int)(l * f)); SplitPanel(x, y, w, c, d - 1); SplitPanel(x, y + c, w, l - c, d - 1); }
                    return;
                }
                float v = 1 + rng.Range(-.09f, .09f) * (set == TexSet.Machinery ? 2.4f : 1), lift = set == TexSet.Machinery ? rng.Range(0, 1f) : rng.Range(0, .1f);
                bool rivets = rng.Chance(set == TexSet.Plating ? .35f : .2f);
                int pitch = Math.Max(6, n / 64);
                for (int j = 0; j < l; j++)
                    for (int i = 0; i < w; i++)
                    {
                        int k = (y + j) % n * n + (x + i) % n;
                        float e = MathF.Min(MathF.Min(i, w - 1 - i), MathF.Min(j, l - 1 - j)) + .5f;
                        val[k] = v; edge[k] = e / n;
                        h[k] = lift - (1 - Smooth(e / (groove * 1.6f))) * 1.1f;
                        if (!rivets) continue;
                        // Rivets run a fixed distance inside the seam.
                        float m = n * .012f, best = 9e9f;
                        foreach (var (a, c) in new[] { (i - m, (float)j), (w - 1 - i - m, j), (j - m, i), (l - 1 - j - m, i) })
                        {
                            float q = c % pitch - pitch / 2f; best = MathF.Min(best, a * a + q * q);
                        }
                        float r = n * .0022f;
                        if (best < r * r) h[k] += .5f * MathF.Sqrt(1 - best / (r * r));
                    }
            }
        }
        else if (set == TexSet.Shell)
        {
            // Overlapping growth cells, like nacre: distance to nearest and second nearest seed.
            var seeds = Enumerable.Range(0, 60).Select(_ => new Vector3(rng.Next(), rng.Next(), rng.Range(-1, 1))).ToArray();
            Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                {
                    float d1 = 9, d2 = 9, id = 0;
                    foreach (var s in seeds)
                    {
                        float dx = MathF.Abs(s.X - (x + .5f) / n), dy = MathF.Abs(s.Y - (y + .5f) / n);
                        dx = MathF.Min(dx, 1 - dx); dy = MathF.Min(dy, 1 - dy);
                        float d = MathF.Sqrt(dx * dx * .35f + dy * dy * 2.2f);
                        if (d < d1) { d2 = d1; d1 = d; id = s.Z; } else if (d < d2) d2 = d;
                    }
                    int k = y * n + x;
                    float e = d2 - d1;
                    val[k] = 1 + id * .035f; edge[k] = 1;
                    h[k] = Smooth(e / .02f) * .5f + MathF.Sin(d1 * 260) * .012f;
                }
            });
        }

        else if (set == TexSet.Tread)
        {
            // Raised diamond lugs, alternating direction, on plates with a seam at the tile border
            const int cells = 24;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int k = y * n + x; float u = (float)x / n * cells, v = (float)y / n * cells; int cx = (int)u, cy = (int)v; float du = u - cx - .5f, dv = v - cy - .5f; bool flip = (cx + cy) % 2 == 0;
                    float p = (flip ? du + dv : du - dv) * .707f, q = (flip ? du - dv : du + dv) * .707f, d = 1 - (p * p / .13f + q * q / .012f);
                    float e = MathF.Min(MathF.Min(x, n - 1 - x), MathF.Min(y, n - 1 - y)) / n; edge[k] = e + .0005f; val[k] = 1 + MathF.Max(0, MathF.Min(d, .4f)) * .55f; h[k] = MathF.Max(0, MathF.Min(d * 2, 1)) * .5f - (e < .004f ? 1 : 0);
                }
        }

        var t = new TextureMaps(n);
        float bump = set switch { TexSet.Plating => 1.5f, TexSet.Machinery => 2.4f, TexSet.Shell => 1.0f, _ => .5f } * n / 1024f;
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                int k = y * n + x;
                float H(int i, int j) { int q = (j + n) % n * n + (i + n) % n; return h[q] + fine[q] * .03f; }
                float gx = (H(x + 1, y) - H(x - 1, y)) * bump, gy = (H(x, y + 1) - H(x, y - 1)) * bump;
                t.Normal[k] = Vector3.Normalize(new(-gx, gy, 1)); // glTF: +Y is up in texture space

                float dirt = Smooth((coarse[k] - .45f) * 2.2f), run = Smooth((streak[k] - .5f) * 3f);
                float v = val[k], rough = 1, metal = 1; var col = Vector3.One;
                switch (set)
                {
                    case TexSet.Plating:
                        v *= 1 - .16f * dirt - .12f * run;
                        v *= .55f + .45f * Smooth(edge[k] / .004f);
                        // Chipped edges: paint lost near seams where noise is high.
                        float chip = Smooth((fine[k] * .6f + coarse[k] * .6f - .66f - edge[k] * 9) * 9);
                        v = float.Lerp(v, .62f, chip * .8f);
                        col = Vector3.Lerp(Vector3.One, new(1.02f, .96f, .88f), dirt);
                        rough = .92f + .28f * dirt - .2f * chip + .1f * fine[k];
                        break;
                    case TexSet.Tread:
                        v *= (.45f + .55f * Smooth(edge[k] / .006f)) * (1 - .4f * dirt); rough = .75f + .55f * dirt; break;
                    case TexSet.Machinery:
                        v *= (.6f + .4f * Smooth(edge[k] / .006f)) * (1 - .3f * dirt);
                        rough = .85f + .4f * dirt; break;
                    case TexSet.BareMetal:
                        v *= .82f + .3f * streak[k] - .2f * dirt; col = Vector3.Lerp(Vector3.One, new(1.05f, .93f, .8f), dirt * .7f);
                        rough = .75f + .6f * fine[k] * coarse[k] * 2 + .2f * dirt; break;
                    case TexSet.Shell:
                        v *= .97f + .06f * coarse[k];
                        col = new Vector3(1) + new Vector3(MathF.Sin(coarse[k] * 14), MathF.Sin(coarse[k] * 14 + 2.1f), MathF.Sin(coarse[k] * 14 + 4.2f)) * .035f;
                        rough = .8f + .4f * coarse[k]; break;
                }
                t.Color[k] = Vector3.Max(Vector3.Zero, col * v);
                t.Orm[k] = new(set == TexSet.Shell ? 1 : .6f + .4f * Smooth(edge[k] / .005f), Math.Clamp(rough, .3f, 1.35f), metal);
            }
        });
        return t;
    }

    private static float Smooth(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }

    /// <summary>Tiling fractal value noise in 0..1. Stretch elongates features along V.</summary>
    private static float[] Noise(Rng rng, int n, int freq, int octaves, int stretch = 1)
    {
        var o = new float[n * n]; float amp = 1, sum = 0;
        for (int q = 0; q < octaves; q++, amp *= .5f, freq *= 2)
        {
            int fx = Math.Min(freq * stretch, n), fy = Math.Min(freq, n); float a = amp;
            var g = Enumerable.Range(0, fx * fy).Select(_ => rng.Next()).ToArray(); sum += amp;
            Parallel.For(0, n, y =>
            {
                float v = (float)y / n * fy; int j = (int)v; float t = Smooth(v - j);
                for (int x = 0; x < n; x++)
                {
                    float u = (float)x / n * fx; int i = (int)u; float s = Smooth(u - i);
                    float G(int p, int r) => g[r % fy * fx + p % fx];
                    o[y * n + x] += a * float.Lerp(float.Lerp(G(i, j), G(i + 1, j), s), float.Lerp(G(i, j + 1), G(i + 1, j + 1), s), t);
                }
            });
        }
        for (int i = 0; i < o.Length; i++) o[i] /= sum;
        return o;
    }
}
