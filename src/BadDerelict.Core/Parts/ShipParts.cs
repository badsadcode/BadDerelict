using System.Numerics;
using BadDerelict.Core.Geometry;

namespace BadDerelict.Core.Parts;

/// <summary>Hero parts shared by families. Local frames: engines exhaust towards -Z, turrets stand on y=0 aiming +Z.</summary>
public static class ShipParts
{
    /// <summary>Bell nozzle with throat glow. Origin is the mounting face; r is the bell's exit radius.</summary>
    public static void Bell(MeshBuilder b, float r, float len, int segs = 28)
    {
        b.SmoothDegrees = 40;
        // Outer skin, from lip forward to the mount.
        b.Lathe(Surf.Dark, [new(r * 0.97f, -len), new(r, -len * 0.96f), new(r * 0.99f, -len * 0.86f), new(r * 0.92f, -len * 0.6f), new(r * 0.78f, -len * 0.3f), new(r * 0.62f, -len * 0.08f), new(r * 0.6f, 0)], segs);
        // Stiffening hoops.
        foreach (float t in new[] { 0.32f, 0.62f, 0.88f })
        {
            float rr = r * (t < 0.5f ? 0.81f : t < 0.7f ? 0.94f : 1.0f);
            b.Lathe(Surf.Metal, [new(rr * 0.97f, -len * t - r * 0.05f), new(rr * 1.05f, -len * t - r * 0.035f), new(rr * 1.05f, -len * t + r * 0.035f), new(rr * 0.97f, -len * t + r * 0.05f)], segs);
        }
        // Inside, front to back is reversed: we travel -Z at the inner radius.
        b.Lathe(i => i == 0 ? Surf.Glow : i == 1 ? Surf.GlowSoft : Surf.Mech,
            [new(0, -len * 0.16f), new(r * 0.46f, -len * 0.16f), new(r * 0.62f, -len * 0.36f), new(r * 0.80f, -len * 0.66f), new(r * 0.92f, -len * 0.95f), new(r * 0.97f, -len)], segs);
        for (int i = 0; i < 6; i++)
            b.With(Matrix4x4.CreateRotationZ(i * MathF.Tau / 6 + 0.3f), () =>
                b.Pipe(Surf.Metal, [new(0, r * 0.68f, 0), new(0, r * 0.86f, -len * 0.3f), new(0, r * 1.0f, -len * 0.62f)], r * 0.035f, 5));
        b.SmoothDegrees = 28;
    }

    /// <summary>Square-ish military thruster: armoured shroud, vanes, glowing slot.</summary>
    public static void SlotThruster(MeshBuilder b, float w, float h, float len, int vanes = 4)
    {
        float c = MathF.Min(w, h) * 0.24f;
        Vector3[] R(float k, float z)
        {
            float x = w / 2 * k, y = h / 2 * k, cc = c * k;
            return [new(-x + cc, y, z), new(x - cc, y, z), new(x, y - cc, z), new(x, -y + cc, z), new(x - cc, -y, z), new(-x + cc, -y, z), new(-x, -y + cc, z), new(-x, y - cc, z)];
        }
        b.LoftRings(Surf.Dark, [R(0.94f, -len), R(1f, -len * 0.94f), R(1.06f, -len * 0.45f), R(1.06f, -len * 0.3f), R(0.92f, 0)], false, true);
        b.LoftRings(Surf.Metal, [R(1.08f, -len * 0.42f), R(1.1f, -len * 0.4f), R(1.1f, -len * 0.33f), R(1.08f, -len * 0.31f)]);
        // Inner walls: rings in reverse travel, so order flips to face inward.
        b.LoftRings(Surf.Mech, [R(0.84f, -len * 0.93f), R(0.94f, -len)], false, false);
        b.LoftRings(Surf.GlowSoft, [Rev(R(0.84f, -len * 0.93f)), Rev(R(0.76f, -len * 0.3f))], false, false);
        b.Fan(Surf.Glow, R(0.76f, -len * 0.3f));
        for (int i = 1; i <= vanes; i++)
        {
            float x = w * 0.84f * ((float)i / (vanes + 1) - 0.5f);
            b.Beam(Surf.Dark, new(x, 0, -len * 0.97f), new(x, 0, -len * 0.55f), w * 0.035f, h * 0.84f, 0.2f);
        }
        static Vector3[] Rev(Vector3[] r) => r.Reverse().ToArray();
    }

    public static void Turret(MeshBuilder b, float size, int barrels, Surf skin, float elevation = 0.1f)
    {
        float s = size;
        b.Cylinder(Surf.Dark, new(0, 0, 0), new(0, s * 0.16f, 0), s * 0.62f, 20, 0.08f);
        b.At(new(0, s * 0.16f, 0), () =>
        {
            // Wedge-faced house, low at the front.
            Vector3[] low = [new(-s * .42f, 0, -s * .5f), new(-s * .5f, 0, s * .1f), new(-s * .34f, 0, s * .55f), new(s * .34f, 0, s * .55f), new(s * .5f, 0, s * .1f), new(s * .42f, 0, -s * .5f)];
            Vector3[] mid = low.Select(p => p with { Y = s * 0.16f }).ToArray();
            Vector3[] top = [new(-s * .3f, s * .42f, -s * .44f), new(-s * .34f, s * .42f, s * .02f), new(-s * .24f, s * .34f, s * .24f), new(s * .24f, s * .34f, s * .24f), new(s * .34f, s * .42f, s * .02f), new(s * .3f, s * .42f, -s * .44f)];
            for (int i = 0; i < 6; i++)
            {
                int j = (i + 1) % 6;
                b.Quad(skin, low[i], low[j], mid[j], mid[i]);
                b.Quad(skin, mid[i], mid[j], top[j], top[i]);
            }
            b.Fan(skin, top);
            b.Block(Surf.Mech, new(0, s * 0.4f, -s * 0.28f), s * 0.4f, s * 0.1f, s * 0.22f, s * 0.03f);
            b.With(Matrix4x4.CreateRotationX(-elevation) * Matrix4x4.CreateTranslation(0, s * 0.22f, s * 0.36f), () =>
            {
                for (int i = 0; i < barrels; i++)
                {
                    float x = (i - (barrels - 1) / 2f) * s * 0.24f;
                    b.Cylinder(Surf.Dark, new(x, 0, 0), new(x, 0, s * 0.45f), s * 0.085f, 10);
                    b.Cylinder(Surf.Metal, new(x, 0, s * 0.45f), new(x, 0, s * 1.35f), s * 0.05f, 10);
                    b.Cylinder(Surf.Dark, new(x, 0, s * 1.35f), new(x, 0, s * 1.5f), s * 0.072f, 10);
                }
            });
        });
    }

    /// <summary>Framed window lying on the surface: +Y out, long side along Z.</summary>
    public static void Window(MeshBuilder b, float len, float height, float proud, Surf frame = Surf.Dark)
    {
        float f = height * 0.16f;
        Vector3[] R(float hx, float hz, float y) => [new(-hx, y, -hz), new(-hx, y, hz), new(hx, y, hz), new(hx, y, -hz)];
        var o = R(height / 2 + f, len / 2 + f, -0.02f); var t = R(height / 2 + f * 0.6f, len / 2 + f * 0.6f, proud); var i = R(height / 2, len / 2, proud); var g = R(height / 2 * .96f, len / 2 * .98f, MathF.Max(proud * 0.45f, proud - .35f)); // never deeper than the plating it stands on
        for (int k = 0; k < 4; k++)
        {
            int j = (k + 1) % 4;
            b.Quad(frame, o[k], o[j], t[j], t[k]);
            b.Quad(frame, t[k], t[j], i[j], i[k]);
            b.Quad(frame, i[k], i[j], g[j], g[k]);
        }
        b.Quad(Surf.Window, g[0], g[1], g[2], g[3]);
    }

    public static void Dish(MeshBuilder b, float r)
    {
        b.Cylinder(Surf.Dark, Vector3.Zero, new(0, r * 0.7f, 0), r * 0.1f, 8);
        b.With(Matrix4x4.CreateRotationX(-0.7f) * Matrix4x4.CreateTranslation(0, r * 0.8f, 0), () =>
        {
            b.Lathe(i => i < 4 ? Surf.Metal : Surf.Hull, [new(0, 0), new(r * .4f, r * .05f), new(r * .75f, r * .2f), new(r, r * .42f), new(r * .97f, r * .44f), new(r * .73f, r * .25f), new(r * .38f, r * .1f), new(0, r * .05f)], 24);
            b.Cylinder(Surf.Metal, new(0, 0, r * .05f), new(0, 0, r * .55f), r * .03f, 6);
        });
    }

    public static void Mast(MeshBuilder b, float h)
    {
        b.Cylinder(Surf.Metal, Vector3.Zero, new(0, h, 0), h * 0.018f, 6);
        b.Block(Surf.Dark, Vector3.Zero, h * .12f, h * .1f, h * .12f, h * .02f);
        foreach (float t in new[] { .45f, .62f, .8f }) b.Beam(Surf.Metal, new(-h * .2f * (1.1f - t), h * t, 0), new(h * .2f * (1.1f - t), h * t, 0), h * .012f, h * .012f);
        b.Block(Surf.LightRed, new(0, h, 0), h * .03f, h * .03f, h * .03f);
    }

    public static void RcsBlock(MeshBuilder b, float s)
    {
        b.Block(Surf.Dark, Vector3.Zero, s, s * .5f, s, s * .12f);
        foreach (var d in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ })
        {
            var p = new Vector3(0, s * .28f, 0) + d * s * .48f;
            b.With(Shapes.Look(p + d * s * .3f, p), () => b.Lathe(i => i < 2 ? Surf.Metal : Surf.Dark,
                [new(s * .15f, 0), new(s * .17f, 0), new(s * .08f, s * .3f), new(s * .01f, s * .3f), new(s * .07f, s * .25f), new(s * .15f, 0)], 10));
        }
    }

    /// <summary>Open lattice girder between two points. Square section of side w.</summary>
    public static void Truss(MeshBuilder b, Vector3 from, Vector3 to, float w, float strut, Surf main = Surf.Dark, Surf brace = Surf.Metal)
    {
        float l = Vector3.Distance(from, to); int n = Math.Max(1, (int)MathF.Round(l / w)); float step = l / n, h = w / 2;
        Vector2[] c = [new(-h, h), new(h, h), new(h, -h), new(-h, -h)];
        b.With(Shapes.Look(from, to), () =>
        {
            foreach (var p in c) b.Beam(main, new(p, 0), new(p, l), strut * 1.5f, strut * 1.5f);
            for (int i = 0; i <= n; i++)
                for (int k = 0; k < 4; k++)
                {
                    var (p, q) = (c[k], c[(k + 1) % 4]);
                    b.Beam(main, new(p, i * step), new(q, i * step), strut, strut);
                    if (i < n) { bool z = (i + k) % 2 == 0; b.Beam(brace, new(z ? p : q, i * step), new(z ? q : p, (i + 1) * step), strut * .7f, strut * .7f); }
                }
        });
    }

    /// <summary>Standard corrugated container, centred, long side along Z.</summary>
    public static void Container(MeshBuilder b, Surf s, float w, float h, float l)
    {
        float back = w * .03f; // keeps the core's end faces off the corner posts
        b.Beam(Surf.Dark, new(0, 0, -l / 2 + back), new(0, 0, l / 2 - back), w * .95f, h * .95f, .03f);
        int n = Math.Max(4, (int)(l / (w * .22f)));
        for (int i = 0; i < n; i++)
        {
            float z = l * ((i + .5f) / n - .5f), d = l / n * .55f;
            b.Beam(s, new(0, 0, z - d / 2), new(0, 0, z + d / 2), w, h, .04f);
        }
        foreach (float z in new[] { -l / 2, l / 2 })
        {
            float t = w * .06f; float a = z < 0 ? z : z - t;
            foreach (float x in new[] { -1f, 1f }) b.Beam(Surf.Metal, new(x * (w / 2 - t / 2), 0, a), new(x * (w / 2 - t / 2), 0, a + t), t * 1.6f, h * 1.02f);
            b.Beam(s, new(0, 0, a + t * .3f), new(0, 0, a + t * .7f), w * .9f, h * .9f, .02f);
        }
    }

    // 3x5 stencil glyphs, row by row from the top.
    private static readonly Dictionary<char, string> Glyphs = new()
    {
        ['0'] = "111101101101111", ['1'] = "110010010010111", ['2'] = "111001111100111", ['3'] = "111001011001111", ['4'] = "101101111001001",
        ['5'] = "111100111001111", ['6'] = "111100111101111", ['7'] = "111001001010010", ['8'] = "111101111101111", ['9'] = "111101111001111",
        ['-'] = "000000111000000", ['G'] = "111100101101111", ['K'] = "101101110101101", ['L'] = "100100100100111", ['B'] = "110101110101110",
        ['V'] = "101101101101010", ['D'] = "110101101101110", ['H'] = "101101111101101", ['T'] = "111010010010010", ['A'] = "111101111101101",
    };

    /// <summary>Painted marking on a surface frame. Reads left to right for a viewer facing the surface, on either side of a mirrored ship.</summary>
    public static void Marking(MeshBuilder b, string text, float h, Surf surf = Surf.Decal)
    {
        float px = h / 5, w = text.Length * 4 * px - px;
        // Facing the +X side the bow is to the viewer's left; facing -X it is to the right. x is "down".
        float dir = b.IsMirrored ? -1 : 1;
        for (int c = 0; c < text.Length; c++)
        {
            if (!Glyphs.TryGetValue(text[c], out var g)) continue;
            for (int i = 0; i < 15; i++)
            {
                if (g[i] != '1') continue;
                float u = -w / 2 + (c * 4 + i % 3 + .5f) * px, v = (i / 3 - 2) * px;
                float z = -dir * u, e = px * .5f;
                b.Quad(surf, new(v - e, 0, z - e), new(v - e, 0, z + e), new(v + e, 0, z + e), new(v + e, 0, z - e));
            }
        }
    }
}
