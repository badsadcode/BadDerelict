using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

/// <summary>
/// Something alive that lets a crew live in it. A swollen body holds the house, a stem leads to the heart, and limbs grow around both.
/// The seed decides which way the mouth of the hangar faces and what grows at the head, along the stem, at the tail and on the back.
/// </summary>
public sealed partial class Choir
{
    private const string Bearing = "bearer", Towering = "cathedral";
    public override IReadOnlyList<string> Designs(ShipClass c) => c switch { ShipClass.Freighter => [Bearing, Mothership], ShipClass.Warship => [Towering, Mothership], ShipClass.Vehicle => Vehicles, _ => [] };
    /// <summary>A plain seed still gives a bearer or a cathedral. The mothership has to be asked for.</summary>
    public override IReadOnlyList<string> SeedDesigns(ShipClass c) => c switch { ShipClass.Freighter => [Bearing], ShipClass.Warship => [Towering], ShipClass.Vehicle => Vehicles, _ => [] };
    protected override ShipModel BuildDesign(ShipRecipe r) => r.Design != Mothership ? base.BuildDesign(r) : r.Class == ShipClass.Warship ? new Reckoner(r).Build() : new Matron(r).Build();

    private class Matron(ShipRecipe recipe, string[]? names = null) : MothershipYard(recipe, Paint(new Rng(recipe.Seed).Fork("choirpaint")).WithWalls(0xC2BBAF, 0x35303F, 0x463A66), names ?? Christened, 9)
    {
        protected override PodShape PodShape => new(PodShape.Cushion(1.52f, 4.2f, 28), [(2.55f, .95f), (2.75f, .84f), (2.92f, .7f), (3.05f, .52f)], true, b =>
        {
            // Four lashes round the eye
            foreach (float x in new[] { -1f, 1f }) foreach (float y in new[] { -1f, 1f }) b.Sweep(_ => Surf.Accent, t => V(x * (1.3f - .38f * t * t), y * (1.3f - .38f * t * t), 1.7f + 2.0f * t), t => new Vector2(.12f, .09f) * MathF.Max(.05f, 1 - t), _ => V(-y, x, 0), 12, 8);
        });

        private static readonly string[] Christened =
        [
            "Lullaby for Machinery", "Hum Along", "Slow Movement", "Borrowed Breath", "Evening Service", "Sotto Voce", "Rest, Then Again", "Second Soprano", "Nocturne With Plumbing", "Call and Response", "Held Note", "Quiet Refrain",
            "Descant", "Soft Pedal", "Rounds", "Choir Practice",
        ];
        /// <summary>How square the bodies are: rooms have corners.</summary>
        private const float Square = 2.5f;

        protected override void Shape()
        {
            string gate = Choose("hangar", "bow", "port", "starboard"), head = gate == "bow" ? Choose("head", "petals", "mandibles", "hood") : Choose("head", "beak", "horns", "lure", "veil"), stem = Choose("stem", "eggs", "ribs", "vine", "tendrils"), heart = Choose("heart", "star", "trio", "lantern", "bloom"), growth = Choose("growth", "thorns", "fins", "halo", "fan", "feathers");
            var r = rng.Fork("proportions"); var p = Plan(r, gate, r.Range(30, 38));

            // One body for house and hangar, widest where the house is. Its back stays low, or it would bury the windows of the tower
            float w = (p.House + .5f) * 1.29f + r.Range(0, .7f), up = r.Range(4.35f, 4.8f), dn = r.Range(6.6f, 7.6f), tail = MothershipPlan.Aft - r.Range(11, 15), end = p.HangarLen + (p.ToBow ? 1.6f : r.Range(10, 16)), all = end - tail; const float mid = -.45f;
            float T(float z) => (z - tail) / all; float mouth = (p.HangarHalf + .5f) * 1.24f; Hull house; float skin;
            if (p.ToBow) house = Grow(tail, end, new(true, (0, 2.6f), (T(MothershipPlan.Aft - .8f), w), (T(.8f), w), (T(9), MathF.Max(mouth, w * .88f)), (1, mouth)), new(true, (0, 2.6f), (T(MothershipPlan.Aft - .8f), up), (T(1), up), (1, 4.9f)), new(true, (0, 2.4f), (T(MothershipPlan.Aft - .8f), dn), (T(1), dn), (1, 6.2f)), new(true, (0, Low + 1.4f), (T(MothershipPlan.Aft - .8f), mid), (1, mid)));
            else { float z = p.HangarLen + .6f; house = Grow(tail, end, new(true, (0, 2.6f), (T(MothershipPlan.Aft - .8f), w), (T(z), w), (1, .5f)), new(true, (0, 2.6f), (T(MothershipPlan.Aft - .8f), up), (T(z), up), (1, .4f)), new(true, (0, 2.4f), (T(MothershipPlan.Aft - .8f), dn), (T(z), dn), (1, .4f)), new(true, (0, Low + 1.4f), (T(MothershipPlan.Aft - .8f), mid), (T(z), mid), (1, r.Range(-3, 1.5f)))); }
            Scales(house, "house", .75f, [8], [0, 1, 9]);
            if (p.ToBow) { skin = end + .5f; AtGate(p, skin, () => Lips(p, skin, 1.9f)); Mouth(head, r, p, mouth, end); }
            else { skin = Flank(house, p, 1, 5, 9); AtGate(p, skin, () => Lips(p, skin, w * .2f + 1)); Head(head, r, house, w, end); }

            var tower = Tower(r, p); float e1 = p.EngineFront, e0 = e1 - MothershipPlan.EngineLen; Stem(stem, r, e1, tail); Heart(heart, r, e0, e1); Growth(growth, r, p, tower, e0, e1, tail);
            ship.NavLights(house.P(5, .5f, -19), .4f);
            Rooms(p, house, tower, skin, V(1, .86f, .74f));
        }

        // ------------------------------------------------------------------ growing things at every level of detail

        protected Hull Grow(float z0, float z1, Curve w, Curve top, Curve bottom, Curve centre, float exponent = Square) => Body(z0, z1, w, top, bottom, centre, exponent, Detail switch { 0 => 44, 1 => 22, _ => 12 });

        protected void Scales(Hull h, string id, float scale, int[] seams, int[] accents)
        {
            if (Fine) { Skin(b, h, rng.Fork(id), scale, seams, accents); return; }
            b.SmoothDegrees = 60; h.Area(Hull.Top, h.Z0, h.Z1).Fill(b, Surf.Hull); h.Area(Hull.Bottom, h.Z0, h.Z1).Fill(b, Surf.Hull);
            b.Both(() => { for (int i = 0; i < Ribs - 1; i++) h.Area(i, h.Z0, h.Z1).Fill(b, seams.Contains(i) ? Surf.GlowSoft : accents.Contains(i) ? Surf.Accent : Surf.Hull); });
            foreach (bool bow in new[] { false, true }) h.Cap(b, bow, Surf.Dark, Surf.Dark, (.2f, 0)); b.SmoothDegrees = 28;
        }

        /// <summary>Segmented limb with an optional line of light. See <see cref="Limb"/>.</summary>
        protected void Arm(Func<float, Vector3> path, Func<float, Vector2> size, Func<float, Vector3> up, int segments, float inner = 0, Surf main = Surf.Hull)
        {
            if (Fine) { Limb(b, path, size, up, segments, inner, main); return; }
            b.SmoothDegrees = 60; b.Sweep(t => t > .72f ? Surf.Accent : main, path, size, up, Detail == 1 ? 11 : 5, Detail == 1 ? 8 : 5, 1.7f); b.SmoothDegrees = 28;
        }
        /// <summary>Smooth thorn or feather.</summary>
        protected void Thorn(Surf s, Func<float, Vector3> path, Func<float, Vector2> size, Vector3 up, int steps = 14) => b.Sweep(_ => s, path, size, _ => up, Fine ? steps : Detail == 1 ? 6 : 3, Fine ? 10 : Detail == 1 ? 6 : 4);
        /// <summary>Thick in the middle, pointed at the end.</summary>
        protected static float Swell(float t, float from = .2f) => MathF.Pow(MathF.Max(.02f, MathF.Sin(MathF.PI * (from + (.99f - from) * t))), .85f);
        protected void Orb(Vector3 c, float r, float len, Surf s) { b.SmoothDegrees = 50; int n = Fine ? 14 : Detail == 1 ? 8 : 5; b.At(c, () => b.Lathe(s, Enumerable.Range(0, n + 1).Select(i => { float a = MathF.PI * i / n; return new Vector2(r * MathF.Sin(a), -len * MathF.Cos(a)); }).ToArray(), Fine ? 24 : Detail == 1 ? 12 : 7)); b.SmoothDegrees = 28; }

        /// <summary>Captive star in a cage of thorns, exhausting to -Z.</summary>
        protected void Sun(Vector3 c, float r, int thorns)
        {
            if (Fine) { Star(ship, c, r, thorns); return; }
            Orb(c, r * .5f, r * .5f, Surf.Glow); for (int i = 0; i < thorns; i++) b.With(Matrix4x4.CreateRotationZ(MathF.Tau * (i + .5f) / thorns) * Matrix4x4.CreateTranslation(c), () => Thorn(Surf.Accent, t => Shapes.Bezier(V(0, r * .5f, r * 1.7f), V(0, r * 1.5f, r * 1.1f), V(0, r * 1.45f, -r * .6f), V(0, r * .55f, -r * 2), t), t => new Vector2(.2f, .09f) * r * Swell(t, .12f), Vector3.UnitY));
            ship.Socket("engine", c - Vector3.UnitZ * r, -Vector3.UnitZ, r);
        }

        /// <summary>Glowing egg under shell plates that do not quite meet.</summary>
        protected void Pod(Vector3 c, float r, float half, int plates = 7)
        {
            Orb(c, r * .84f, half * .86f, Surf.GlowSoft);
            for (int m = 0; m < plates; m++) b.With(Matrix4x4.CreateRotationZ(MathF.Tau * m / plates) * Matrix4x4.CreateTranslation(c), () =>
                b.Sweep(u => u is < .16f or > .84f ? Surf.Accent : Surf.Hull, u => { float a = MathF.PI * (.05f + .9f * u); return V(0, r * .88f * MathF.Sin(a), half * .93f * MathF.Cos(a)); }, u => new Vector2(r * 2.4f / plates, r * .06f) * MathF.Pow(MathF.Max(.05f, MathF.Sin(MathF.PI * (.05f + .9f * u))), .9f), u => { float a = MathF.PI * (.05f + .9f * u); return V(0, MathF.Sin(a) + .001f, MathF.Cos(a)); }, Fine ? 16 : Detail == 1 ? 7 : 4, Fine ? 8 : 4));
        }

        // ------------------------------------------------------------------ parts

        /// <summary>Lips around the hangar opening. The doors are square, so the inner edge is too.</summary>
        protected void Lips(MothershipPlan p, float skin, float deep)
        {
            float w = p.GateWide, h = p.GateTall, z = skin - deep, x = w / 2 + .05f, y0 = Low - .05f, y1 = Low + h + .05f; b.SmoothDegrees = 45;
            // Cross-section from the inside edge around to the skin, carried once around the opening
            Vector3[] Ring(float grow, float at) { float c = MathF.Min(grow, 2.4f) * .8f + .01f, a = x + grow, u = y1 + grow, d = y0 - grow; return [V(-a + c, u, at), V(a - c, u, at), V(a - c * .3f, u - c * .3f, at), V(a, u - c, at), V(a, d + c, at), V(a - c * .3f, d + c * .3f, at), V(a - c, d, at), V(-a + c, d, at), V(-a + c * .3f, d + c * .3f, at), V(-a, d + c, at), V(-a, u - c, at), V(-a + c * .3f, u - c * .3f, at)]; }
            Vector3[] Back(Vector3[] q) => q.Reverse().ToArray();
            b.LoftRings(Surf.Dark, [Back(Ring(.02f, skin - .02f)), Back(Ring(.02f, z))], false, false); // throat, facing in
            b.LoftRings(Surf.Accent, [Ring(1.7f, z), Ring(1.55f, skin - .3f), Ring(1.1f, skin + .16f), Ring(.62f, skin + .2f)], false, false); b.LoftRings(Surf.GlowSoft, [Ring(.62f, skin + .2f), Ring(.42f, skin + .1f)], false, false); b.LoftRings(Surf.Dark, [Ring(.42f, skin + .1f), Ring(.02f, skin - .02f)], false, false);
            b.SmoothDegrees = 28;
        }

        /// <summary>Domed eye on the back with the bridge behind it.</summary>
        protected Hull Tower(Rng r, MothershipPlan p)
        {
            float y = Low + 2 * Planner.Pitch, z0 = -16, z1 = p.Bridge + 1.5f, w = (p.Tower + .4f) * 1.27f, up = r.Range(4.5f, 5.3f); float T(float z) => (z - z0) / (z1 - z0);
            var h = Grow(z0, z1, new(true, (0, 2), (T(-9.2f), w), (1, w * .97f)), new(true, (0, .6f), (T(-9.2f), up), (.75f, up), (1, up * .93f)), new(true, (0, 3), (1, 5)), new(true, (0, y - .6f), (T(-9.2f), y + .9f), (1, y + .9f))); Scales(h, "tower", .5f, [], [0, 5]);
            // Lids over the viewport
            for (int i = 0; i < 2; i++) { float o = 1.1f + i * 1.1f, a = w * (1 - i * .12f), t = up * (.98f - i * .02f), z = z1 + .9f - i * 1.5f; Thorn(i == 0 ? Surf.Accent : Surf.Hull, u => { float q = MathF.PI * (-.06f + 1.12f * u); return V(a * MathF.Cos(q), y + 1 + (t + .25f + i * .2f) * MathF.Max(-.1f, MathF.Sin(q)), z + o * MathF.Sin(MathF.PI * u)); }, u => new Vector2(.45f, 1.5f) * (.35f + .65f * MathF.Sin(MathF.PI * u)), Vector3.UnitZ, 26); }
            float l = r.Range(3, 7); b.Both(() => Thorn(Surf.Accent, t => V(1.6f + l * .3f * t, y + up - .1f + l * t, -6 - l * .9f * t * t), t => new Vector2(.12f, .3f) * MathF.Max(.05f, 1 - t), Vector3.UnitZ)); return h;
        }

        /// <summary>Around a hangar that opens forward. Everything stays outside the doors and the way out.</summary>
        protected void Mouth(string kind, Rng r, MothershipPlan p, float g, float end)
        {
            float x = MathF.Max(g, p.GateWide / 2 + 2), len = r.Range(9, 17); const float c = -.8f;
            switch (kind)
            {
                case "petals": // a flower that is always about to close
                {
                    int n = r.Int(3, 4); float open = r.Range(1, 4); b.Both(() => { for (int i = 0; i < n; i++) { float a = MathF.PI * (i + .5f) / n; var d = V(MathF.Sin(a) * x, MathF.Cos(a) * 7.2f, 0); var o = Vector3.Normalize(d); float l = len * (i % 2 == 0 ? 1 : .8f); Arm(t => Shapes.Bezier(d * .98f + V(0, c, end - 9), d + o * (1 + open) + V(0, c, end - 1), d + o * (2 + open) + V(0, c, end + l * .5f), d + o * 1.4f + V(0, c, end + l), t), t => new Vector2(3.6f, .65f) * Swell(t, .22f), _ => o, 9); } }); break;
                }
                case "mandibles":
                {
                    float v = r.Range(-1.5f, 1); b.Both(() => { Arm(t => Shapes.Bezier(V(g * .9f, v, -4), V(x + 7, v, end * .4f), V(x + 7, v - 1, end + len * .6f), V(x * .85f, v - 1, end + len * 1.25f), t), t => new Vector2(2.2f, 1.2f) * Swell(t), _ => Vector3.UnitY, 12, -1); Arm(t => Shapes.Bezier(V(g * .7f, -6, 2), V(x + 2, -9.5f, end * .6f), V(x + 1.5f, -9.5f, end + len * .4f), V(x * .6f, -8, end + len * .8f), t), t => new Vector2(1.3f, .75f) * Swell(t), _ => Vector3.UnitY, 8, 0, Surf.Accent); }); break;
                }
                default: // one long leaf over the opening, tendrils below
                {
                    Vector3 Leaf(float t) => Shapes.Bezier(V(0, 5.3f, end - 13), V(0, 8.5f, end - 4), V(0, 8.3f, end + len * .6f), V(0, 4.6f, end + len * 1.1f), t); b.SmoothDegrees = 40;
                    b.Sweep(t => t > .8f ? Surf.Accent : Surf.Hull, Leaf, t => new Vector2(x * .95f, .6f) * Swell(t, .25f), _ => Vector3.UnitY, Fine ? 26 : Detail == 1 ? 9 : 5, Fine ? 14 : 6); b.SmoothDegrees = 28;
                    Thorn(Surf.Accent, t => Leaf(.06f + .74f * t) + V(0, .5f, 0), t => new Vector2(.5f, .45f) * Swell(t, .1f), Vector3.UnitY, 20); b.Both(() => { foreach (float q in new[] { .3f, .45f, .6f }) Thorn(Surf.Accent, t => Leaf(q + .12f * t) + V(x * .8f * t * Swell(q, .25f), .45f - .35f * t * t, 0), t => new Vector2(.25f, .3f) * (1.05f - .9f * t), Vector3.UnitY, 8); });
                    b.Both(() => { for (int i = 0; i < 3; i++) { float k = i; Arm(t => Shapes.Bezier(V(2 + k * 3, -6.6f, end - 9), V(3 + k * 3.6f, -9, end), V(3 + k * 4, -9.5f, end + len * .4f), V(2 + k * 4.4f, -8 + k * .5f, end + len * (.9f - k * .15f)), t), t => new Vector2(.62f, .5f) * Swell(t), _ => Vector3.UnitY, 7, 0, Surf.Accent); } }); break;
                }
            }
        }

        /// <summary>Ahead of a hangar that opens to the side.</summary>
        protected void Head(string kind, Rng r, Hull body, float w, float end)
        {
            float len = r.Range(7, 12), z = end - 4; var tip = body.Section(end)[0]; float y = tip.Y;
            switch (kind)
            {
                case "beak": // leaves that start flush with the body and close ahead of it
                {
                    Vector3 On(float q, float a, float grow) { var sec = body.Section(q); float hi = sec[0].Y, lo = sec[^1].Y; return V(MathF.Sin(a) * (sec.Max(v => v.X) + grow), (hi + lo) / 2 + MathF.Cos(a) * ((hi - lo) / 2 + grow), q); }
                    b.Both(() => { for (int i = 0; i < 3; i++) { float a = MathF.PI * (i + .5f) / 3; var d = V(MathF.Sin(a), MathF.Cos(a), 0); Arm(t => Shapes.Bezier(On(end - 10, a, -.3f), On(end - 6, a, .9f), V(0, y, end + len * .35f) + d * 3.2f, V(0, y - .4f, end + len) + d * .35f, t), t => new Vector2(2.6f, .5f) * Swell(t, .3f), _ => d, 8); } }); break;
                }
                case "horns": b.Both(() => { Arm(t => Shapes.Bezier(V(w * .45f, 0, z - 4), V(w * 1.5f, 1, z - 2), V(w * 1.45f, 0, end + len), V(w * .25f, -1, end + len * 1.6f), t), t => new Vector2(2.3f, 1) * Swell(t), _ => Vector3.UnitY, 13, -1); Arm(t => Shapes.Bezier(V(w * .3f, -3, z - 3), V(w * .9f, -6, z), V(w * .8f, -6, end + len * .6f), V(w * .2f, -4, end + len), t), t => new Vector2(1.2f, .6f) * Swell(t), _ => Vector3.UnitY, 8, 0, Surf.Accent); }); break;
                case "lure": { var o = V(0, y + r.Range(3, 7), end + len * 1.2f); Arm(t => Shapes.Bezier(V(0, y + 1, z - 6), V(0, o.Y + 5, z), V(0, o.Y + 6, end + len * .7f), o + V(0, 1.4f, 0), t), t => new Vector2(.9f, .8f) * (1.05f - .7f * t), _ => Vector3.UnitZ * .01f + Vector3.UnitY, 12); Pod(o, 2.2f, 2.8f, 5); b.Both(() => { for (int i = 0; i < 3; i++) { float k = i; Thorn(Surf.Accent, t => V(1 + k * .9f + t * 1.5f, y - .5f - k * .4f - 2 * t * t, end - 2 - k * 1.5f + (len - k * 2) * t), t => new Vector2(.35f, .22f) * MathF.Max(.05f, 1 - t), Vector3.UnitY); } }); break; }
                default: // collar of long leaves swept forward past the tip
                {
                    int n = r.Int(3, 5); b.Both(() => { for (int i = 0; i < n; i++) { float a = MathF.PI * (i + .5f) / n; var d = V(MathF.Sin(a), MathF.Cos(a) * .75f, 0); float l = len * (1.1f - .12f * (i % 2)); Arm(t => Shapes.Bezier(V(0, y * .4f, z - 6) + d * w * .55f, V(0, y * .4f, z - 1) + d * w, V(0, y * .4f, end + l * .3f) + d * w * 1.05f, V(0, y * .4f, end + l) + d * w * .8f, t), t => new Vector2(1.9f, .4f) * Swell(t), _ => d, 8); } }); break;
                }
            }
        }

        /// <summary>Around the passage between house and heart, which always runs inside a living stem.</summary>
        protected void Stem(string kind, Rng r, float back, float front)
        {
            float y = Low + 1.4f, len = front - back, fat = kind == "vine" ? r.Range(4.6f, 6) : 3; var body = Grow(back - 2, front + 6, new(true, (0, fat * 1.2f), (.3f, fat), (.7f, fat), (1, fat * 1.2f)), new(true, (0, fat), (.5f, fat * .92f), (1, fat)), new(true, (0, fat), (.5f, fat * .92f), (1, fat)), new(true, (0, y), (1, y)), 2.3f); Scales(body, "stem", .5f, [5], [6, 0, 1]);
            switch (kind)
            {
                case "eggs":
                {
                    int n = r.Int(2, 4); float step = len / n, rad = MathF.Min(r.Range(3.4f, 5), step * .62f); foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < n; i++) { float z = back + step * (i + .5f); var c = V(s * (rad + 3.3f), y + (i % 2 == 0 ? -.6f : .8f), z); Pod(c, rad, MathF.Min(rad * 1.25f, step * .47f)); ship.Socket("cargo", c, V(s, 0, 0), rad); foreach (float v in new[] { 1f, -1f }) Arm(t => { float a = MathF.PI * (.02f + .62f * t); return V(s * (1.2f + (rad * 2 + 1.6f) * MathF.Sin(a * .8f)), c.Y + v * (rad + 1.1f) * MathF.Sin(a + .55f) * 1.05f, z); }, t => new Vector2(.6f, .4f) * (1.05f - .85f * t), _ => Vector3.UnitZ, 6); }
                    break;
                }
                case "ribs":
                {
                    int n = (int)(len / 4.2f); float wide = r.Range(6, 9), deep = r.Range(5, 8); b.Both(() => { for (int i = 0; i < n; i++) { float z = back + (i + .5f) * len / n, k = .7f + .4f * MathF.Sin(MathF.PI * (i + .5f) / n); Arm(t => Shapes.Bezier(V(.6f, y + 3, z), V(wide * 1.3f * k, y + 5, z + 1), V(wide * 1.3f * k, y - deep * .6f * k, z + 3), V(1.4f, y - deep * k, z + 5), t), t => new Vector2(.75f, .42f) * (1.05f - .8f * t), _ => Vector3.UnitZ, 7); } }); break;
                }
                case "vine": b.Both(() => { for (int i = 0; i < 5; i++) { float z = back + len * (i + .7f) / 5.4f, k = i; Thorn(Surf.Accent, t => V(fat * .8f + 5 * t, y + 1 + (3 + k % 2) * t * t, z - 6 * t * t), t => new Vector2(1.7f, .22f) * MathF.Max(.05f, 1 - t), Vector3.UnitY); } }); break;
                default: // loose limbs swimming alongside
                {
                    float x = r.Range(7, 11); int turns = r.Int(1, 2); b.Both(() => { foreach (float v in new[] { 1f, -1f }) Arm(t => { float a = v * (.75f + .5f * MathF.Sin(MathF.PI * turns * t)); float q = x * (.45f + .6f * MathF.Sin(MathF.PI * (.1f + .8f * t))); return V(q * MathF.Cos(a), y + q * .7f * MathF.Sin(a), front + 3 - (len + 7) * t); }, t => new Vector2(1.35f, .6f) * Swell(t, .12f), _ => Vector3.UnitY, 14, v > 0 ? 1 : 0, v > 0 ? Surf.Hull : Surf.Accent); }); break;
                }
            }
        }

        protected void Heart(string kind, Rng r, float e0, float e1)
        {
            float half = MothershipPlan.EngineHalf, m = Low + MothershipPlan.EngineTall / 2, w = (half + .5f) * 1.36f, h = (MothershipPlan.EngineTall / 2 + .5f) * 1.42f, a = e0 - 7, e = e1 + 8; float T(float z) => (z - a) / (e - a);
            var body = Grow(a, e, new(true, (0, 3), (T(e0 - .6f), w), (T(e1 + .6f), w), (1, 2.8f)), new(true, (0, 2.6f), (T(e0 - .6f), h), (T(e1 + .6f), h), (1, 2.6f)), new(true, (0, 2.6f), (T(e0 - .6f), h), (T(e1 + .6f), h), (1, 2.6f)), new(true, (0, m), (T(e1), m), (1, Low + 1.4f))); Scales(body, "heart", .7f, [4], [0, 5, 11]); float size = r.Range(2.6f, 3.6f);
            switch (kind)
            {
                case "star": Sun(V(0, m, a - size * 1.4f), size * 1.35f, 7); break;
                case "trio":
                {
                    Sun(V(0, m, a - 2.6f), 2.2f, 5); float x = r.Range(7, 10.5f), y = r.Range(-2, 3.5f); foreach (float s in new[] { -1f, 1f }) { Arm(t => Shapes.Bezier(V(s * 5, m, e0 + 8), V(s * (x + 3), m + y, e0 + 8), V(s * (x + 1.5f), m + y, e0), V(s * x, m + y, a - 1), t), t => new Vector2(2.5f, 1.7f) * (1.05f - .45f * t), _ => Vector3.UnitY, 9); Sun(V(s * x, m + y, a - 4.4f), size, 6); } break;
                }
                case "lantern": // the star sits in a cage of long limbs
                {
                    int n = r.Int(5, 7); float l = r.Range(13, 18); Sun(V(0, m, a - l * .42f), size * 1.1f, 5); for (int i = 0; i < n; i++) b.With(Matrix4x4.CreateRotationZ(MathF.Tau * (i + .5f) / n) * Matrix4x4.CreateTranslation(0, m, a), () => Arm(t => Shapes.Bezier(V(0, 4.6f, 6), V(0, 13, 0), V(0, 12, -l * .8f), V(0, 1.2f, -l), t), t => new Vector2(1.5f, .55f) * Swell(t), _ => Vector3.UnitY, 10)); break;
                }
                default: // open petals behind the body
                {
                    int n = r.Int(6, 8); float l = r.Range(12, 19), o = r.Range(9, 15); Sun(V(0, m, a - size), size, 6); for (int i = 0; i < n; i++) b.With(Matrix4x4.CreateRotationZ(MathF.Tau * i / n) * Matrix4x4.CreateTranslation(0, m, a), () => Arm(t => Shapes.Bezier(V(0, 4, 7), V(0, o * .8f, 2), V(0, o, -l * .4f), V(0, o * 1.05f, -l * (i % 2 == 0 ? 1 : .75f)), t), t => new Vector2(3, .5f) * Swell(t), _ => Vector3.UnitY, 9)); break;
                }
            }
        }

        /// <summary>What grew last. Behind the hangar, so that it never shades the way out.</summary>
        protected void Growth(string kind, Rng r, MothershipPlan p, Hull tower, float e0, float e1, float tail)
        {
            float m = Low + MothershipPlan.EngineTall / 2, size = r.Range(9, 16);
            switch (kind)
            {
                case "thorns": // a row down the back
                {
                    for (int i = 0; i < 9; i++) { float t = i / 8f, z = float.Lerp(-19, e0 + 2, t), l = size * (.35f + .5f * MathF.Sin(MathF.PI * (.15f + .75f * t))), y0 = z > tail + 4 ? 4.6f : z > e1 + 5 ? Low + 3.6f : m + 5; Thorn(i % 3 == 1 ? Surf.Hull : Surf.Accent, u => V(0, y0 + l * u, z - l * .8f * u * u), u => new Vector2(.35f, 1.5f) * MathF.Max(.04f, 1 - u), Vector3.UnitZ); } break;
                }
                case "fins": { float lift = r.Range(-.3f, .6f); b.Both(() => { for (int i = 0; i < 3; i++) { float k = i; Thorn(i == 1 ? Surf.Hull : Surf.Accent, t => V(6 + size * (1 - k * .15f) * t, m + 1 - k * 1.6f + size * (lift - k * .16f) * t * t, e1 - 3 - k * 3.5f - size * .9f * t * t), t => new Vector2(3.1f, .35f) * MathF.Pow(MathF.Max(.02f, 1 - t), .6f), Vector3.UnitY, 18); } }); break; }
                case "halo": // broken ring that floats; nobody has explained how
                {
                    float rad = r.Range(14, 19), gap = r.Range(.1f, .2f), lean = r.Range(-.35f, .35f), z = float.Lerp(e1 + 7, tail - 4, r.Range(.2f, .8f)); b.With(Matrix4x4.CreateRotationX(lean) * Matrix4x4.CreateTranslation(0, Low + 1.4f, z), () => b.Both(() => Arm(t => { float a = MathF.PI * (1 - (1 - gap) * t); return V(rad * MathF.Sin(a), rad * MathF.Cos(a), MathF.Pow(t, 5) * 5); }, t => new Vector2(2.1f, .9f) * MathF.Pow(MathF.Max(.03f, MathF.Sin(MathF.PI * (.42f + .57f * t))), .75f), _ => V(.0001f, 0, 1), 16, 1))); break;
                }
                case "fan": for (int i = 0; i < 5; i++) { float a = (i - 2) * r.Fork("spread").Range(.35f, .6f), l = size * (1.35f - MathF.Abs(i - 2) * .18f); b.With(Matrix4x4.CreateRotationZ(-a) * Matrix4x4.CreateTranslation(0, m, e0 + 6), () => Arm(t => Shapes.Bezier(V(0, 4, 3), V(0, l * .6f, 3), V(0, l, -2), V(0, l * 1.05f, -l * .9f), t), t => new Vector2(2, .4f) * Swell(t), _ => Vector3.UnitZ, 8)); } break;
                default: // unattached, holding formation beside the stem
                {
                    float x = r.Range(12, 16); int n = r.Int(4, 6); b.Both(() => { for (int i = 0; i < n; i++) { float k = i, l = size * (1.1f - k * .09f), z = e1 + 9 - k * 3.6f; Thorn(i % 2 == 0 ? Surf.Hull : Surf.Accent, t => V(x + k * .9f + 1.5f * MathF.Sin(MathF.PI * t), m + 1 + k * .9f - 1.4f * t, z + l * (.5f - t)), t => new Vector2(1.15f, .2f) * Swell(t, .06f), Vector3.UnitY, 18); } }); break;
                }
            }
        }
    }
}
