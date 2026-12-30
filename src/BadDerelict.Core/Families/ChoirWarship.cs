using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Materials;

namespace BadDerelict.Core.Families;

public sealed partial class Choir
{
    /// <summary>
    /// The armed mothership: the same creature, no longer friendly. It has no turrets. Its weapons are lances, grown or merely nearby.
    /// Rooms are those of the <see cref="Matron"/>.
    /// </summary>
    private sealed class Reckoner(ShipRecipe recipe) : Matron(recipe, Sung)
    {
        private static readonly string[] Sung =
        [
            "Dies Irae, Abridged", "Everyone Now", "From the Top", "Fortissimo", "Without Accompaniment", "Unresolved Chord", "The Loud Part", "Final Cadence", "Tutti", "Breathe In", "No Encore", "Sung to the End", "Dissonance, Sustained",
            "Requiem for Whoever", "Marching Tempo", "Second Verse, Worse",
        ];

        protected override void Shape()
        {
            string gate = Choose("hangar", "bow", "port", "starboard"), nose = gate == "bow" ? Choose("nose", "maw", "fangs", "crown") : Choose("nose", "needle", "scythe", "hydra"), hull = Choose("hull", "carapace", "ring", "swarm"), heart = Choose("heart", "star", "trio", "lantern", "bloom"), guns = Choose("guns", "sting", "pipes", "spires", "quills");
            var r = rng.Fork("proportions"); var p = Plan(r, gate, r.Range(26, 34));

            // The back stays low beside the tower, or it would bury the windows; the belly may grow
            float w = (p.House + .5f) * 1.29f + r.Range(.2f, .9f), up = r.Range(4.35f, 4.8f), dn = r.Range(7.4f, 9.4f), tail = MothershipPlan.Aft - r.Range(9, 12), end = p.HangarLen + (p.ToBow ? 1.6f : r.Range(9, 13)), all = end - tail; const float mid = -.45f; float T(float z) => (z - tail) / all; float mouth = (p.HangarHalf + .5f) * 1.24f, back = T(MothershipPlan.Aft - .8f); Hull house; float skin;
            if (p.ToBow) house = Grow(tail, end, new(true, (0, 5), (back, w), (T(.8f), w), (T(9), MathF.Max(mouth, w * .88f)), (1, mouth)), new(true, (0, 3.6f), (back, up), (T(1), up), (1, 4.9f)), new(true, (0, 4), (back, dn), (T(-6), dn), (1, 6.2f)), new(true, (0, Low + 1.4f), (back, mid), (1, mid)));
            else { float z = p.HangarLen + .6f; house = Grow(tail, end, new(true, (0, 5), (back, w), (T(z), w), (1, w * .4f)), new(true, (0, 3.6f), (back, up), (T(z), up), (1, 1.9f)), new(true, (0, 4), (back, dn), (T(z), dn), (1, 2.6f)), new(true, (0, Low + 1.4f), (back, mid), (T(z), mid), (1, -1))); }
            Scales(house, "house", .75f, [8], [0, 1, 7, 9]);
            if (p.ToBow) { skin = end + .5f; AtGate(p, skin, () => Lips(p, skin, 1.9f)); Maw(nose, r, p, mouth, end); }
            else { skin = Flank(house, p, 1, 5, 9); AtGate(p, skin, () => Lips(p, skin, w * .2f + 1)); Face(nose, r, w, end); }

            var tower = Tower(r, p); float e1 = p.EngineFront, e0 = e1 - MothershipPlan.EngineLen; var deck = Backbone(hull, r, e1, tail, p); Heart(heart, r, e0, e1); Weapons(guns, r, deck, e0, e1, tail);
            // Claws folded under the belly
            b.Both(() => { for (int i = 0; i < 3; i++) { float z = -19 + i * 6.2f, k = i; Arm(t => Shapes.Bezier(V(w * .5f, mid - dn * .8f, z), V(w * .95f, mid - dn - 2.6f, z + 1), V(w * .8f, mid - dn - 4.5f, z + 6), V(w * .3f, mid - dn - 3.4f + k * .3f, z + 9.5f), t), t => new Vector2(.85f, .55f) * (1.05f - .9f * t), _ => Vector3.UnitZ, 7, 0, i == 1 ? Surf.Accent : Surf.Hull); } });
            ship.NavLights(house.P(5, .5f, -19), .4f); Rooms(p, house, tower, skin, V(1, .8f, .78f));
        }

        /// <summary>The yard's only weapon: a spindle with a seam of light, aimed along +Z from its middle.</summary>
        private void Lance(float len, float r, Surf main = Surf.Accent) { b.Sweep(t => t is > .4f and < .5f ? Surf.GlowSoft : main, t => V(0, 0, len * (t - .4f)), t => new Vector2(r, r) * MathF.Pow(MathF.Max(.02f, MathF.Sin(MathF.PI * MathF.Pow(.01f + .98f * t, .62f))), 1.1f), _ => Vector3.UnitY, Fine ? 20 : Detail == 1 ? 8 : 4, Fine ? 10 : Detail == 1 ? 6 : 4); ship.Socket("weapon", V(0, 0, len * .6f), Vector3.UnitZ, r); }

        /// <summary>Around a hangar that opens forward. Everything stays outside the doors and the way out.</summary>
        private void Maw(string kind, Rng r, MothershipPlan p, float g, float end)
        {
            float x = MathF.Max(g, p.GateWide / 2 + 2.2f), len = r.Range(15, 24); const float c = -.8f;
            switch (kind)
            {
                case "maw": // long petals with a lance between each pair
                {
                    int n = r.Int(3, 4); float open = r.Range(2.5f, 5.5f); b.Both(() => { for (int i = 0; i < n; i++) { float a = MathF.PI * (i + .5f) / n; var d = V(MathF.Sin(a) * x, MathF.Cos(a) * 7.4f, 0); var o = Vector3.Normalize(d); Arm(t => Shapes.Bezier(d * .98f + V(0, c, end - 11), d + o * (2 + open) + V(0, c, end - 1), d + o * (3.4f + open) + V(0, c, end + len * .5f), d + o * 1.6f + V(0, c, end + len), t), t => new Vector2(3.4f, .8f) * Swell(t, .22f), _ => o, 11, 0, i % 2 == 0 ? Surf.Hull : Surf.Accent); if (i < n - 1) { float q = MathF.PI * (i + 1) / n; var e = V(MathF.Sin(q) * (x + 3.5f + open), MathF.Cos(q) * (9.6f + open) + c, end + 2); b.At(e, () => Lance(len * 1.25f, .8f)); } } }); break;
                }
                case "fangs": // two pairs of tusks, the upper ones as long as the ship is wide
                {
                    float v = r.Range(-1.4f, .8f); b.Both(() => { Arm(t => Shapes.Bezier(V(g * .85f, .4f, -1), V(x + 9, v + 1, end * .5f), V(x + 9, v + 1, end + len * .8f), V(x * .75f, v - 3, end + len * 1.5f), t), t => new Vector2(2.7f, 1.7f) * Swell(t), _ => Vector3.UnitY, 14, -1); Arm(t => Shapes.Bezier(V(g * .8f, -6, -1), V(x + 6, -11, end * .5f), V(x + 5, -11, end + len * .5f), V(x * .5f, -8.5f, end + len), t), t => new Vector2(2, 1.2f) * Swell(t), _ => Vector3.UnitY, 11, 0, Surf.Accent); b.At(V(x + 3.4f, -6.6f, end + 3), () => Lance(len * 1.1f, .95f, Surf.Hull)); }); break;
                }
                default: // lances standing around the mouth like rays
                {
                    int n = r.Int(4, 6); b.Both(() => { for (int i = 0; i < n; i++) { float a = MathF.PI * (i + .5f) / n, k = i % 2 == 0 ? 1 : .72f; var d = V(MathF.Sin(a) * (x + 2.6f), MathF.Cos(a) * 9 + c, 0); b.With(Matrix4x4.CreateRotationX(-MathF.Cos(a) * .1f) * Matrix4x4.CreateRotationY(MathF.Sin(a) * .1f) * Matrix4x4.CreateTranslation(d + V(0, 0, end)), () => Lance(len * 1.5f * k, 1.1f * k, i % 2 == 0 ? Surf.Hull : Surf.Accent)); } });
                    b.At(V(0, c, end - 4), () => b.Both(() => Arm(t => { float a = MathF.PI * (.03f + .94f * t); return V((x + 2.4f) * MathF.Sin(a), 8.8f * MathF.Cos(a), 0); }, t => new Vector2(1.7f, .7f), _ => V(.0001f, 0, 1), 9))); break;
                }
            }
        }

        /// <summary>Ahead of a hangar that opens to the side.</summary>
        private void Face(string kind, Rng r, float w, float end)
        {
            float len = r.Range(20, 30); const float y = -1;
            switch (kind)
            {
                case "needle": // the whole ship as one lance
                {
                    var h = Grow(end - 1.5f, end + len, new(true, (0, w * .42f), (.3f, w * .24f), (.7f, w * .1f), (1, .12f)), new(true, (0, 2.1f), (.3f, 1.5f), (1, .1f)), new(true, (0, 2.8f), (.3f, 1.8f), (1, .1f)), new(true, (0, y), (1, y - 1.4f))); Scales(h, "needle", .5f, [5, 7], [6, 0]); ship.Socket("weapon", V(0, y - 1.4f, end + len), Vector3.UnitZ, 1.4f);
                    b.Both(() => { foreach (float v in new[] { 1f, -1f }) Arm(t => Shapes.Bezier(V(w * .62f, v * 2.4f, end - 6), V(w * 1.05f, v * 4.4f, end), V(w * .7f, v * 3.6f, end + len * .4f), V(w * .22f, v * 1.4f + y, end + len * .62f), t), t => new Vector2(1.8f, .7f) * Swell(t), _ => Vector3.UnitY, 9, 0, v > 0 ? Surf.Hull : Surf.Accent); }); break;
                }
                case "scythe": // two horns that nearly meet a long way ahead
                {
                    float o = w + r.Range(8, 14), lift = r.Range(-2, 4); b.Both(() => Arm(t => Shapes.Bezier(V(w * .5f, 0, end - 7), V(o * 1.1f, lift, end - 9), V(o * 1.05f, lift, end + len * .7f), V(1.8f, y, end + len * 1.05f), t), t => new Vector2(3.1f, 1.1f) * Swell(t), _ => Vector3.UnitY, 16, -1)); b.At(V(0, y, end + len * .22f), () => Lance(len * 1.05f, 1.8f)); ship.Socket("weapon", V(0, y, end + len * 1.05f), Vector3.UnitZ, 1.8f); break;
                }
                default: // necks, each ending in an opinion
                {
                    int n = r.Int(2, 3); b.Both(() => { for (int i = 0; i < n; i++) { float a = MathF.PI * (i + .5f) / n, k = 1 - i * .12f; var d = V(MathF.Sin(a), MathF.Cos(a), 0); var root = V(0, y, end - 5) + V(d.X * w * .42f, d.Y * 2.4f, 0); var tip = V(0, y, end + len * .72f * k) + d * V(9, 6.5f, 0).Length() * .7f; Arm(t => Shapes.Bezier(root, root + V(d.X * 3, d.Y * 3, 7), tip + d * 5 - V(0, 0, 11), tip, t), t => new Vector2(1.7f, 1.4f) * (1.05f - .5f * t), _ => Vector3.UnitY, 10, 0, i == 1 ? Surf.Accent : Surf.Hull); b.At(tip + V(0, 0, 3), () => { Lance(13 * k, .9f); foreach (float s in new[] { -1f, 1f }) Thorn(Surf.Accent, t => V(s * (.9f + 1.5f * MathF.Sin(MathF.PI * t)), 0, -3 + 9 * t), t => new Vector2(.5f, .8f) * Swell(t), Vector3.UnitY); }); } }); break;
                }
            }
        }

        /// <summary>Where the broken ring stands, if there is one: quills lean away from it on both sides.</summary>
        private float ringAt = float.NegativeInfinity;

        /// <summary>The body around the passage, with what grew over it.</summary>
        private Hull Backbone(string kind, Rng r, float back, float front, MothershipPlan p)
        {
            float y = Low + 1.4f, fat = kind == "carapace" ? r.Range(6.4f, 7.6f) : r.Range(5, 6), z0 = back - 2, z1 = front + 5, len = z1 - z0; var body = Grow(z0, z1, new(true, (0, fat * 1.25f), (.5f, fat), (1, fat * 1.3f)), new(true, (0, fat), (.5f, fat * .85f), (1, fat)), new(true, (0, fat), (.5f, fat * .95f), (1, fat)), new(true, (0, y), (1, y)), 2.3f); Scales(body, "stem", .6f, [5, 7], [6, 0]);
            switch (kind)
            {
                case "carapace": // overlapping shells, open at the bottom
                {
                    int n = r.Int(4, 5); for (int i = 0; i < n; i++) { float z = z0 + 3 + (len - 5) * i / (n - 1), a0 = fat * (1.45f + .16f * MathF.Sin(MathF.PI * (i + .6f) / n)), k = i; b.Both(() => Arm(t => { float a = MathF.PI * (.02f + .72f * t); return V(a0 * 1.12f * MathF.Sin(a), y + a0 * MathF.Cos(a), z + 1.5f - 4.4f * t); }, t => new Vector2(len / n * .74f, .6f) * (1.05f - .55f * t), t => { float a = MathF.PI * (.02f + .72f * t); return V(MathF.Sin(a) + .0001f, MathF.Cos(a), 0); }, 7, 0, i % 2 == 1 ? Surf.Accent : Surf.Hull)); } break;
                }
                case "ring": // broken, floating, armed
                {
                    float R = r.Range(17, 22), gap = r.Range(.1f, .18f), lean = r.Range(.1f, .4f), z = z0 + len * r.Range(.25f, .5f); ringAt = z - R * .7f * MathF.Sin(lean); b.With(Matrix4x4.CreateRotationX(-lean) * Matrix4x4.CreateTranslation(0, y, z), () => b.Both(() => { Arm(t => { float a = MathF.PI * (1 - (1 - gap) * t); return V(R * MathF.Sin(a), R * MathF.Cos(a), MathF.Pow(t, 6) * 9); }, t => new Vector2(2.9f, 1.3f) * MathF.Pow(MathF.Max(.03f, MathF.Sin(MathF.PI * (.42f + .57f * t))), .75f), _ => V(.0001f, 0, 1), 18, 1); for (int i = 0; i < 4; i++) { float a = MathF.PI * (.24f + .16f * i); b.With(Matrix4x4.CreateRotationX(lean) * Matrix4x4.CreateTranslation(MathF.Sin(a) * (R + 4), MathF.Cos(a) * (R + 4), 0), () => Lance(12 - MathF.Abs(i - 1.5f) * 2, .75f)); } })); break;
                }
                default: // a shoal of lances that keeps up without being asked
                {
                    int n = r.Int(5, 7); float x = p.House * 1.29f + r.Range(4.5f, 7.5f); ulong shoal = rng.Fork("shoal").NextU64(); b.Both(() => { var q = new Rng(shoal); for (int i = 0; i < n; i++) { float a = MathF.PI * (.2f + .62f * i / (n - 1)), k = i; b.With(Matrix4x4.CreateRotationY(.27f) * Matrix4x4.CreateTranslation(MathF.Sin(a) * (x + q.Range(0, 3)), y + MathF.Cos(a) * x * .85f, z0 + len * .35f + q.Range(-5, 6)), () => Lance(q.Range(11, 18), q.Range(.8f, 1.2f), i % 3 == 1 ? Surf.Hull : Surf.Accent)); } }); break;
                }
            }
            return body;
        }

        private void Weapons(string kind, Rng r, Hull deck, float e0, float e1, float tail)
        {
            float m = Low + MothershipPlan.EngineTall / 2; float Top(float z) => deck.Section(Math.Clamp(z, deck.Z0, deck.Z1))[0].Y;
            switch (kind)
            {
                case "sting": // a tail that comes back over the ship
                {
                    float up = r.Range(17, 23), reach = r.Range(4, 11); var tip = V(0, up * .72f, tail + reach); Arm(t => Shapes.Bezier(V(0, m + 5, e0 + 5), V(0, up * 1.25f, e0 - 9), V(0, up * 1.3f, tail - 10), tip, t), t => new Vector2(2.7f, 2.1f) * (1.08f - .62f * t), _ => V(0, .1f, 1), 14, 0); b.With(Matrix4x4.CreateRotationX(-.03f) * Matrix4x4.CreateTranslation(tip + V(0, -.4f, 3)), () => Lance(19, 1.5f)); foreach (float s in new[] { -1f, 1f }) Thorn(Surf.Accent, t => tip + V(s * (1 + 2.6f * MathF.Sin(MathF.PI * t)), 0, -3 + 12 * t), t => new Vector2(.6f, 1) * Swell(t), Vector3.UnitY, 18);
                    b.Both(() => b.With(Matrix4x4.CreateRotationX(-.8f) * Matrix4x4.CreateTranslation(4.5f, Top(e1 + 8) + 1.2f, e1 + 9), () => Lance(12, .8f))); break;
                }
                case "pipes": // an organ, and it plays one note
                {
                    int n = r.Int(4, 5); b.Both(() => { for (int i = 0; i < n; i++) { float x = 1.1f + i * 1.75f, z = e1 + 5 + i * .7f, l = r.Fork("pipe" + i).Range(11, 15) - i * 1.4f, y = Top(z + 5) + 1.2f - i * .42f, q = .95f - i * .07f; Thorn(i % 2 == 0 ? Surf.Hull : Surf.Accent, t => V(x, y - 1.6f + l * .9f * t, z + l * t), t => new Vector2(q, q) * (.75f + .3f * t), Vector3.UnitY, 10); Orb(V(x, y - 1.6f + l * .9f, z + l), q * .82f, .5f, Surf.GlowSoft); ship.Socket("weapon", V(x, y - 1.4f + l * .9f, z + l + .4f), Vector3.Normalize(V(0, .9f, 1)), q); } }); break;
                }
                case "spires": // a crown of blades along the back
                {
                    int n = r.Int(4, 6); float h = r.Range(10, 16); for (int i = 0; i < n; i++) { float z = float.Lerp(e1 - 4, tail - 1, (float)i / (n - 1)), l = h * (.6f + .5f * MathF.Sin(MathF.PI * (i + .8f) / n)), y = z < e1 + 2 ? m + 4.5f : Top(z) - .8f; b.Sweep(t => t > .82f ? Surf.GlowSoft : i % 2 == 0 ? Surf.Hull : Surf.Accent, t => V(0, y + l * t, z - 4 * t * t), t => new Vector2(.8f, 2.6f) * MathF.Pow(MathF.Max(.02f, 1 - t), .8f), _ => Vector3.UnitZ, Fine ? 16 : 6, Fine ? 12 : 6); ship.Socket("weapon", V(0, y + l, z - 4), Vector3.UnitY, .6f); }
                    b.Both(() => b.With(Matrix4x4.CreateRotationX(-.8f) * Matrix4x4.CreateTranslation(4.5f, Top(e1 + 8) + 1.2f, e1 + 9), () => Lance(14, .9f))); break;
                }
                default: // quills raised on both flanks
                {
                    int n = r.Int(5, 7); float l = r.Range(13, 20), a = r.Range(.55f, 1); b.Both(() => { for (int i = 0; i < n; i++) { float z = float.Lerp(e0 + 4, tail - 6, (float)i / (n - 1)), q = a + .16f * MathF.Sin(i * 2.4f), k = .75f + .35f * MathF.Sin(MathF.PI * (i + .5f) / n); var d = Vector3.Normalize(V(MathF.Sin(q), MathF.Cos(q), z < ringAt ? -.55f : .55f)); var root = V(d.X * 4.5f, (z < e1 ? m : Low + 1.4f) + d.Y * 4, z); b.With(Shapes.Look(root, root + d), () => b.At(V(0, 0, l * k * .4f), () => Lance(l * k, .85f, i % 2 == 0 ? Surf.Accent : Surf.Hull))); } }); break;
                }
            }
        }
    }
}
