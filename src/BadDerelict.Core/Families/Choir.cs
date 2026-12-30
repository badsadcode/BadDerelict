using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

/// <summary>
/// The Luminal Choir: grown, not built. Long curves, overlapping carapace, light leaking from
/// the seams, and parts that hold formation without touching.
/// </summary>
public sealed partial class Choir : Family
{
    public override string Key => "choir";
    public override string Name => "The Luminal Choir";

    private static Palette Paint(Rng r)
    {
        var (hull, accent, glow) = r.Pick(
            (0xCFC6B8u, 0x2A2350u, new Vector3(.10f, .85f, .75f)), (0xC9CCD2u, 0x103A40u, new Vector3(.62f, .22f, 1f)),
            (0x4B4560u, 0xBFB4A2u, new Vector3(1f, .42f, .12f)), (0xD3C2B4u, 0x4A1428u, new Vector3(1f, .22f, .38f)));
        return new(new(Palette.Hex(hull), .12f, .32f, TexSet.Shell), new(Palette.Hex(accent), .55f, .28f, TexSet.Shell),
            new(new(.022f, .02f, .03f), .4f, .3f, TexSet.Shell), glow, glow * 2.2f + new Vector3(.25f), 8);
    }

    public override ShipModel Build(ShipClass cls, ulong seed)
    {
        if (cls is ShipClass.Dropship or ShipClass.Vehicle) return Build(new ShipRecipe(Key, cls, seed));
        var rng = new Rng(seed).Fork(Key + cls); var paint = Paint(new Rng(seed).Fork(Key + "paint")) /* per fleet, not per ship */;
        return cls switch { ShipClass.Fighter => Seraph(seed, rng, paint), ShipClass.Freighter => Bearer(seed, rng, paint), _ => Cathedral(seed, rng, paint) };
    }

    private const int Ribs = 13;

    /// <summary>Smooth body; widths and heights are curves over normalised length.</summary>
    private static Hull Body(float z0, float z1, Curve w, Curve top, Curve bottom, Curve centre, float exponent = 2.1f, int steps = 44) =>
        new(z0, z1, Enumerable.Range(0, steps + 1).Select(i => z0 + (z1 - z0) * i / steps), z =>
        {
            float t = (z - z0) / (z1 - z0);
            return Enumerable.Range(0, Ribs).Select(i =>
            {
                float a = MathF.PI * i / (Ribs - 1), s = MathF.Pow(MathF.Max(0, MathF.Sin(a)), 2 / exponent), c = MathF.Cos(a);
                return new Vector2(w.At(t) * s, centre.At(t) + (c > 0 ? top.At(t) : bottom.At(t)) * MathF.Sign(c) * MathF.Pow(MathF.Abs(c), 2 / exponent));
            }).ToArray();
        });

    /// <summary>Skin of long scales with luminous seams on the chosen ribs.</summary>
    private static void Skin(MeshBuilder b, Hull h, Rng rng, float scale, int[] seams, int[] accents)
    {
        b.SmoothDegrees = 32;
        var st = new Style { Panel = scale * 9, Plate = 5, Flat = .4f, Bay = 0, Vent = 0, Hatch = 0, Split = 0, Gap = scale * .07f, PlateHeight = scale * .16f, AltChance = 0, TintSpread = .035f };
        ulong seed = rng.NextU64();
        b.Both(() =>
        {
            var r = new Rng(seed);
            for (int i = 0; i < Ribs - 1; i++)
            {
                if (!seams.Contains(i)) { h.Dress(b, r, accents.Contains(i) ? st with { Main = Surf.Accent } : st, i, h.Z0, h.Z1); continue; }
                float a = float.Lerp(h.Z0, h.Z1, .08f), e = float.Lerp(h.Z0, h.Z1, .86f);
                h.Area(i, h.Z0, a).Fill(b, Surf.Dark); h.Area(i, e, h.Z1).Fill(b, Surf.Dark);
                h.Area(i, a, e).Step(b, Surf.Dark, scale * .22f, -scale * .12f).Fill(b, Surf.GlowSoft);
            }
        });
        h.Cap(b, false, Surf.Dark, Surf.Dark, (.2f, 0)); h.Cap(b, true, Surf.Dark, Surf.Dark, (.2f, 0));
        b.SmoothDegrees = 28;
    }

    /// <summary>Curved limb made of overlapping segments, each flaring over the next, with a light line along its inner face.</summary>
    private static void Limb(MeshBuilder b, Func<float, Vector3> path, Func<float, Vector2> size, Func<float, Vector3> up, int segments, float inner, Surf main = Surf.Hull)
    {
        b.SmoothDegrees = 38;
        for (int i = 0; i < segments; i++)
        {
            float a = (float)i / segments, e = MathF.Min(1, (i + 1.12f) / segments); int k = i;
            b.Tint = 1 + .05f * MathF.Sin(i * 2.4f);
            b.Sweep(_ => k >= segments * .72f ? Surf.Accent : main, t => path(a + (e - a) * t), t => size(a + (e - a) * t) * (1.13f - .2f * t), t => up(a + (e - a) * t), 6, 16, 1.7f);
        }
        b.Tint = 1;
        if (inner != 0)
        {
            // Offset toward the concave side; sign picks which.
            Vector3 Side(float t) { const float d = .01f; var f = Vector3.Normalize(path(MathF.Min(1, t + d)) - path(MathF.Max(0, t - d))); return Vector3.Normalize(Vector3.Cross(up(t), f)); }
            b.Sweep(_ => Surf.GlowSoft, t => { float q = .1f + .74f * t; return path(q) + Side(q) * size(q).X * 1.0f * inner; }, t => size(.1f + .74f * t) * .17f, t => up(.1f + .74f * t), segments * 4, 8);
        }
        b.SmoothDegrees = 28;
    }

    private static void Egg(MeshBuilder b, Vector3 c, float r, float len, Surf s, int segs = 24)
    {
        b.SmoothDegrees = 50;
        b.At(c, () => b.Lathe(s, Enumerable.Range(0, 15).Select(i => { float a = MathF.PI * i / 14; return new Vector2(r * MathF.Sin(a) * (1 + .12f * MathF.Cos(a)), -len * MathF.Cos(a)); }).ToArray(), segs));
        b.SmoothDegrees = 28;
    }

    /// <summary>Drive: a naked star held in a cage of thorns, exhausting to -Z.</summary>
    private static void Star(ShipModel ship, Vector3 c, float r, int thorns)
    {
        var b = ship.Mesh; Egg(b, c, r * .5f, r * .5f, Surf.Glow);
        for (int i = 0; i < thorns; i++)
            b.With(Matrix4x4.CreateRotationZ(MathF.Tau * (i + .5f) / thorns) * Matrix4x4.CreateTranslation(c), () =>
                b.Sweep(_ => Surf.Accent, t => Shapes.Bezier(V(0, r * .5f, r * 1.7f), V(0, r * 1.5f, r * 1.1f), V(0, r * 1.45f, -r * .6f), V(0, r * .55f, -r * 2.0f), t),
                    t => new Vector2(.2f, .09f) * r * MathF.Pow(MathF.Max(.01f, MathF.Sin(MathF.PI * (.12f + .87f * t))), .8f), _ => Vector3.UnitY, 16, 10));
        ship.Socket("engine", c - Vector3.UnitZ * r, -Vector3.UnitZ, r);
    }

    // One big idea: a crescent. Two horns sweep forward to almost touch in front of a small seed-shaped body.
    private ShipModel Seraph(ulong seed, Rng rng, Palette paint)
    {
        var ship = new ShipModel(new(Key, ShipClass.Fighter, seed), "Third Verse", paint, 4); var b = ship.Mesh;
        float reach = rng.Range(7.6f, 9.6f), spread = rng.Range(7.4f, 9.4f), lift = rng.Range(-.8f, 1.6f), tipX = rng.Range(1.3f, 2.4f);
        var body = Body(-4.6f, 4.6f, new(true, (0, .25f), (.3f, 1.35f), (.6f, 1.2f), (1, .06f)), new(true, (0, .2f), (.35f, 1.25f), (.65f, .85f), (1, .04f)), new(true, (0, .2f), (.35f, .75f), (.7f, .55f), (1, .04f)), new(true, (0, .1f), (.5f, 0), (1, -.35f)));
        Skin(b, body, rng.Fork("skin"), .22f, [5], [6, 7, 11]);
        // Canopy grows out of the back like an eye
        b.With(Matrix4x4.CreateRotationX(.2f) * Matrix4x4.CreateTranslation(0, .72f, 1.1f), () => { Egg(b, V(0, 0, 0), .62f, 1.75f, Surf.Glass); });
        b.Sweep(_ => Surf.Accent, t => { float a = MathF.PI * (1.0f * t); return V(.72f * MathF.Cos(a), .72f + .72f * MathF.Sin(a), .55f - .5f * MathF.Sin(a)); }, t => new(.1f, .05f), _ => Vector3.UnitZ, 20, 8);

        Func<float, Vector2> horn = t => new Vector2(.62f, .17f) * MathF.Pow(MathF.Max(.02f, MathF.Sin(MathF.PI * (.16f + .835f * t))), .9f);
        b.Both(() =>
        {
            Limb(b, t => Shapes.Bezier(V(.7f, .25f, -2.0f), V(spread, lift * .6f + .4f, -5.6f), V(spread * .98f, lift, reach * .45f), V(tipX, -.25f, reach), t), horn, _ => Vector3.UnitY, 11, -1);
            Limb(b, t => Shapes.Bezier(V(.6f, -.2f, -2.2f), V(4.2f, -2.2f, -4.4f), V(4.4f, -2.6f, 0), V(2.4f, -1.9f, 3.4f), t), t => horn(t) * .62f, _ => Vector3.Normalize(V(.5f, 1, 0)), 8, 0, Surf.Accent);
            // Unattached feathers trailing the horns
            for (int i = 0; i < 4; i++)
            {
                float x = 3.3f + i * 1.0f, z = -4.2f + i * i * .12f;
                b.Sweep(_ => Surf.Hull, t => V(x + t * (.5f + i * .12f), .45f + lift * .12f * i + t * t * .5f, z - t * (3.4f - i * .55f)), t => new Vector2(.3f, .045f) * MathF.Pow(MathF.Max(.02f, MathF.Sin(MathF.PI * (.1f + .88f * t))), .7f), _ => Vector3.UnitY, 14, 10);
            }
            ship.Socket("weapon", V(tipX, -.25f, reach), Vector3.UnitZ, .3f);
        });
        b.Sweep(_ => Surf.Accent, t => V(0, .9f + 2.3f * t * t + .3f * t, -1.2f - 5.4f * t), t => new Vector2(.09f, .75f) * MathF.Pow(MathF.Max(.02f, 1 - t), .7f), _ => Vector3.UnitY, 18, 12);
        Star(ship, V(0, .1f, -5.5f), .85f, 5);
        ship.Socket("cockpit", V(0, .8f, 1.2f), Vector3.UnitZ, 1);
        return ship;
    }

    // One big idea: a mother animal. An arched spine carries its cargo as glowing eggs, cradled in ribs.
    private ShipModel Bearer(ulong seed, Rng rng, Palette paint)
    {
        var ship = new ShipModel(new(Key, ShipClass.Freighter, seed), "Long Exhale", paint, 13); var b = ship.Mesh;
        float arch = rng.Range(17f, 25f); int eggs = rng.Int(4, 6);
        Vector3 Spine(float t) => Shapes.Bezier(V(0, 3, 40), V(0, arch * 1.1f, 20), V(0, arch * 1.05f, -30), V(0, 4, -62), t);
        Limb(b, Spine, t => new Vector2(4.6f, 3.0f) * (.55f + .55f * MathF.Sin(MathF.PI * MathF.Min(1, .15f + t * .8f))), _ => Vector3.UnitZ * .001f + Vector3.UnitY, 17, 0);
        // Dorsal thorns, one per vertebra
        for (int i = 2; i < 16; i++)
        {
            float t = i / 17f, h = 6.5f * MathF.Sin(MathF.PI * t) + 1.5f; var p = Spine(t);
            b.Sweep(_ => Surf.Accent, u => p + V(0, 1.6f + h * u, -h * .9f * u * u), u => new Vector2(.32f, 1.25f) * MathF.Max(.03f, 1 - u), _ => Vector3.UnitZ, 10, 10);
        }

        var head = Body(24, 66, new(true, (0, 2.5f), (.3f, 9.8f), (.62f, 7.2f), (1, .3f)), new(true, (0, 2), (.3f, 6.2f), (.65f, 4), (1, .2f)), new(true, (0, 2), (.35f, 4.4f), (.7f, 2.6f), (1, .2f)), new(true, (0, 3), (.4f, 1), (1, -3.5f)));
        Skin(b, head, rng.Fork("head"), 1.15f, [6], [7, 8, 11, 0]);
        ship.ReserveDecks(head, -1.8f, 7, 26, 58, 1, 2.4f); ship.WindowRows(head, rng.Fork("w"), .3f, 27, 55, .9f, .9f, .75f, pitch: 2.1f);
        b.Both(() =>
        {
            // Mandibles and swept gill fins
            Limb(b, t => Shapes.Bezier(V(6.5f, -1, 46), V(13, -3, 52), V(9, -5, 68), V(2.2f, -5, 78), t), t => new Vector2(1.5f, .6f) * MathF.Pow(MathF.Max(.02f, MathF.Sin(MathF.PI * (.2f + .79f * t))), .9f), _ => Vector3.UnitY, 9, -1);
            for (int i = 0; i < 3; i++) { float k = i; b.Sweep(_ => Surf.Accent, t => V(8.6f - k * .8f + 12 * t, 2 + k * 1.6f + (3 + 2 * k) * t * t, 38 - k * 4.5f - 17 * t * t), t => new Vector2(2.4f, .28f) * MathF.Pow(MathF.Max(.02f, 1 - t), .6f), _ => Vector3.UnitY, 16, 12); }
        });

        for (int i = 0; i < eggs; i++)
        {
            float t = .27f + .56f * i / (eggs - 1), k = MathF.Sin(MathF.PI * (.22f + .6f * i / (eggs - 1))); var s = Spine(t); float r = 6.6f * (.55f + .5f * k); var c = s + V(0, -r - 3.6f, 0);
            float half = MathF.Min(r * 1.12f, 34f / eggs);
            Egg(b, c, r * .84f, half * .86f, Surf.GlowSoft, 28);
            // Shell plates over the light: meridian bands with gaps between
            for (int m = 0; m < 8; m++)
                b.With(Matrix4x4.CreateRotationZ(MathF.Tau * m / 8) * Matrix4x4.CreateTranslation(c), () =>
                    b.Sweep(u => u is < .16f or > .84f ? Surf.Accent : Surf.Hull, u => { float a = MathF.PI * (.05f + .9f * u); return V(0, r * .88f * MathF.Sin(a), half * .93f * MathF.Cos(a)); },
                        u => new Vector2(r * .30f, r * .05f) * MathF.Pow(MathF.Max(.05f, MathF.Sin(MathF.PI * (.05f + .9f * u))), .9f), u => { float a = MathF.PI * (.05f + .9f * u); return V(0, MathF.Sin(a) + .001f, MathF.Cos(a)); }, 18, 10));
            b.Both(() => Limb(b, u => { float a = MathF.PI * (.04f + .8f * u); return c + V((r + 1.5f) * MathF.Sin(a) * 1.08f, (r + 2.2f) * MathF.Cos(a), -half * .55f * MathF.Sin(a * .5f)); },
                u => new Vector2(1.05f, .55f) * MathF.Max(.06f, 1 - u * .95f), _ => Vector3.UnitZ, 7, 0));
            ship.Socket("cargo", c, -Vector3.UnitY, r);
        }
        // Tail fan
        for (int i = 0; i < 5; i++)
        {
            float a = (i - 2) * .62f;
            b.With(Matrix4x4.CreateRotationZ(-a) * Matrix4x4.CreateTranslation(0, 5, -58), () => Limb(b, t => Shapes.Bezier(V(0, 1, 6), V(0, 9, 0), V(0, 21, -10), V(0, 17 + (i % 2) * 5, -38), t), t => new Vector2(2.6f, .5f) * MathF.Pow(MathF.Max(.02f, MathF.Sin(MathF.PI * (.2f + .79f * t))), .8f), _ => Vector3.UnitY, 8, 0));
        }
        Star(ship, V(0, 4, -68), 5.2f, 7);
        return ship;
    }

    // One big idea: a needle through a broken ring. The ring floats; nobody has explained how.
    private ShipModel Cathedral(ulong seed, Rng rng, Palette paint)
    {
        var ship = new ShipModel(new(Key, ShipClass.Warship, seed), "Requiem, Slightly Flat", paint, 36); var b = ship.Mesh;
        float R = rng.Range(74, 92), rz = rng.Range(-30, 5), lean = rng.Range(.18f, .42f), gap = rng.Range(.10f, .17f);
        var body = Body(-130, 215, new(true, (0, 5), (.25f, 25), (.45f, 19), (.7f, 8), (1, .5f)), new(true, (0, 5), (.28f, 27), (.5f, 15), (.75f, 6), (1, .4f)), new(true, (0, 4), (.25f, 19), (.5f, 14), (.75f, 6), (1, .4f)), new(true, (0, 4), (.35f, 0), (1, -6)), 1.9f, 60);
        Skin(b, body, rng.Fork("skin"), 3.2f, [3, 7], [4, 5, 6, 11]);
        ship.ReserveDecks(body, -14, 22, -110, 90, 3); ship.WindowRows(body, rng.Fork("w"), .8f, -100, 90, 1.6f, 1.6f, .4f, pitch: 4.2f);

        // The ring, broken at the crown, in two mirrored arcs whose tips curl forward
        b.With(Matrix4x4.CreateRotationX(-lean) * Matrix4x4.CreateTranslation(0, 2, rz), () => b.Both(() =>
        {
            Limb(b, t => { float a = MathF.PI * (1 - (1 - gap) * t); float curl = MathF.Pow(t, 6) * 46; return V(R * MathF.Sin(a), R * MathF.Cos(a) * 1.08f, curl); },
                t => new Vector2(12.5f, 5.2f) * MathF.Pow(MathF.Max(.03f, MathF.Sin(MathF.PI * (.42f + .575f * t))), .75f), t => V(.0001f, 0, 1), 22, 1);
            // Lances standing off the rim, free-floating
            for (int i = 0; i < 6; i++)
            {
                float a = MathF.PI * (.26f + .105f * i); var d = V(MathF.Sin(a), MathF.Cos(a), 0); float l = 34 - MathF.Abs(i - 2.5f) * 5; var p = d * (R + 17);
                b.Sweep(t => t is > .44f and < .5f ? Surf.GlowSoft : Surf.Accent, t => p + V(0, 0, -l + l * 2.6f * t), t => new Vector2(1.9f, 1.9f) * MathF.Pow(MathF.Max(.02f, MathF.Sin(MathF.PI * MathF.Pow(.01f + .98f * t, .7f))), 1.1f), _ => Vector3.UnitY, 24, 10);
                ship.Socket("weapon", p + V(0, 0, l * 1.6f), Vector3.UnitZ, 3);
            }
        }));
        // Flying buttresses from needle toward the ring; they stop short on purpose
        b.Both(() => { foreach (float s in new[] { 1f, -1f }) Limb(b, t => Shapes.Bezier(V(16, 8 * s, -70), V(38, 20 * s, -92), V(56, 32 * s, -70), V(R * .72f, R * .40f * s, rz - 4), t), t => new Vector2(5.5f, 2.3f) * MathF.Max(.05f, 1.05f - t), _ => Vector3.Normalize(V(-.45f * s, 1, 0)), 10, 0); });
        // Crown spires
        for (int i = 0; i < 5; i++)
        {
            float z = -78 + i * 19, h = 52 - MathF.Abs(i - 1) * 9; float y = body.Section(z)[0].Y - 3;
            b.Sweep(t => t > .82f ? Surf.GlowSoft : i % 2 == 0 ? Surf.Hull : Surf.Accent, t => V(0, y + h * t, z - 15 * t * t), t => new Vector2(1.9f, 8f - i * .6f) * MathF.Pow(MathF.Max(.02f, 1 - t), .8f), _ => Vector3.UnitZ, 20, 14);
        }
        // Stern petals around the captive star
        for (int i = 0; i < 7; i++)
            b.With(Matrix4x4.CreateRotationZ(MathF.Tau * (i + .5f) / 7) * Matrix4x4.CreateTranslation(0, 4, -122), () =>
                Limb(b, t => Shapes.Bezier(V(0, 5, 24), V(0, 40, 8), V(0, 42, -48), V(0, 20, -96), t), t => new Vector2(10.5f, 1.7f) * MathF.Pow(MathF.Max(.02f, MathF.Sin(MathF.PI * (.14f + .855f * t))), .8f), _ => Vector3.UnitY, 11, 0));
        Star(ship, V(0, 4, -152), 15, 8);
        // Voice: the spinal weapon is just the point of the needle and some bad intentions
        ship.Socket("spinal_weapon", V(0, -6, 215), Vector3.UnitZ, 5);
        return ship;
    }
}
