using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

/// <summary>
/// A bunker that somebody moved into. Bare machinery is the hull; armour slabs lie on top and stop short of each other.
/// The seed decides which way the hangar opens and how slabs, nose, middle, stern and gear are arranged.
/// </summary>
public sealed partial class Halvorn
{
    private class Bastion(ShipRecipe recipe, string[]? names = null) : MothershipYard(recipe, Paint(new Rng(recipe.Seed).Fork("halvornpaint")).WithWalls(0x8A8F94, 0x33373C, 0x3C4650), names ?? Christened, 15)
    {
        protected override PodShape PodShape => new(PodShape.Octagon(1.48f, .47f), [(2.36f, .9f), (2.6f, .9f), (2.6f, .72f), (2.85f, .6f)], false, b =>
        {
            foreach (float s in new[] { -1f, 1f }) { b.Beam(Surf.Hull, V(s * 1.46f, 0, 1.68f), V(s * 1.46f, 0, 2.3f), .12f, 1.5f, .05f); b.Beam(Surf.Hull, V(0, s * 1.46f, 1.68f), V(0, s * 1.46f, 2.3f), 1.5f, .12f, .05f); foreach (float y in new[] { -.55f, .55f }) b.Cylinder(Surf.Dark, V(s * 1.0f, y, 2.6f), V(s * 1.0f, y, 2.68f), .09f, 10); }
        });

        private static readonly string[] Christened =
        [
            "Load Bearing", "Previous Tenants", "Standing Order", "Thick Skin", "House Rules", "No Vacancies", "Solid Objection", "Permanent Address", "Weather Permitting", "Second Opinion", "Quiet Hours", "Structural Concerns",
            "Home Advantage", "Stubborn as Policy", "Foregone Conclusion", "Heavy Sleeper",
        ];
        protected static readonly Style Plate = new() { Panel = 6.5f, Plate = 3, Flat = .8f, Bay = .14f, Vent = .16f, Hatch = .08f, PlateHeight = .2f, Gap = .09f, BayDepth = .6f, Split = .75f, AltChance = .06f, TintSpread = .17f, Louvre = Surf.Dark };

        protected override void Shape()
        {
            string gate = Choose("hangar", "bow", "port", "starboard"), nose = gate == "bow" ? Choose("nose", "jaws", "horns", "visor") : Choose("nose", "wedge", "hammer", "split", "ram"), armour = Choose("armour", "terraces", "ridge", "shoulders"), waist = Choose("middle", "keel", "outriggers", "carousel", "magazines"), stern = Choose("stern", "bank", "cross", "keep", "cans"), gear = Choose("gear", "radiators", "pontoons", "masts", "fins");
            var r = rng.Fork("proportions"); var p = Plan(r, gate, r.Range(32, 44));

            // The house is a wall of machinery with one plain band of armour where the windows are
            float w = p.House + r.Range(1.7f, 2.3f), roof = Low + r.Range(6.9f, 7.3f), keel = Low - r.Range(2.4f, 3.8f), h0 = MothershipPlan.Aft - 1.6f, end = p.HangarLen + 1.5f, front = p.ToBow ? 1 : end;
            float[] Core(float z, float k) => [z, w * .7f * k, roof - .5f, w * .95f * k, roof - .9f, w * k, roof - 1.7f, w * k, -.15f, w * .945f * k, -.5f, w * .94f * k, Low - .9f, w * .66f * k, keel];
            var house = Hull.FromStations(Core(h0 - 2, .9f), Core(h0, 1), Core(front, 1)); Bare(house, "house", [4, 5, Hull.Top, Hull.Bottom]); Ends(house); Machinery("houseback", V(0, -.5f, h0 - 2), w * 1.3f, 5.5f, 1.2f);
            if (!p.ToBow) Machinery("housefront", V(0, -.5f, end), w * 1.5f, 6.5f, .8f, true);
            float skin;
            if (p.ToBow)
            {
                float g = p.HangarHalf + r.Range(1.4f, 1.9f), t = Low + p.HangarTall + 1.2f; skin = end + .4f;
                var shed = Hull.FromStations([-2, g * .8f, t, g, t - 1, g, Low + 1, g * .97f, Low - .8f, g * .7f, Low - 1.8f], [end, g * .8f, t, g, t - 1, g, Low + 1, g * .97f, Low - .8f, g * .7f, Low - 1.8f]); Bare(shed, "shed", [2, Hull.Bottom]); shed.Cap(b, true, Surf.Hull, Surf.Dark, (.03f, .2f));
                AtGate(p, skin, () => Portal(p, skin)); Prow(nose, r, p, g, end);
            }
            else { skin = Flank(house, p, 5); AtGate(p, skin, () => Portal(p, skin)); Nose(nose, r, w, roof, keel, end); }

            var tower = Tower(r, p); Armour(armour, r, p, w, roof, keel, h0, front);
            float e1 = p.EngineFront, e0 = e1 - MothershipPlan.EngineLen; Middle(waist, r, e1, h0 - 2); Stern(stern, r, e0, e1); Gear(gear, r, p, roof, h0, e0, e1);
            if (Detail < 2) FlankMarking(b, house, $"H-{Number}", -16.4f, -3.2f, 1.3f, .5f);
            b.Both(() => b.With(house.FrameAt(2, .5f, h0 + .9f, .1f), () => ShipParts.RcsBlock(b, 1.3f))); ship.NavLights(V(w + .15f, .3f, h0 + 2.6f), .45f);
            Rooms(p, house, tower, skin, V(.9f, .93f, 1));
        }

        /// <summary>Armour plates on every band except <paramref name="open"/>, where machinery shows.</summary>
        protected void Bare(Hull h, string id, int[] open, float bay = .5f)
        {
            var s = Simple(Plate with { BayDepth = bay }); var r = rng.Fork(id + "guts"); ulong side = r.NextU64();
            DressAll(b, h, rng.Fork(id), s, h.Z0, h.Z1, open.ToDictionary(k => k, _ => Fine ? (Style?)null : s with { Main = Surf.Mech, Plate = 0 })); if (!Fine) return;
            foreach (int k in open) if (k < 0) h.Guts(b, r, k, h.Z0, h.Z1, 4, .4f, 0); else b.Both(() => h.Guts(b, new Rng(side + (ulong)k), k, h.Z0, h.Z1, 3, .4f, .12f));
        }
        protected void Ends(Hull h) { foreach (bool bow in new[] { false, true }) h.Cap(b, bow, Surf.Hull, Surf.Mech, (.06f, .3f), (.12f, .3f), (.16f, -.6f)); }
        /// <summary>One piece of armour, plated all round.</summary>
        protected Hull Slab(string id, float busy, Surf main, params float[][] stations) { var h = Hull.FromStations(stations); var s = Simple(Plate with { Main = main, Bay = busy }); DressAll(b, h, rng.Fork(id), s, h.Z0, h.Z1); Ends(h); return h; }
        /// <summary>Six-sided block with broad shoulders and a narrower foot, bevelled at both ends.</summary>
        protected Hull Block(string id, float x, float top, float bot, float z0, float z1, float taper = .85f, float busy = .14f, Surf main = Surf.Hull)
        {
            float bev = MathF.Min(2.2f, (z1 - z0) * .2f), h = top - bot; float[] S(float z, float k) { float m = (top + bot) / 2, t = m + h / 2 * k, u = m - h / 2 * k; return [z, x * .72f * k, t, x * k, t - h * .22f, x * k, u + h * .3f, x * .74f * k, u]; }
            return Slab(id, busy, main, S(z0, .9f), S(z0 + bev, 1), S(z1 - bev, 1), S(z1, taper));
        }

        /// <summary>Drive can: heavy sleeve, bands and a short bell.</summary>
        protected void Can(float x, float y, float z, float r)
        {
            b.At(V(x, y, z), () =>
            {
                if (Detail > 1) { b.Cylinder(Surf.Dark, V(0, 0, -r * 1.7f), V(0, 0, .5f), r, 12); return; }
                b.SmoothDegrees = 35; b.Lathe(i => i is 1 or 5 ? Surf.Metal : i == 3 ? Surf.Hull : Surf.Dark, [new(r * .9f, -r * 1.7f), new(r * 1.02f, -r * 1.65f), new(r * 1.02f, -r * 1.2f), new(r * .92f, -r * 1.15f), new(r * .92f, -r * .6f), new(r * 1.05f, -r * .55f), new(r * 1.05f, r * .2f), new(r * .7f, r * .6f)], Fine ? 24 : 12);
                b.At(V(0, 0, -r * .6f), () => ShipParts.Bell(b, r * .88f, r * 1.05f, Fine ? 24 : 12));
            });
            ship.Socket("engine", V(x, y, z - r * 1.8f), -Vector3.UnitZ, r);
        }

        /// <summary>Blast frame around the hangar opening: stacked jambs, a deep lintel and lamps.</summary>
        protected void Portal(MothershipPlan p, float skin)
        {
            float w = p.GateWide, h = p.GateTall, z = skin - 1.9f;
            b.Both(() =>
            {
                b.Beam(Surf.Hull, V(w / 2 + .75f, Low + h / 2, z), V(w / 2 + .75f, Low + h / 2, skin + .1f), 1.4f, h + 2.6f, .18f);
                for (int i = 0; i < 3; i++) b.Beam(i == 1 ? Surf.Accent : Surf.Dark, V(w / 2 + .85f, Low + h * (.18f + .32f * i), z), V(w / 2 + .85f, Low + h * (.18f + .32f * i), skin + .35f), 1.1f, h * .2f, .15f);
                b.Beam(Surf.LightWhite, V(w * .3f, Low + h + 1.2f, skin), V(w * .3f, Low + h + 1.2f, skin + .16f), 1.5f, .22f, 0);
            });
            b.Beam(Surf.Hull, V(0, Low + h + .75f, z), V(0, Low + h + .75f, skin - .01f), w + .1f, 1.4f, .14f); b.Beam(Surf.Hull, V(0, Low - .7f, z), V(0, Low - .7f, skin - .01f), w + .1f, 1.3f, .14f);
        }

        protected Hull Tower(Rng r, MothershipPlan p)
        {
            float t = p.Tower, y = Low + 2 * Planner.Pitch, top = y + r.Range(4.1f, 4.7f), z1 = p.Bridge + 1.5f;
            var h = Hull.FromStations([-10.6f, t * .7f, top - .6f, t + .5f, top - 1.3f, t + .7f, y + .8f, t + 1.5f, y + .2f, t + 1.6f, y - 1.6f], [-9.2f, t * .8f, top, t + .75f, top - .8f, t + .85f, y + .8f, t + 1.6f, y + .2f, t + 1.7f, y - 1.6f], [z1 - 1.6f, t * .8f, top, t + .75f, top - .8f, t + .85f, y + .8f, t + 1.6f, y + .2f, t + 1.7f, y - 1.6f], [z1, t * .78f, top - .2f, t + .5f, top - .9f, t + .6f, y + .8f, t + 1.2f, y + .2f, t + 1.3f, y - 1.6f]);
            Bare(h, "tower", [], .3f); // thin walls: a deeper recess would reach the rooms
            Ends(h); Machinery("towerback", V(0, y + 1.6f, -10.6f), t * 1.3f, 2.4f, .6f);
            // Roof slab with a peak over the viewport
            float o = r.Range(1.1f, 2.3f); Slab("lid", .3f, Surf.Hull, [-7.5f, t * .5f, top + 1, t * .82f, top + .5f, t * .82f, top - .2f], [z1 - 3, t * .55f, top + 1.2f, t * .95f, top + .6f, t * .95f, top - .2f], [z1 + o, t * .5f, top + .5f, t * .85f, top + .2f, t * .85f, top - .15f]);
            if (Fine) b.At(V(0, top + 1, -2), () => Greebles.Patch(b, rng.Fork("roof"), t * .8f, 6, .8f));
            float s = p.Side; b.At(V(s * t * .5f, top + .8f, -4.5f), () => ShipParts.Mast(b, r.Range(5, 9))); b.At(V(-s * t * .4f, top + .8f, -4), () => ShipParts.Dish(b, r.Range(1.3f, 2)));
            return h;
        }

        /// <summary>Armour lying on the roof and along the eaves. It stays above the windows and clear of the tower.</summary>
        protected void Armour(string kind, Rng r, MothershipPlan p, float w, float roof, float keel, float h0, float front)
        {
            const float sill = 3.75f; // anything next to the tower stays below its windows
            float t = p.Tower + 1.9f, back = h0 - 1; var c = rng.Fork("armour");
            // Broken belt under the windows, whatever else is on top
            for (float z = back + 1; z < (p.ToBow ? front - 2 : -3);) { float l = MathF.Min(c.Range(4, 8), (p.ToBow ? front : -.6f) - z), drop = c.Pick(1.1f, 1.7f, 2.3f); if (z < -3 && z + l > -5.8f) drop = .9f; /* the workshop's window */ b.Tint = c.Range(.85f, 1.1f); if (l > 2 && c.Chance(.8f)) { float a = z; b.Both(() => b.Beam(Surf.Hull, V(w + .1f, -.45f - drop * .5f, a), V(w + .1f, -.45f - drop * .5f, a + l - .5f), .55f, drop, .2f)); } b.Tint = 1; z += l; }
            switch (kind)
            {
                case "terraces":
                    for (int i = 0; i < 3; i++) { float y = roof - .7f + i * 1.25f, x = w + .5f - i * 1.9f, z1 = -11.2f - i * .2f; Slab("terrace" + i, .25f, Surf.Hull, [back + i * 2.4f, x * .9f, y + 1.2f, x, y + .6f, x, y - .5f, x * .8f, y - .6f], [z1, x * .92f, y + 1.3f, x, y + .7f, x, y - .5f, x * .8f, y - .6f]); }
                    b.Both(() => b.At(V((w + t) / 2 + .3f, sill, 0), () => { float x = MathF.Max(1, (w - t) / 2 + .4f); foreach (var (a, e) in new[] { (-10.4f, -4.8f), (-4.2f, front - .4f) }) if (e - a > 2) Slab("eave" + a, .1f, Surf.Hull, [a, x * .7f, 0, x, -.5f, x, -1.7f], [e, x * .7f, -.1f, x, -.6f, x, -1.7f]); })); break;
                case "ridge":
                {
                    float up = roof + r.Range(4.5f, 7); Slab("ridge", .2f, Surf.Hull, [back - 2.5f, 1.6f, up - 2.2f, 4, up - 3.4f, w * .98f, roof + .3f, w + .5f, roof - 1, w * .8f, roof - 1.2f], [back + 2, 1.8f, up, 4.4f, up - 1.4f, w, roof + .6f, w + .6f, roof - 1, w * .8f, roof - 1.2f], [-11, 1.8f, up + .8f, 4.4f, up - .6f, w, roof + .6f, w + .6f, roof - 1, w * .8f, roof - 1.2f]);
                    b.Both(() => b.At(V((w + t) / 2 + .3f, sill, 0), () => { float x = MathF.Max(1, (w - t) / 2 + .5f); Slab("gutter", .4f, Surf.Accent, [-10, x * .6f, 0, x, -.5f, x, -1.7f], [front - 1, x * .6f, -.2f, x, -.6f, x, -1.7f]); })); break;
                }
                default:
                {
                    float up = r.Range(3, 5.2f), x = MathF.Max(w + .4f, p.Tower + 5.6f), a = back - r.Range(1, 5), e = front + (p.ToBow ? r.Range(1, 6) : 1);
                    float lift = ship.Recipe.WithPods ? .5f : 0; b.Both(() => b.At(V(x + .6f, roof + lift, 0), () => { float m = (a + e) / 2 + 3; foreach (var (z0, z1, k) in new[] { (a, m - .7f, 1f), (m, e, .82f) }) Slab("shoulder" + z0, .12f, Surf.Hull, [z0, .9f, up * k, 1.9f, up * k - 1, 2.2f, -.9f, 1.2f, -1.1f], [z1 - 2.5f, .9f, up * k, 1.9f, up * k - 1, 2.2f, -.9f, 1.2f, -1.1f], [z1, .7f, up * k - 1.6f, 1.5f, up * k - 2.3f, 1.8f, -.8f, 1.1f, -1]); }));
                    if (Fine) b.At(V(0, roof - .6f, (back - 10.6f) / 2), () => Greebles.Patch(b, rng.Fork("trench"), w * 1.5f, 9, 1.7f)); break;
                }
            }
        }

        /// <summary>Around a hangar that opens forward. Everything stays outside the doors and the way out.</summary>
        protected void Prow(string kind, Rng r, MothershipPlan p, float g, float end)
        {
            float x = MathF.Max(g, p.GateWide / 2 + 1.7f), top = Low + p.HangarTall + 1.7f, len;
            switch (kind)
            {
                case "jaws": // two halves of different length, like a bite
                    len = r.Range(5, 9); Slab("upper", .15f, Surf.Hull, [end - 12, x * .7f, top + 1.8f, x + 1, top + .6f, x + 1.2f, top - .3f, x * .8f, top - .4f], [end - 1, x * .72f, top + 2.3f, x + 1.2f, top + .8f, x + 1.4f, top - .3f, x * .8f, top - .4f], [end + len, x * .5f, top + 1.2f, x * .8f, top + .5f, x * .85f, top + .1f, x * .6f, top]);
                    Slab("lower", .3f, Surf.Accent, [end - 13, x * .8f, Low - 1.9f, x + .9f, Low - 2.3f, x + .7f, Low - 4.2f, x * .5f, Low - 5], [end + 1, x * .8f, Low - 2, x + .9f, Low - 2.4f, x + .7f, Low - 4.6f, x * .5f, Low - 5.4f], [end + len * .55f, x * .7f, Low - 3.6f, x * .8f, Low - 3.9f, x * .7f, Low - 4.6f, x * .4f, Low - 5]);
                    b.Both(() => { b.Beam(Surf.Dark, V(x + .5f, Low + 1, end - 8), V(x + .5f, Low + 1, end - .5f), 1.2f, p.HangarTall * .55f, .2f); }); break;
                case "horns":
                    len = r.Range(9, 16); float y = Low + r.Range(1.5f, 3);
                    b.Both(() => b.At(V(x + 2.6f, y, 0), () => { Block("hornroot", 2.6f, 3.2f, -3.4f, .4f, end * .55f, .95f, .3f); Block("horn", 2.3f, 2.6f, -2.8f, end * .55f + .7f, end + len, .5f); if (Fine) Greebles.Patch(b, rng.Fork("hornjoint"), 3, 1, 1); foreach (float z in new[] { 2.5f, end - 3 }) b.Beam(Surf.Dark, V(-4, 0, z), V(-1.5f, 0, z), 2.4f, 2.6f, .2f); })); break;
                default: // heavy brow in three steps, thick cheeks
                    len = r.Range(3.5f, 7); for (int i = 0; i < 3; i++) { float k = 1 - i * .16f, yy = top + .2f + i * 1.05f; Slab("visor" + i, .1f, i == 1 ? Surf.Dark : Surf.Hull, [end - 9 + i * 1.4f, x * k, yy + .9f, x * k + 1.3f, yy + .5f, x * k + 1.3f, yy - .1f, x * k, yy - .15f], [end + len - i * 2.1f, x * k * .82f, yy + .6f, x * k, yy + .3f, x * k, yy - .1f, x * k * .8f, yy - .15f]); }
                    b.Both(() => b.At(V(x + 1.2f, Low + p.HangarTall * .45f, 0), () => Block("cheek", 1.4f, p.HangarTall * .55f, -p.HangarTall * .75f, end - 11, end + 2, .7f, .3f))); break;
            }
        }

        /// <summary>Ahead of a hangar that opens to the side.</summary>
        protected void Nose(string kind, Rng r, float w, float roof, float keel, float end)
        {
            float len = r.Range(12, 20), m = (roof + keel) / 2;
            switch (kind)
            {
                case "wedge":
                    b.Beam(Surf.Mech, V(0, m, end - .5f), V(0, m, end + len * .7f), w * 1.25f, (roof - keel) * .5f, .2f);
                    Slab("brow", .12f, Surf.Hull, [end + .9f, w * .6f, roof + .5f, w * 1.02f, roof - .7f, w * 1.04f, m + .7f, w * .8f, m + .6f], [end + len * .5f, w * .5f, roof - 1, w * .86f, roof - 1.9f, w * .88f, m + .6f, w * .7f, m + .5f], [end + len, w * .2f, m + 1.5f, w * .42f, m + 1, w * .44f, m + .3f, w * .3f, m + .2f]);
                    Slab("chin", .3f, Surf.Hull, [end + .9f, w * .8f, m - .7f, w * .98f, m - .8f, w * .92f, keel + 1, w * .55f, keel], [end + len * .45f, w * .7f, m - .7f, w * .82f, m - .8f, w * .76f, keel + 1.6f, w * .45f, keel + .8f], [end + len * .8f, w * .3f, m - .8f, w * .42f, m - .9f, w * .38f, m - 1.9f, w * .2f, m - 2.4f]); Whiskers(end + len * .75f, m, w * .4f, .3f, 6, 7); break;
                case "hammer":
                {
                    b.Beam(Surf.Mech, V(0, m, end - .5f), V(0, m, end + len), w * .9f, (roof - keel) * .55f, .2f); Slab("neck", .3f, Surf.Hull, [end + 1, w * .5f, roof - .6f, w * .72f, roof - 1.6f, w * .7f, m], [end + len * .5f, w * .42f, roof - 1.4f, w * .62f, roof - 2.3f, w * .6f, m]);
                    float x = w + r.Range(3, 7), z = end + len * .55f; Slab("head", .14f, Surf.Hull, [z, x * .8f, roof - 1.2f, x, roof - 2.6f, x, keel + 2.6f, x * .8f, keel + 1.6f], [z + 5, x * .84f, roof - .6f, x * 1.04f, roof - 2.2f, x * 1.04f, keel + 2, x * .84f, keel + 1], [z + 9, x * .78f, roof - 2.4f, x * .95f, roof - 3.4f, x * .95f, keel + 3, x * .78f, keel + 2.2f]);
                    b.Beam(Surf.Dark, V(0, m, z + 8), V(0, m, z + 9.8f), x * 1.7f, 1.1f, .1f); for (int i = -3; i <= 3; i++) b.Beam(Surf.Window, V(i * x * .22f, m, z + 9.7f), V(i * x * .22f, m, z + 9.9f), 1.2f, .4f, 0); break;
                }
                case "split":
                    b.Beam(Surf.Mech, V(0, m, end - .5f), V(0, m, end + len * .55f), w * .8f, (roof - keel) * .7f, .15f); Machinery("cleft", V(0, m, end + len * .55f), w * .7f, 5, 1.4f, true);
                    b.Both(() => b.At(V(w * .6f, 0, 0), () => { Block("prong", w * .34f, roof - .2f, keel + .8f, end + .8f, end + len, .55f); b.Beam(Surf.Accent, V(-w * .33f, m, end + 3), V(-w * .33f, m, end + len - 3), .3f, 1.2f); })); b.Cylinder(Surf.Metal, V(0, m, end), V(0, m, end + len + 4), .5f, 12); b.Cylinder(Surf.Dark, V(0, m, end + len * .4f), V(0, m, end + len * .75f), 1.1f, 14); break;
                default:
                {
                    float z = end + .9f; for (int i = 0; i < 4; i++) { float k = 1.04f - i * .15f, l = len * (.34f - i * .03f); float[] S(float q, float e) => [q, w * .55f * k * e, m + (roof - m + .4f) * k * e, w * k * e, m + (roof - m - 1.4f) * k * e, w * k * e, m - (m - keel - 1.6f) * k * e, w * .55f * k * e, m - (m - keel) * k * e]; Slab("ring" + i, .06f, i == 2 ? Surf.Accent : Surf.Hull, S(z, .95f), S(z + .8f, 1), S(z + l - 1, 1), S(z + l, i == 3 ? .6f : .92f)); b.Beam(Surf.Mech, V(0, m, z + l - .5f), V(0, m, z + l + 1.4f), w * k * 1.2f, (roof - keel) * k * .55f, .2f); z += l + .9f; }
                    break;
                }
            }
        }

        protected void Whiskers(float z, float y, float w, float h, int n, float len) { var r = rng.Fork("whiskers"); for (int i = 0; i < n; i++) { float x = r.Range(-w, w), yy = y + r.Range(-h, h), l = len * r.Range(.4f, 1); b.Cylinder(Surf.Dark, V(x, yy, z - 3), V(x, yy, z + l * .3f), .28f, 8); b.Cylinder(Surf.Metal, V(x, yy, z), V(x, yy, z + l), .12f, 6); } }

        /// <summary>Around the passage between house and engine.</summary>
        protected void Middle(string kind, Rng r, float back, float front)
        {
            float y = Low + 1.4f, len = front - back; var c = rng.Fork("middle");
            // The passage runs through a gallery of pipes
            foreach (float s in new[] { -1f, 1f }) foreach (float v in new[] { -1.2f, 0, 1.2f }) b.Cylinder(v == 0 ? Surf.Dark : Surf.Metal, V(s * 2.1f, y + v, back - 1), V(s * 2.1f, y + v, front + 1), v == 0 ? .4f : .26f, 10);
            for (int i = 0; i < (int)(len / 5); i++) { float z = back + (i + .5f) * 5; b.Both(() => b.Beam(Surf.Dark, V(1.9f, y, z - .4f), V(1.9f, y, z + .4f), 1.3f, 4.4f, .2f)); b.Beam(Surf.Dark, V(0, y + 2.2f, z - .4f), V(0, y + 2.2f, z + .4f), 4.8f, .7f, .2f); b.Beam(Surf.Dark, V(0, y - 2.2f, z - .4f), V(0, y - 2.2f, z + .4f), 4.8f, .7f, .2f); }
            switch (kind)
            {
                case "keel":
                {
                    float d = r.Range(3.5f, 6), w = r.Range(5, 7); Slab("keel", .3f, Surf.Hull, [back - 7, w * .8f, y - 2.7f, w, y - 3.2f, w * .8f, y - 2.6f - d, w * .3f, y - 3.4f - d], [back + len * .5f, w * .8f, y - 2.7f, w, y - 3.2f, w * .8f, y - 2.9f - d, w * .3f, y - 3.8f - d], [front + 9, w * .7f, y - 3.4f, w * .9f, y - 3.8f, w * .7f, y - 2.8f - d, w * .25f, y - 3.2f - d]);
                    float a = back + 1; while (a < front - 4) { float l = MathF.Min(c.Range(6, 11), front - 1 - a), k = c.Range(3.4f, 5); if (l > 3) Slab("spine" + a, .2f, c.Chance(.25f) ? Surf.Accent : Surf.Hull, [a, k * .5f, y + 4.2f, k, y + 3, k, y + 1.9f], [a + l - .8f, k * .5f, y + 4.4f, k, y + 3.2f, k, y + 1.9f]); a += l; }
                    break;
                }
                case "outriggers":
                {
                    float x = r.Range(8, 12), t = r.Range(2.6f, 3.6f), mid = back + len * r.Range(.42f, .58f), v = r.Range(-1.5f, 1.5f);
                    b.Both(() => { b.At(V(x, y + v, 0), () => { Block("aftbeam", 2.3f, t, -t, back - 5, mid - .6f, .95f, .3f); Block("forebeam", 2, t * .8f, -t * .8f, mid + .6f, front + 5, .7f); b.Beam(Surf.Mech, V(0, 0, mid - 1.5f), V(0, 0, mid + 1.5f), 3, t * 1.2f, .2f); }); for (int i = 0; i < 4; i++) { float z = back + len * (i + .5f) / 4; b.Beam(Surf.Dark, V(2.4f, y, z), V(x - 1.5f, y + v, z), 1.8f, 1.4f, .2f); b.Beam(Surf.Metal, V(2.4f, y + 2, z + 2), V(x - 1.5f, y + v + 1, z - 1), .5f, .5f); } }); break;
                }
                case "carousel": // a wheel of stores that stopped turning years ago
                {
                    int n = r.Int(6, 9); float rad = r.Range(8, 11), z = back + len * r.Range(.4f, .6f), l = MathF.Min(len * .55f, r.Range(13, 19)); foreach (float q in new[] { z - l * .32f, z + l * .32f }) b.At(V(0, y, q), () => { b.ArcBand(Surf.Dark, rad - 2.6f, .9f, 1.3f, 0, 360, 36); b.ArcBand(Surf.Metal, 3.4f, 1, 1.8f, 0, 360, 20); });
                    for (int i = 0; i < n; i++) { bool gone = c.Chance(.12f); b.With(Matrix4x4.CreateRotationZ(MathF.Tau * (i + .5f) / n) * Matrix4x4.CreateTranslation(0, y, z), () => { b.Beam(Surf.Dark, V(0, 3, -l * .32f), V(0, rad - 2, -l * .32f), .9f, .9f); b.Beam(Surf.Dark, V(0, 3, l * .32f), V(0, rad - 2, l * .32f), .9f, .9f); if (!gone) b.At(V(0, rad, 0), () => Block("store" + i % 3, rad * MathF.PI / n * .84f, 1.9f, -1.9f, -l / 2, l / 2, .9f, .25f, i % 4 == 1 ? Surf.Accent : Surf.Hull)); }); }
                    break;
                }
                default:
                {
                    int n = Math.Max(2, (int)(len / 9)); float step = len / n, x = r.Range(5.5f, 7.5f), h = r.Range(3.4f, 4.8f); b.Beam(Surf.Mech, V(0, y - 2.9f, back), V(0, y - 2.9f, front), 6, 1.2f, .2f); b.Beam(Surf.Mech, V(0, y + 2.9f, back), V(0, y + 2.9f, front), 6, 1.2f, .2f);
                    for (int i = 0; i < n; i++) foreach (float s in new[] { -1f, 1f }) { if (c.Chance(.12f)) continue; float z = back + step * i + .7f, q = c.Range(.8f, 1.1f); b.Tint = c.Range(.85f, 1.12f); b.At(V(s * x, y, 0), () => Block($"magazine{i}{s}", 3, h * q, -h * q, z, z + step - 1.4f, .92f, .35f, c.Chance(.2f) ? Surf.Accent : Surf.Hull)); b.Tint = 1; }
                    break;
                }
            }
        }

        protected void Stern(string kind, Rng r, float e0, float e1)
        {
            float half = MothershipPlan.EngineHalf, top = Low + MothershipPlan.EngineTall, w = half + 1.5f, m = Low + MothershipPlan.EngineTall / 2, z0 = e0 - 1.6f, z1 = e1 + 1.6f;
            // Reactor block: machinery with a lid and a sole that overhang it
            Hull Reactor(float x, float up, float down)
            {
                var h = Hull.FromStations([z0, x * .8f, top + 1 + up, x, top + .3f + up, x, m + 1, x * .97f, m - 1, x, Low - .9f - down, x * .7f, Low - 1.7f - down], [z1, x * .8f, top + 1 + up, x, top + .3f + up, x, m + 1, x * .97f, m - 1, x, Low - .9f - down, x * .7f, Low - 1.7f - down]); Bare(h, "reactor", [1, 3, Hull.Bottom]); Ends(h);
                foreach (var (a, e, k) in new[] { (z0 - 1.2f, z0 + 8.5f, 1.05f), (z0 + 9.4f, z1 + 1.5f, .96f) }) { Slab("lid" + a, .2f, Surf.Hull, [a, x * .7f * k, top + 2.2f + up, x * k + .5f, top + 1 + up, x * k + .7f, top - .8f + up, x * .8f, top - .9f + up], [e, x * .7f * k, top + 2 + up, x * k + .5f, top + .9f + up, x * k + .7f, top - .8f + up, x * .8f, top - .9f + up]); }
                Slab("sole", .3f, Surf.Hull, [z0 - .8f, x * .8f, Low - .7f - down, x + .5f, Low - 1 - down, x * .9f, Low - 2.4f - down, x * .5f, Low - 2.9f - down], [z1 + .6f, x * .8f, Low - .7f - down, x + .5f, Low - 1 - down, x * .9f, Low - 2.2f - down, x * .5f, Low - 2.7f - down]); return h;
            }
            switch (kind)
            {
                case "bank":
                {
                    Reactor(w, 0, 0); int n = r.Int(4, 6); float x = r.Range(13, 18); Slab("bank", .2f, Surf.Hull, [z0 - 5, x * .9f, m + 3, x, m + 2, x, m - 2.4f, x * .9f, m - 3.4f], [z0 + 3, x * .94f, m + 3.6f, x * 1.03f, m + 2.4f, x * 1.03f, m - 2.8f, x * .94f, m - 3.8f], [z0 + 9, x * .7f, m + 2.6f, x * .8f, m + 1.6f, x * .8f, m - 2, x * .7f, m - 2.8f]); Machinery("bank", V(0, m, z0 - 5), x * 1.7f, 5, 1);
                    for (int i = 0; i < n; i++) Can((i - (n - 1) / 2f) * x * 1.8f / n, m - .2f, z0 - 5.4f, MathF.Min(2.5f, x * .8f / n)); break;
                }
                case "cross":
                {
                    Reactor(w, 0, 0); Can(0, m, z0, 2.4f); float x = r.Range(10.5f, 14), y = r.Range(6, 9), l = r.Range(12, 18), pr = r.Range(2.4f, 3.1f), a = e0 - r.Range(2, 7);
                    foreach (float v in new[] { -1f, 1f }) { b.Both(() => { b.At(V(x, m + v * y, 0), () => { Block("pod" + v, pr, pr, -pr, a, a + l, .7f, .2f, v > 0 ? Surf.Hull : Surf.Accent); }); b.Beam(Surf.Dark, V(w - .5f, m + v * 2.5f, e0 + 5), V(x - pr * .6f, m + v * y * .92f, e0 + 4), 3.4f, 1.8f, .2f); }); foreach (float s in new[] { -1f, 1f }) Can(s * x, m + v * y, a, pr * .75f); } break;
                }
                case "keep":
                {
                    float up = r.Range(4, 7), dn = r.Range(2, 5); Reactor(w + 1, up, dn); float q = (top - Low + up + dn) / 4.6f, c = m + (up - dn) / 2; foreach (float v in new[] { -1f, 0, 1 }) { Can(-3.3f, c + v * q * 1.45f, z0, MathF.Min(2.6f, q * .68f)); Can(3.3f, c + v * q * 1.45f, z0, MathF.Min(2.6f, q * .68f)); }
                    b.Both(() => b.At(V(w + 2, c, 0), () => Block("buttress", 1.5f, q * 1.6f, -q * 1.9f, z0 + 2, z1 - 3, .8f, .3f))); break;
                }
                default:
                {
                    Reactor(w, 0, 0); float rad = r.Range(3.3f, 4), l = r.Range(9, 13);
                    b.Both(() => { foreach (float v in new[] { -1f, 1f }) { var o = V(w - .6f, m + v * (rad + .5f), 0); b.Tank(v > 0 ? Surf.Hull : Surf.Accent, o + V(0, 0, z0 - 1), o + V(0, 0, z0 + l), rad, Fine ? 26 : 10); foreach (float q in new[] { .2f, .5f, .8f }) b.At(o + V(0, 0, z0 + l * q), () => b.ArcBand(Surf.Dark, rad + .02f, .5f, 1, 0, 360, 26)); } });
                    foreach (float s in new[] { -1f, 1f }) foreach (float v in new[] { -1f, 1f }) Can(s * (w - .6f), m + v * (rad + .5f), z0 - rad * .4f, rad * .8f); Can(0, m, z0, 2); break;
                }
            }
        }

        protected void Gear(string kind, Rng r, MothershipPlan p, float roof, float h0, float e0, float e1)
        {
            float top = Low + MothershipPlan.EngineTall + 1.6f, zm = (h0 + e1) / 2, w = MothershipPlan.EngineHalf + 1.5f, size = r.Range(8, 14);
            switch (kind)
            {
                case "radiators": // racks of plates, some missing
                {
                    int n = r.Int(4, 6); var c = rng.Fork("plates"); float lean = r.Range(-.5f, .5f), z = e0 + 1; b.Both(() => { b.Beam(Surf.Dark, V(3, top + .5f, z), V(3, top + .5f, z + n * 2.3f), 1.4f, 1, .2f); });
                    for (int i = 0; i < n; i++) { float a = z + 1 + i * 2.3f, l = size * c.Range(.65f, 1); if (c.Chance(.12f)) continue; b.Both(() => b.With(Matrix4x4.CreateRotationZ(-.25f) * Matrix4x4.CreateTranslation(3, top + .4f, a), () => { b.Beam(Surf.Dark, V(0, 0, 0), V(0, l, lean * l * .3f), 5, .4f, .2f); b.Beam(Surf.Accent, V(0, l - .5f, lean * l * .28f), V(0, l + .4f, lean * l * .31f), 5.3f, .6f, .2f); b.Beam(Surf.Metal, V(-1.6f, 0, .1f), V(-1.6f, l * .96f, lean * l * .3f + .1f), .4f, .6f); b.Beam(Surf.Metal, V(1.6f, 0, .1f), V(1.6f, l * .96f, lean * l * .3f + .1f), .4f, .6f); })); }
                    break;
                }
                case "pontoons": // outboard and low, along the engine and the passage
                {
                    float x = r.Range(13, 18), y = Low - r.Range(3, 6), a = e0 + 2, e = MathF.Min(e1 + r.Range(8, 18), h0 - 6);
                    b.Both(() => { b.At(V(x, y, 0), () => { Block("pontoon", 2.7f, 2.4f, -2.4f, a, e, .55f, .25f); b.Beam(Surf.Accent, V(0, 2.5f, a + 3), V(0, 2.5f, e - 4), 1.4f, .5f, .2f); }); foreach (float z in new[] { e0 + 5, e1 - 1 }) b.Beam(Surf.Hull, V(w - .5f, Low + 1.5f, z), V(x - 1, y + 1, z), 3, 1.6f, .25f); }); break;
                }
                case "masts":
                {
                    int n = r.Int(3, 5); var c = rng.Fork("masts"); for (int i = 0; i < n; i++) { float z = e0 + 2 + i * 12f / n, x = c.Range(-5, 5); b.At(V(x, top + .3f, z), () => ShipParts.Mast(b, size * c.Range(.7f, 1.3f))); }
                    b.At(V(0, Low - 2, e0 + 7), () => { b.With(Matrix4x4.CreateRotationZ(MathF.PI), () => { b.Block(Surf.Hull, Vector3.Zero, 5, 2.4f, 6, .5f); b.At(V(0, 2.4f, 0), () => ShipParts.Dish(b, r.Range(3, 4.5f))); }); }); break;
                }
                default: // slab fins in an X or upright, on the engine block
                {
                    float a = r.Range(.35f, 1.1f); b.Both(() => { foreach (float v in new[] { 1f, -1f }) { float k = v > 0 ? 1 : r.Fork("low").Range(.45f, .9f); var d = V(MathF.Sin(a), MathF.Cos(a) * v, 0); var root = V(w - 1.5f, v > 0 ? top - .5f : Low - 1, e0 + 7); var n = Vector3.Normalize(V(d.Y, -d.X, 0)); b.Blade(Surf.Hull, n, (root + V(0, 0, 5), root - V(0, 0, 6), 1.5f), (root + d * size * k + V(0, 0, 0), root + d * size * k - V(0, 0, 7.5f), 1)); b.Blade(Surf.Accent, n, (root + d * (size * k + .3f) + V(0, 0, .2f), root + d * (size * k + .3f) - V(0, 0, 7.8f), 1.2f), (root + d * (size * k + 1.8f) - V(0, 0, 1), root + d * (size * k + 1.8f) - V(0, 0, 7.6f), 1)); } }); break;
                }
            }
        }
    }
}
