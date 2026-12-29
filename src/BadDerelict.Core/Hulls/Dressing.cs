using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Hulls;

/// <summary>How a stretch of hull gets panelled. Weights are relative.</summary>
public sealed record Style
{
    /// <summary>Target panel length in metres.</summary>
    public float Panel = 4;
    public float Flat = 1, Plate = 3, Bay = 0.3f, Vent = 0.2f, Hatch = 0.2f;
    public float PlateHeight = 0.12f, Gap = 0.05f, BayDepth = 0.5f;
    /// <summary>Chance to divide a panel across the band.</summary>
    public float Split = 0.4f;
    public Surf Main = Surf.Hull, Alt = Surf.Dark;
    public float AltChance = 0.08f;
    /// <summary>Per-plate brightness variation.</summary>
    public float TintSpread = 0.07f;
    public Surf Louvre = Surf.Metal;
}

public static class Dressing
{
    /// <summary>Covers an area completely with panels in the given style.</summary>
    public static void Dress(this Hull hull, MeshBuilder b, Rng rng, Style st, int band, float z0, float z1, float s0 = 0, float s1 = 1)
    {
        var area = hull.Area(band, z0, z1, s0, s1);
        if (area.Length < 0.01f) return;
        // Panel seams follow the hull's own creases, so plates never fold over a bend.
        var cuts = new List<float>();
        var creases = hull.BreaksIn(area.Z0, area.Z1).Append(area.Z1).ToArray();
        bool faceted = creases.Length < 14;
        float a = area.Z0;
        foreach (float c in faceted ? creases : [area.Z1])
        {
            int n = Math.Max(1, (int)MathF.Round((c - a) / (st.Panel * rng.Range(0.8f, 1.25f))));
            var w = Enumerable.Range(0, n).Select(_ => rng.Range(0.6f, 1.5f)).ToArray();
            float sum = w.Sum(), z = a;
            for (int i = 0; i < n; i++) { z += (c - a) * w[i] / sum; cuts.Add(z); }
            a = c;
        }
        foreach (var strip in area.SplitZ([.. cuts]))
        {
            if (strip.Width > st.Panel * 0.7f && rng.Chance(st.Split))
                foreach (var c in strip.SplitS(rng.Pick(0.3f, 0.38f, 0.5f, 0.62f, 0.7f))) Panel(b, rng, st, c);
            else Panel(b, rng, st, strip);
        }
        b.Tint = 1;
    }

    private static void Panel(MeshBuilder b, Rng rng, Style st, Cell c)
    {
        b.Tint = 1 + rng.Range(-st.TintSpread, st.TintSpread);
        var main = rng.Chance(st.AltChance) ? st.Alt : st.Main;
        // Slivers and pinched ends stay plain: detail there only reads as noise.
        if (c.MinWidth < st.Gap * 8 || c.Length < st.Gap * 8) { c.Fill(b, main); return; }
        bool roomy = c.MinWidth > st.BayDepth * 2.5f && c.Length > st.BayDepth * 3;
        float bay = roomy ? st.Bay : 0, vent = roomy ? st.Vent : 0, hatch = roomy ? st.Hatch : 0;
        float r = rng.Next() * (st.Flat + st.Plate + bay + vent + hatch);
        if ((r -= st.Flat) < 0) c.Fill(b, main);
        else if ((r -= st.Plate) < 0) Plate(b, c, st, main);
        else if ((r -= bay) < 0) MachineBay(b, rng, c, st.BayDepth, st.Main);
        else if ((r -= vent) < 0) Vent(b, c, st.BayDepth * 0.6f, st.Main, st.Louvre);
        else Hatch(b, c, st);
    }

    public static void Plate(MeshBuilder b, Cell c, Style st, Surf surf)
    {
        var seam = c.Step(b, Surf.Dark, st.Gap, 0);
        seam.Step(b, surf, st.PlateHeight * 0.7f, st.PlateHeight).Fill(b, surf);
    }

    /// <summary>Recess packed with machinery; the dense counterpoint to calm plating.</summary>
    public static void MachineBay(MeshBuilder b, Rng rng, Cell c, float depth, Surf frame, float density = 1)
    {
        c.Hull.Occupy(c);
        var lip = c.Step(b, frame, depth * 0.25f, depth * 0.12f);
        var floor = lip.Step(b, Surf.Dark, depth * 0.18f, -depth * 1.12f);
        floor.Fill(b, Surf.Mech);
        float w = floor.MinWidth, l = floor.Length;
        int parts = Math.Clamp((int)(l / MathF.Max(w, 0.1f)), 1, 12);
        for (int i = 0; i < parts; i++)
            b.With(floor.Frame(0.5f, (i + 0.5f) / parts), () => Greebles.Patch(b, rng, w * 0.94f, l / parts * 0.94f, depth * 0.95f, density));
    }

    /// <summary>
    /// Exposed innards: continuous machinery with long conduits and specks of light, no plating at all.
    /// Meant to be half hidden behind armour, where the shadows do most of the work.
    /// </summary>
    public static void Guts(this Hull hull, MeshBuilder b, Rng rng, int band, float z0, float z1, float cell, float depth, float lights = .3f)
    {
        var area = hull.Area(band, z0, z1);
        if (area.Length < .1f) return;
        hull.Occupy(area);
        int rows = Math.Clamp((int)MathF.Round(area.Width / cell), 1, 6);
        foreach (var strip in area.SplitZ([.. hull.Breaks]))
        {
            int n = Math.Max(1, (int)MathF.Round(strip.Length / (cell * 1.35f)));
            foreach (var col in strip.SplitZ([.. Enumerable.Range(1, n).Select(i => strip.Z0 + strip.Length * i / n)]))
                foreach (var c in col.SplitS([.. Enumerable.Range(1, rows - 1).Select(i => (float)i / rows)]))
                {
                    b.Tint = rng.Range(.75f, 1.15f);
                    float w = c.MinWidth, l = c.Length;
                    if (w < cell * .2f) { c.Fill(b, Surf.Dark); continue; }
                    if (rng.Chance(.24f))
                    {
                        // A leftover armour tile keeps the texture from turning into uniform noise.
                        c.Step(b, Surf.Dark, w * .05f, 0).Step(b, Surf.Dark, depth * .2f, depth * rng.Range(.3f, .9f)).Fill(b, rng.Chance(.5f) ? Surf.Dark : Surf.Hull);
                        continue;
                    }
                    c.Fill(b, Surf.Mech);
                    b.With(c.Frame(.5f, .5f), () =>
                    {
                        Greebles.Patch(b, rng, w * .97f, l * .97f, depth * rng.Range(.7f, 1.5f), .55f, 3);
                        if (!rng.Chance(lights)) return;
                        int k = rng.Int(2, 6); float x = rng.Range(-.35f, .35f) * w, z = rng.Range(-.4f, 0) * l; b.Tint = 1;
                        for (int i = 0; i < k; i++) b.Block(Surf.Window, new(x, depth * .9f, z + i * cell * .17f), cell * .045f, .12f, cell * .085f);
                    });
                }
        }
        b.Tint = 1;
        for (int i = 0; i < rows + 1; i++)
        {
            float s = rng.Range(.06f, .94f), a = rng.Range(z0, z0 + (z1 - z0) * .5f), e = MathF.Min(z1, a + (z1 - z0) * rng.Range(.25f, .6f)), r = depth * rng.Range(.12f, .3f);
            var zs = hull.BreaksIn(a, e).Prepend(a).Append(e);
            b.Pipe(rng.Chance(.6f) ? Surf.Metal : Surf.Dark, zs.Select(z => area.Point(s, z, depth * 1.05f)).ToArray(), r, 6);
        }
    }

    /// <summary>Paints an arbitrary quad given in (s, z) surface coordinates, for stripes and chevrons.</summary>
    public static void Paint(this Hull hull, MeshBuilder b, Surf surf, int band, float lift, Vector2 p, Vector2 q, Vector2 r, Vector2 t)
    {
        // Slice along Z so long stripes follow the hull instead of cutting through it.
        const int n = 6;
        Vector3 P(Vector2 v) => hull.P(band, v.X, v.Y) + hull.Normal(band, v.X, v.Y) * lift;
        for (int i = 0; i < n; i++)
        {
            float a = (float)i / n, c = (i + 1f) / n;
            var quad = new[] { P(Vector2.Lerp(p, q, a)), P(Vector2.Lerp(p, q, c)), P(Vector2.Lerp(t, r, c)), P(Vector2.Lerp(t, r, a)) };
            bool ok = Vector3.Dot(Vector3.Cross(quad[1] - quad[0], quad[2] - quad[0]), hull.Normal(band, p.X, p.Y)) > 0;
            if (ok) b.Quad(surf, quad[0], quad[1], quad[2], quad[3]); else b.Quad(surf, quad[3], quad[2], quad[1], quad[0]);
        }
    }

    public static void Vent(MeshBuilder b, Cell c, float depth, Surf frame, Surf louvre = Surf.Metal)
    {
        c.Hull.Occupy(c);
        var lip = c.Step(b, frame, depth * 0.4f, depth * 0.15f);
        var floor = lip.Step(b, Surf.Dark, 0.01f, -depth);
        floor.Fill(b, Surf.Dark);
        float w = floor.MinWidth, l = floor.Length;
        int n = Math.Clamp((int)(l / (depth * 0.9f)), 2, 24);
        for (int i = 0; i < n; i++)
            b.With(floor.Frame(0.5f, (i + 0.5f) / n), () =>
                b.With(Matrix4x4.CreateRotationX(0.6f), () => b.Block(louvre, new(0, 0, 0), w * 0.98f, depth * 0.95f, l / n * 0.18f)));
    }

    private static void Hatch(MeshBuilder b, Cell c, Style st)
    {
        c.Hull.Occupy(c);
        Plate(b, c, st, st.Main);
        float size = MathF.Min(MathF.Min(c.MinWidth, c.Length) * 0.6f, st.Panel * 0.5f);
        b.With(c.Hull.FrameAt(c.Band, c.Sm, c.Zm, c.H + st.PlateHeight), () =>
        {
            b.Block(Surf.Dark, Vector3.Zero, size, st.PlateHeight * 0.8f, size * 0.9f, st.PlateHeight * 0.5f);
            b.Block(st.Main, new(0, st.PlateHeight * 0.8f, 0), size * 0.8f, st.PlateHeight * 0.5f, size * 0.7f, st.PlateHeight * 0.4f);
            b.Block(Surf.Metal, new(0, st.PlateHeight, size * 0.2f), size * 0.4f, st.PlateHeight * 0.8f, size * 0.07f);
        });
    }
}
