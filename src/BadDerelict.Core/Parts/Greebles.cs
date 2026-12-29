using System.Numerics;
using BadDerelict.Core.Geometry;

namespace BadDerelict.Core.Parts;

public static class Greebles
{
    /// <summary>Fills a w×l patch (on y=0) with fitted machinery by recursive splitting, up to height h.</summary>
    public static void Patch(MeshBuilder b, Rng rng, float w, float l, float h, float density = 1, int maxDepth = 5)
    {
        float tint = b.Tint;
        Split(0, 0, w, l, 0);
        if (density > 0.6f) Pipes();
        b.Tint = tint;

        void Split(float x, float z, float sw, float sl, int depth)
        {
            float big = MathF.Max(sw, sl), min = MathF.Min(w, l) * 0.16f;
            if (depth < maxDepth && big > min * 2 && (depth < 2 || rng.Chance(0.62f)))
            {
                float f = rng.Range(0.3f, 0.7f);
                if (sw > sl) { Split(x - sw / 2 * (1 - f), z, sw * f, sl, depth + 1); Split(x + sw / 2 * f, z, sw * (1 - f), sl, depth + 1); }
                else { Split(x, z - sl / 2 * (1 - f), sw, sl * f, depth + 1); Split(x, z + sl / 2 * f, sw, sl * (1 - f), depth + 1); }
                return;
            }
            Item(x, z, sw * 0.86f, sl * 0.86f);
        }

        void Item(float x, float z, float sw, float sl)
        {
            if (!rng.Chance(density * 0.9f)) return;
            b.Tint = rng.Range(0.7f, 1.35f);
            float ih = h * rng.Range(0.18f, 0.75f), c = MathF.Min(sw, sl) * 0.1f, m = MathF.Min(sw, sl);
            switch (rng.Int(0, 6))
            {
                case 0 or 1 or 2:
                    b.Block(rng.Pick(Surf.Mech, Surf.Mech, Surf.Metal, Surf.Dark), new(x, 0, z), sw, ih, sl, c);
                    if (rng.Chance(0.5f)) b.Block(Surf.Metal, new(x, ih, z), sw * 0.5f, h * 0.12f, sl * 0.6f, c * 0.5f);
                    break;
                case 3: // lying cylinder on saddles
                    float r = MathF.Min(m * 0.5f, h * 0.35f);
                    var axis = sl > sw ? new Vector3(0, 0, sl / 2) : new Vector3(sw / 2, 0, 0);
                    var o = new Vector3(x, r, z);
                    b.Cylinder(Surf.Metal, o - axis, o + axis, r, 10);
                    b.Block(Surf.Dark, new(x, 0, z), sl > sw ? r * 1.6f : sw * 0.5f, r * 0.8f, sl > sw ? sl * 0.5f : r * 1.6f);
                    break;
                case 4: // finned heatsink
                    int n = Math.Clamp((int)(sl / (h * 0.16f)), 3, 8);
                    b.Block(Surf.Dark, new(x, 0, z), sw, ih * 0.3f, sl);
                    for (int i = 0; i < n; i++) b.Block(Surf.Metal, new(x, ih * 0.3f, z + sl * ((i + 0.5f) / n - 0.5f)), sw * 0.92f, ih * 0.7f, sl / n * 0.35f);
                    break;
                case 5: // round housing
                    b.Cylinder(Surf.Mech, new(x, 0, z), new(x, ih, z), m * 0.48f, 12, 0.2f);
                    b.Cylinder(Surf.Metal, new(x, ih, z), new(x, ih + h * 0.1f, z), m * 0.24f, 10, 0.2f);
                    break;
                default: // stepped box
                    b.Block(Surf.Mech, new(x, 0, z), sw, ih * 0.5f, sl, c);
                    b.Block(Surf.Metal, new(x + sw * 0.1f, ih * 0.5f, z - sl * 0.08f), sw * 0.7f, ih * 0.5f, sl * 0.7f, c);
                    break;
            }
        }

        void Pipes()
        {
            float r = MathF.Min(MathF.Min(w, l) * 0.035f, h * 0.12f);
            int n = rng.Int(1, 3);
            float x0 = rng.Range(-0.35f, 0.2f) * w, y = h * 0.8f, jog = rng.Range(-0.2f, 0.2f) * w, zj = rng.Range(-0.2f, 0.2f) * l;
            b.Tint = 1.15f;
            for (int i = 0; i < n; i++)
            {
                float x = x0 + i * r * 3, d = MathF.Abs(jog) * 0.7f;
                b.Pipe(Surf.Metal, [new(x, y, -l / 2), new(x, y, zj - d), new(x + jog, y, zj + d), new(x + jog, y, l / 2)], r);
            }
        }
    }
}
