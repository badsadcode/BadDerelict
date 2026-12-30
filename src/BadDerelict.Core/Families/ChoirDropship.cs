using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;

namespace BadDerelict.Core.Families;

/// <summary>A small animal that carries people in its belly and does not seem to mind. Limbs instead of wings, captive stars instead of engines.</summary>
public sealed partial class Choir
{
    protected override ShipModel Dropship(ShipRecipe r) => new Fledgling(r).Build();

    private sealed class Fledgling(ShipRecipe recipe) : DropshipYard(recipe, Paint(new Rng(recipe.Seed).Fork("choirpaint")).WithWalls(0xC2BBAF, 0x35303F, 0x463A66), Christened)
    {
        private static readonly string[] Christened = ["Grace Note", "Pickup Bar", "Short Reprise", "Humming Along", "Small Print Psalm", "Offbeat", "Eight Part Harmony", "Breath Mark", "Little Cadenza", "Hush Now", "Fermata", "Light Applause", "Duet for Nine", "Passing Tone", "Carried Tune", "Quick Encore"];

        protected override void Shape()
        {
            string limbs = Choose("limbs", "mantle", "arms", "petals", "horns"), heart = Choose("heart", "twins", "brood", "lanterns", "cradle"), crown = Choose("crown", "crest", "antlers", "veil", "beads"), feet = Choose("feet", "toes", "roots", "keel");
            var r = rng.Fork("proportions"); float w = r.Range(2.52f, 2.7f), roof = r.Range(3.78f, 3.86f), end = r.Range(6.0f, 6.4f), dip = r.Range(.75f, 1.15f); var p = Plan(r, roof); const float mid = 2.12f, low = .56f; float gt = p.GlassTop.X, zb = p.GlassFoot.X, yb = p.GlassFoot.Y;
            float T(float z) => (z - Tail) / (end - Tail);
            var body = Grown(Tail, end, new(true, (0, w * .93f), (.35f, w), (T(gt), w * .96f), (T(zb), w * .8f), (T(zb) * .4f + .6f, w * .5f), (1, .12f)), new(false, (0, roof - mid - .1f), (.12f, roof - mid), (T(gt), roof - mid), (T(zb), yb - 1.2f), (1, .06f)), new(false, (0, mid - low - .12f), (.12f, mid - low), (T(gt), mid - low), (T(zb), .56f), (1, .06f)), new(false, (0, mid), (T(gt), mid), (T(zb), 1.2f), (1, dip)), 5);
            Scales(body, "body", .17f, [8], [2, 3, 9]); GlassFrame(p, Surf.Accent, .13f, .12f); TailSides(w * .9f, 2.05f, 1.3f, Surf.GlowSoft);

            Limbs(limbs, r, w); Heart(heart, r, w); Crown(crown, r, w, roof); Feet(feet, w);
            b.Both(() => Orb(V(w * .62f, 1.12f, zb - .1f), .13f, .13f, Surf.LightWhite));
            ship.NavLights(body.P(5, .5f, 3.9f), .1f); Rooms(p, body, V(1, .86f, .74f));
        }

        /// <summary>Like <see cref="Body"/>, with creases exactly where the curves have theirs.</summary>
        private Hull Grown(float z0, float z1, Curve w, Curve top, Curve bottom, Curve centre, float n)
        {
            int steps = Detail switch { 0 => 26, 1 => 12, _ => 6 }; var at = top.Times.Concat(w.Times).Concat(Enumerable.Range(0, steps + 1).Select(i => (float)i / steps)).Order().ToList(); for (int i = at.Count - 1; i > 0; i--) if (at[i] - at[i - 1] < .012f) at.RemoveAt(top.Times.Contains(at[i]) ? i - 1 : i);
            return new(z0, z1, at.Select(t => z0 + (z1 - z0) * t), z =>
            {
                float t = (z - z0) / (z1 - z0); return Enumerable.Range(0, Ribs).Select(i => { float a = MathF.PI * i / (Ribs - 1), s = MathF.Pow(MathF.Max(0, MathF.Sin(a)), 2 / n), c = MathF.Cos(a); return new Vector2(w.At(t) * s, centre.At(t) + (c > 0 ? top.At(t) : bottom.At(t)) * MathF.Sign(c) * MathF.Pow(MathF.Abs(c), 2 / n)); }).ToArray();
            });
        }

        private void Scales(Hull h, string id, float scale, int[] seams, int[] accents)
        {
            if (Fine) { Skin(b, h, rng.Fork(id), scale, seams, accents); return; }
            b.SmoothDegrees = 60; b.Both(() => { for (int i = 0; i < Ribs - 1; i++) h.Area(i, h.Z0, h.Z1).Fill(b, seams.Contains(i) ? Surf.GlowSoft : accents.Contains(i) ? Surf.Accent : Surf.Hull); }); foreach (bool bow in new[] { false, true }) h.Cap(b, bow, Surf.Dark, Surf.Dark, (.2f, 0)); b.SmoothDegrees = 28;
        }
        private void Arm(Func<float, Vector3> path, Func<float, Vector2> size, Vector3 up, int segments, float inner = 0, Surf main = Surf.Hull)
        {
            if (Fine) { Limb(b, path, size, _ => up, segments, inner, main); return; }
            b.SmoothDegrees = 60; b.Sweep(t => t > .72f ? Surf.Accent : main, path, size, _ => up, Detail == 1 ? 9 : 4, Detail == 1 ? 7 : 4, 1.7f); b.SmoothDegrees = 28;
        }
        private void Thorn(Surf s, Func<float, Vector3> path, Func<float, Vector2> size, Vector3 up, int steps = 14) => b.Sweep(_ => s, path, size, _ => up, Fine ? steps : Detail == 1 ? 6 : 3, Fine ? 10 : Detail == 1 ? 6 : 4);
        private static float Swell(float t, float from = .2f) => MathF.Pow(MathF.Max(.02f, MathF.Sin(MathF.PI * (from + (.99f - from) * t))), .85f);
        private void Orb(Vector3 c, float r, float len, Surf s) { b.SmoothDegrees = 50; int n = Fine ? 12 : Detail == 1 ? 7 : 4; b.At(c, () => b.Lathe(s, Enumerable.Range(0, n + 1).Select(i => { float a = MathF.PI * i / n; return new Vector2(r * MathF.Sin(a), -len * MathF.Cos(a)); }).ToArray(), Sides(22))); b.SmoothDegrees = 28; }
        private void Sun(Vector3 c, float r, int thorns = 5)
        {
            if (Fine) { Star(ship, c, r, thorns); return; }
            Orb(c, r * .5f, r * .5f, Surf.Glow); for (int i = 0; i < thorns; i++) b.With(Matrix4x4.CreateRotationZ(MathF.Tau * (i + .5f) / thorns) * Matrix4x4.CreateTranslation(c), () => Thorn(Surf.Accent, t => Shapes.Bezier(V(0, r * .5f, r * 1.7f), V(0, r * 1.5f, r * 1.1f), V(0, r * 1.45f, -r * .6f), V(0, r * .55f, -r * 2), t), t => new Vector2(.2f, .09f) * r * Swell(t, .12f), Vector3.UnitY));
            ship.Socket("engine", c - Vector3.UnitZ * r, -Vector3.UnitZ, r);
        }

        private void Limbs(string kind, Rng r, float w)
        {
            float tip = r.Range(3.9f, 4.12f); switch (kind)
            {
                case "mantle": // one broad ray's wing, curling at the edge
                {
                    float z1 = r.Range(.8f, 2.6f), lift = r.Range(-.8f, .9f); b.Both(() => { Thorn(Surf.Hull, t => V(w - .5f + (tip - w + .5f) * t, 2.1f + lift * t * t, z1 - 2.2f - 2.0f * t * t), t => new Vector2(2.5f, .2f) * MathF.Pow(MathF.Max(.06f, 1 - t * .93f), .7f), Vector3.UnitY, 18); Arm(t => V(w - .3f + (tip - w + .2f) * MathF.Sin(t * MathF.PI / 2), 2.12f + lift * t * t, z1 + .3f - 5.2f * t * t), t => new Vector2(.3f, .2f) * Swell(t, .3f), Vector3.UnitY, 8, -1, Surf.Accent); }); break;
                }
                case "arms": // two pairs that reach out and hold on to the air
                {
                    float y = r.Range(2.6f, 3.4f), z = r.Range(1.4f, 2.6f); b.Both(() => { Arm(t => Shapes.Bezier(V(w - .4f, 2.4f, z - 1.4f), V(tip + .1f, y + .6f, z - 1.4f), V(tip + .2f, y - .4f, z + .2f), V(tip - .9f, 1.3f, z + 2.4f), t), t => new Vector2(.42f, .26f) * Swell(t), Vector3.UnitY, 8, -1); Arm(t => Shapes.Bezier(V(w - .4f, 2.2f, -2.6f), V(tip + .1f, y + .4f, -3), V(tip + .25f, y - .6f, -4), V(tip - .7f, 1.1f, -5.9f), t), t => new Vector2(.44f, .26f) * Swell(t), Vector3.UnitY, 8, 1); }); break;
                }
                case "petals":
                {
                    float open = r.Range(.2f, .75f); b.Both(() => { for (int i = 0; i < 4; i++) { float z = 2.4f - i * 1.95f, k = i; Thorn(i % 2 == 0 ? Surf.Hull : Surf.Accent, t => V(w - .35f + (tip - w) * MathF.Sin(t * 1.5f), 1.3f + k * .16f + (1.4f + open) * t, z - 1.5f * t), t => new Vector2(1.25f, .1f) * Swell(t, .3f), Vector3.Normalize(V(-1, 1, 0)), 14); } }); break;
                }
                default: // horns
                {
                    float reach = r.Range(4.6f, 6), y = r.Range(1.3f, 2.4f); b.Both(() => { Arm(t => Shapes.Bezier(V(w - .5f, 2.2f, -3.8f), V(tip + .55f, 2.7f, -4.6f), V(tip + .5f, y + .4f, .5f), V(w + .5f, y - .2f, reach), t), t => new Vector2(.5f, .24f) * Swell(t), Vector3.UnitY, 12, -1); ship.Socket("weapon", V(w + .5f, y - .2f, reach + .1f), Vector3.UnitZ, .15f); }); break;
                }
            }
        }

        private void Heart(string kind, Rng r, float w)
        {
            float x = r.Range(3.3f, 3.45f), y = r.Range(2.5f, 3.2f); void Stem(Vector3 to, float s = .24f) => Thorn(Surf.Accent, t => Vector3.Lerp(V(w - .4f, 2.2f, to.Z + 1.6f), to, t) + V(0, .3f * MathF.Sin(t * MathF.PI), 0), t => new(s, s * .8f), Vector3.UnitY, 8);
            b.Both(() =>
            {
                switch (kind)
                {
                    case "twins": Stem(V(x, y, -4.5f)); Sun(V(x, y, -5), .68f); break;
                    case "brood": foreach (var (q, h, s) in new[] { (3.3f, 3.45f, .4f), (3.7f, 2.55f, .46f), (3.35f, 1.6f, .4f) }) { Stem(V(q, h, -4.9f), .14f); Sun(V(q, h, -5.35f), s, 4); } break;
                    case "lanterns":
                    {
                        float l = r.Range(1.3f, 1.9f); var c = V(x - .05f, y, -3.2f); Orb(c, .62f, l * .86f, Surf.GlowSoft); Stem(c, .2f);
                        for (int i = 0; i < 6; i++) b.With(Matrix4x4.CreateRotationZ(MathF.Tau * i / 6) * Matrix4x4.CreateTranslation(c), () => b.Sweep(u => u is < .16f or > .84f ? Surf.Accent : Surf.Hull, u => { float a = MathF.PI * (.05f + .9f * u); return V(0, .66f * MathF.Sin(a), l * .95f * MathF.Cos(a)); }, u => new Vector2(.3f, .05f) * MathF.Pow(MathF.Max(.05f, MathF.Sin(MathF.PI * (.05f + .9f * u))), .9f), u => { float a = MathF.PI * (.05f + .9f * u); return V(0, MathF.Sin(a) + .001f, MathF.Cos(a)); }, Fine ? 12 : 5, Fine ? 8 : 4)); Sun(c - V(0, 0, l + .45f), .4f, 4); break;
                    }
                    default: // cradle: a star held between two curved horns
                        foreach (float s in new[] { -1f, 1f }) Arm(t => Shapes.Bezier(V(w - .4f, 2.4f + s * .5f, -2), V(4.2f, 2.4f + s * 1.5f, -2.6f), V(4.3f, 2.4f + s * 1.5f, -4.6f), V(3.6f, 2.4f + s * .5f, -6.2f), t), t => new Vector2(.26f, .16f) * Swell(t), Vector3.UnitX, 7); Sun(V(3.45f, 2.4f, -4.7f), .6f, 3); break;
                }
            });
        }

        private void Crown(string kind, Rng r, float w, float roof)
        {
            float t = MaxY - roof; switch (kind)
            {
                case "crest": { float z = r.Range(1.3f, 2.6f); for (int i = 0; i < 6; i++) { float k = i, h = t * (.5f + .1f * i); Thorn(Surf.Accent, u => V(0, roof - .1f + (h + .1f) * u, z - k * 1.25f - 1.1f * u * u), u => new Vector2(.09f, .5f) * MathF.Max(.05f, 1 - u), Vector3.UnitZ, 8); } break; }
                case "antlers": { float s = r.Range(1.2f, 2.4f); b.Both(() => { for (int i = 0; i < 3; i++) { float k = i; Thorn(Surf.Accent, u => V(.5f + k * .35f + s * .5f * u, roof - .15f + (t + .1f) * MathF.Sin(u * 1.4f), 3 - k * .5f - (2.4f + k * 1.1f) * u), u => new Vector2(.1f, .1f) * Swell(u, .4f), Vector3.UnitX, 14); } }); break; }
                case "veil": { float z = r.Range(-1.6f, .4f); b.Both(() => { for (int i = 0; i < 3; i++) { float k = i; Thorn(i == 1 ? Surf.Accent : Surf.Hull, u => V(.35f + k * .75f, roof - .12f + (t * .9f - k * .1f) * MathF.Sin(u * 2.4f), z + .8f - k * .5f - 4.4f * u), u => new Vector2(.46f, .05f) * Swell(u, .15f), Vector3.UnitY, 16); } }); break; }
                default: { float z = r.Range(1.5f, 3.2f); for (int i = 0; i < 7; i++) { float q = .34f - .025f * i; Orb(V(0, roof + .02f, z - i * 1.15f), q, q * 1.2f, i % 2 == 0 ? Surf.GlowSoft : Surf.Accent); } b.Both(() => Thorn(Surf.Hull, u => V(.5f, roof - .03f, z + .7f - 8.6f * u), u => new(.12f, .12f), Vector3.UnitY, 18)); break; }
            }
        }

        private void Feet(string kind, float w) => b.Both(() =>
        {
            switch (kind)
            {
                case "toes": foreach (float z in new[] { 3f, -4.3f }) for (int i = 0; i < 3; i++) { float a = (i - 1) * .8f; Thorn(Surf.Accent, t => V(w * .6f + (.25f + .55f * MathF.Cos(a)) * t, .75f - .7f * MathF.Pow(t, .6f), z + .8f * MathF.Sin(a) * t), t => new Vector2(.12f, .1f) * (1 - .55f * t), Vector3.UnitY, 9); } break;
                case "roots": foreach (float z in new[] { 3.4f, .2f, -4 }) Thorn(Surf.Hull, t => Shapes.Bezier(V(w * .7f, .9f, z), V(w + .5f, .9f, z), V(w + .35f, .1f, z - .1f), V(w - .15f, .07f, z - .5f), t), t => new Vector2(.15f, .13f) * (1 - .5f * t), Vector3.UnitZ, 12); break;
                default: Thorn(Surf.Accent, t => V(w * .62f, .1f + .75f * MathF.Pow(2 * t - 1, 6), 4.2f - 9.4f * t), t => new(.16f, .1f), Vector3.UnitY, 22); break;
            }
        });
    }
}
