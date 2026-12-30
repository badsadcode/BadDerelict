using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

/// <summary>
/// A home that would rather be a warship. Knife-edged hull, everything swept forward, blades where other yards put cargo.
/// The seed decides which way the hangar opens and what the nose, middle, stern and wings look like.
/// </summary>
public sealed partial class Kestrane
{
    private const string Running = "runner", Dreading = "dreadnought";
    public override IReadOnlyList<string> Designs(ShipClass c) => c switch { ShipClass.Freighter => [Running, Mothership], ShipClass.Warship => [Dreading, Mothership], ShipClass.Vehicle => Vehicles, _ => [] };
    /// <summary>A plain seed still gives a runner or a dreadnought. The mothership has to be asked for.</summary>
    public override IReadOnlyList<string> SeedDesigns(ShipClass c) => c switch { ShipClass.Freighter => [Running], ShipClass.Warship => [Dreading], ShipClass.Vehicle => Vehicles, _ => [] };
    protected override ShipModel BuildDesign(ShipRecipe r) => r.Design != Mothership ? base.BuildDesign(r) : r.Class == ShipClass.Warship ? new Raptor(r).Build() : new Eyrie(r).Build();

    private class Eyrie(ShipRecipe recipe, string[]? names = null) : MothershipYard(recipe, Paint(new Rng(recipe.Seed).Fork("kestranepaint")).WithWalls(0x7C848C, 0x24282E, 0x5E1A1E), names ?? Christened, 13)
    {
        protected override PodShape PodShape => new(PodShape.Octagon(1.48f, .46f), [(3, .7f), (3.35f, .5f)], false, b =>
        {
            foreach (float s in new[] { -1f, 1f }) { b.Blade(Surf.Accent, Vector3.UnitY, (V(s * 1.4f, 0, 2.3f), V(s * 1.4f, 0, .9f), .16f), (V(s * 1.52f, 0, 1.9f), V(s * 1.52f, 0, 1.3f), .06f)); b.Beam(Surf.GlowSoft, V(s * .5f, 1.44f, 1.7f), V(s * .5f, 1.44f, 2.3f), .08f, .08f, 0); }
            b.Blade(Surf.Accent, Vector3.UnitX, (V(0, 1.4f, 2.3f), V(0, 1.4f, .9f), .16f), (V(0, 1.53f, 1.9f), V(0, 1.53f, 1.2f), .06f));
        });

        private static readonly string[] Christened =
        [
            "Plausible Deniability", "Just Visiting", "Prior Engagement", "Polite Refusal", "Uninvited", "Second Warning", "Nothing Personal", "Final Draft", "Short Notice", "Sharp Practice", "Unlisted Number", "House Call",
            "Good Neighbours", "Strongly Worded", "Exit Interview", "Ask Nicely",
        ];
        protected static readonly Style Skin = Sleek with { Panel = 4.8f, PlateHeight = .11f, Gap = .06f, BayDepth = .5f, Bay = .1f, Vent = .09f };

        protected override void Shape()
        {
            string gate = Choose("hangar", "bow", "port", "starboard"), nose = gate == "bow" ? Choose("nose", "talons", "shears", "fangs") : Choose("nose", "needle", "fork", "manta", "hatchet"), waist = Choose("middle", "spine", "outriggers", "cells", "ribs"), stern = Choose("stern", "wedge", "claw", "stack", "fan"), wings = Choose("wings", "swept", "canted", "cross", "keel", "crown");
            var r = rng.Fork("proportions"); var p = Plan(r, gate, r.Range(32, 44));

            // Two slopes meeting in a sharp chine; the windows sit in the upper one
            float w = (p.House + .45f) / .87f + r.Range(.3f, 1.2f), roof = Low + r.Range(7.6f, 8.6f), keel = Low - r.Range(2.4f, 3.6f), h0 = MothershipPlan.Aft - .8f, end = p.HangarLen + 1.6f;
            float[] S(float z, float x, float t, float u) => [z, x * .34f, t, x * .87f, 3.05f + (t - roof) * .5f, x, -.3f, x * .87f, Low - .7f + (u - keel) * .5f, x * .4f, u];
            float skin; Hull house; float gw = (p.HangarHalf + .45f) / .87f + .3f;
            if (p.ToBow)
            {
                house = Hull.FromStations(S(h0 - 6, w * .62f, roof - 1.8f, keel + 1.4f), S(h0, w, roof, keel), S(.6f, w, roof, keel), S(9, MathF.Max(gw, w * .86f), roof - .3f, keel + .4f), S(end, gw, roof - .6f, keel + .8f)); skin = end + .4f;
                Plated(house, "house"); Ends(house, false); house.Cap(b, true, Surf.Hull, Surf.Dark, (.04f, .25f)); AtGate(p, skin, () => Portal(p, skin, 1.7f)); Prow(nose, r, p, gw, roof, end);
            }
            else
            {
                house = Hull.FromStations(S(h0 - 6, w * .62f, roof - 1.8f, keel + 1.4f), S(h0, w, roof, keel), S(end, w, roof, keel)); skin = Flank(house, p, 5); Plated(house, "house"); Ends(house, false);
                AtGate(p, skin, () => Portal(p, skin, w * .13f + 1.2f)); Nose(nose, r, w, roof, keel, end, S);
            }
            // Blade along the chine, ending before a hangar in the flank
            float c1 = p.ToBow ? r.Range(2, 9) : -1.2f, reach = r.Range(1.6f, 4); float stop = ship.Recipe.WithPods ? -7.4f : -99; b.Both(() => { b.Blade(Surf.Dark, Vector3.UnitY, (V(w - 1.2f, -.35f, c1), V(w - 1.2f, -.35f, MathF.Max(h0 + 1, stop)), .85f), (V(w + reach, -.6f, c1 + (p.ToBow ? 4 : 0)), V(w + reach, -.6f, MathF.Max(c1 - 9, stop)), .25f)); }); // ends ahead of escape pods

            var tower = Tower(r, p); float e1 = p.EngineFront, e0 = e1 - MothershipPlan.EngineLen;
            Middle(waist, r, e1, h0 - 5); Stern(stern, r, e0, e1); Wings(wings, r, e0, e1, h0);
            if (Fine) b.At(V(0, roof - .15f, (h0 - 11) / 2), () => Greebles.Patch(b, rng.Fork("spine"), w * .5f, 8, .9f));
            if (Detail < 2) FlankMarking(b, house, $"K-{Number}", -17, -2.2f, 1.3f, .2f);
            ship.NavLights(V(w + .1f, -.3f, h0 + .3f), .4f);
            Rooms(p, house, tower, skin, V(.82f, .9f, 1));
        }

        protected void Plated(Hull h, string id, Surf main = Surf.Hull, bool stripe = true, float bay = .4f)
        {
            var s = Simple(Skin with { Main = main, BayDepth = bay }); DressAll(b, h, rng.Fork(id), s, h.Z0, h.Z1, stripe && main == Surf.Hull ? new() { [Hull.Top] = s with { Main = Surf.Accent, AltChance = 0 }, [Hull.Bottom] = s with { Bay = Fine ? .8f : 0 } } : null);
        }
        protected void Ends(Hull h, bool bow = true, bool stern = true) { if (stern) h.Cap(b, false, Surf.Dark, Surf.Mech, (.08f, .3f), (.14f, -.7f)); if (bow) h.Cap(b, true, Surf.Metal, Surf.Dark, (.12f, .15f)); }
        /// <summary>Six-point blade section: ridge, shoulder, chine, shoulder, keel.</summary>
        protected static float[] Edge(float z, float x, float y, float h, float bias = 1) => [z, x * .22f, y + h, x * .66f, y + h * .62f, x, y, x * .62f, y - h * .7f * bias, x * .2f, y - h * bias];
        protected void Slot(float x, float y, float z, float w, float h) { float l = MathF.Min(w, h) * 1.1f; if (Detail < 2) b.At(V(x, y, z), () => ShipParts.SlotThruster(b, w, h, l, Fine ? 4 : 0)); else b.Beam(Surf.Dark, V(x, y, z - l), V(x, y, z), w, h); ship.Socket("engine", V(x, y, z - l), -Vector3.UnitZ, h / 2); }

        /// <summary>Angular frame around the hangar opening, deep enough to reach back into a sloping flank.</summary>
        protected void Portal(MothershipPlan p, float skin, float deep)
        {
            float w = p.GateWide, h = p.GateTall, z = skin - deep;
            b.Both(() =>
            {
                b.Beam(Surf.Dark, V(w / 2 + .5f, Low + h / 2, z), V(w / 2 + .5f, Low + h / 2, skin + .05f), .95f, h + 1.4f, .3f);
                b.Beam(Surf.Accent, V(w / 2 + .75f, Low + h * .52f, z), V(w / 2 + .75f, Low + h * .52f, skin + .4f), .7f, h * .62f, .3f); b.Beam(Surf.LightWhite, V(w / 2 + .5f, Low + .7f, skin), V(w / 2 + .5f, Low + .7f, skin + .12f), .22f, 1, 0); b.Beam(Surf.LightWhite, V(w / 2 + .5f, Low + h - .6f, skin), V(w / 2 + .5f, Low + h - .6f, skin + .12f), .22f, 1, 0);
            });
            b.Beam(Surf.Dark, V(0, Low + h + .42f, z), V(0, Low + h + .42f, skin - .01f), w + .1f, .8f, .1f); b.Beam(Surf.Dark, V(0, Low - .42f, z), V(0, Low - .42f, skin - .01f), w + .1f, .8f, .1f);
        }

        /// <summary>Low blister with the bridge in it. Cheek blades and a brow lean forward over the viewport.</summary>
        protected Hull Tower(Rng r, MothershipPlan p)
        {
            float t = p.Tower, y = Low + 2 * Planner.Pitch, top = y + r.Range(3.8f, 4.7f), z1 = p.Bridge + 1.5f; float[] S(float z, float k, float lift) => [z, t * .45f * k, top + lift, (t + .65f) * k, y + 3.25f + lift, (t + 1.3f) * k, y + .4f, (t + 2.4f) * k, y - 1.8f];
            var h = Hull.FromStations(S(-17, .5f, -2.4f), S(-9.3f, 1, 0), S(z1 - 4, 1, 0), S(z1, .985f, -.25f)); Plated(h, "tower", bay: .25f); // thin walls: a deeper recess would reach the rooms
            h.Cap(b, false, Surf.Hull, Surf.Mech, (.1f, .15f), (.15f, -.25f)); h.Cap(b, true, Surf.Hull, Surf.Hull, (.04f, .12f));
            float o = r.Range(2, 4.5f); b.Blade(Surf.Accent, Vector3.UnitY, (V(-t * .8f, y + 3.35f, z1 + o * .4f), V(-t * .8f, y + 3.35f, z1 - 4), .3f), (V(0, y + 3.7f, z1 + o), V(0, y + 3.7f, z1 - 4), .5f), (V(t * .8f, y + 3.35f, z1 + o * .4f), V(t * .8f, y + 3.35f, z1 - 4), .3f));
            b.Both(() => b.Blade(Surf.Dark, Vector3.UnitX, (V(t + .75f, y - .8f, z1 + .8f), V(t + .75f, y - .8f, z1 - 1.4f), .5f), (V(t + .55f, y + 3.1f, z1 + o), V(t + .55f, y + 3.1f, z1 - 1.4f), .4f)));
            float f = r.Range(3, 6); b.Blade(Surf.Hull, Vector3.UnitX, (V(0, top - .3f, -3), V(0, top - .3f, -9.5f), .7f), (V(0, top + f, -8), V(0, top + f, -11.5f), .25f)); b.Blade(Surf.Accent, Vector3.UnitX, (V(0, top + f + .05f, -7.9f), V(0, top + f + .05f, -11.7f), .4f), (V(0, top + f + 1, -9), V(0, top + f + 1, -12), .15f));
            b.At(V(p.Side * t * .5f, top - .4f, -6), () => ShipParts.Mast(b, r.Range(3, 5))); return h;
        }

        /// <summary>Around a hangar that opens forward. Everything stays outside the doors and the way out.</summary>
        protected void Prow(string kind, Rng r, MothershipPlan p, float g, float roof, float end)
        {
            float x = MathF.Max(g, p.GateWide / 2 + 1.7f), top = Low + p.HangarTall + 2, len = r.Range(9, 17);
            switch (kind)
            {
                case "talons":
                    b.Both(() =>
                    {
                        b.At(V(x + 2.4f, -.6f, 0), () => { var h = Hull.FromStations(Edge(-9, .5f, .2f, 1), Edge(-3, 1.9f, 0, 2.3f), Edge(end - 2, 2.2f, 0, 2.7f), Edge(end + len * .45f, 1.7f, -.2f, 2)); Plated(h, "talon"); Ends(h); var tip = Hull.FromStations(Edge(end + len * .45f + .5f, 1.6f, -.2f, 1.9f), Edge(end + len, .12f, -.7f, .15f)); Plated(tip, "tip", Surf.Accent); Ends(tip); });
                        b.Blade(Surf.Hull, Vector3.UnitY, (V(g - 2, -.5f, end - 1), V(g - 2, -.5f, 1), 1.5f), (V(x + 2, -.6f, end + 2), V(x + 2, -.6f, 2), 1.1f));
                    }); break;
                case "shears": // flat blades that close in front, above and below the way out
                    b.Both(() =>
                    {
                        b.Blade(Surf.Hull, Vector3.UnitY, (V(x * .35f, top + .5f, end - 2), V(x * .35f, top + .5f, end - 14), 1.5f), (V(x + 1.5f, top, end + len * .4f), V(x + 1.5f, top, end - 9), 1.3f), (V(x + 2.8f, top - .3f, end + len), V(x + 2.8f, top - .3f, end + len * .3f), .4f));
                        b.Blade(Surf.Accent, Vector3.UnitY, (V(x * .3f, Low - 2.6f, end - 1), V(x * .3f, Low - 2.6f, end - 12), 1.2f), (V(x + 1.2f, Low - 2.8f, end + len * .3f), V(x + 1.2f, Low - 2.8f, end - 8), 1.1f), (V(x + 2.4f, Low - 3, end + len * .75f), V(x + 2.4f, Low - 3, end + len * .2f), .35f));
                        b.Blade(Surf.Dark, Vector3.UnitX, (V(x + 1.1f, Low - 2.6f, end + 1), V(x + 1.1f, Low - 2.6f, end - 7), .8f), (V(x + 1.1f, top, end + 2), V(x + 1.1f, top, end - 7), .8f));
                    }); break;
                default: // a beak over the doors and two short tusks below
                {
                    var h = Hull.FromStations([end - 10, 1.6f, top + 1, x * .8f, top + .3f, x * 1.02f, top - .7f, x * .8f, top - .9f], [end + 1, 1.6f, top + 1.5f, x * .8f, top + .9f, x * 1.04f, top - .2f, x * .8f, top - .2f], [end + len * .7f, .1f, top - .2f, x * .1f, top - .3f, x * .16f, top - .5f, x * .1f, top - .6f]); Plated(h, "beak"); Ends(h);
                    b.Both(() => b.At(V(x + .8f, Low - 1.2f, 0), () => { var t = Hull.FromStations(Edge(end - 9, .5f, 0, .9f), Edge(end - 3, 1.5f, 0, 1.9f), Edge(end + 2, 1.3f, 0, 1.6f), Edge(end + len * .6f, .1f, .5f, .12f)); Plated(t, "tusk", Surf.Accent); Ends(t); b.Beam(Surf.Dark, V(-3.4f, 1.4f, end - 5), V(-.6f, .1f, end - 4), 4, 1.3f, .3f); })); break;
                }
            }
        }

        /// <summary>Ahead of a hangar that opens to the side.</summary>
        protected void Nose(string kind, Rng r, float w, float roof, float keel, float end, Func<float, float, float, float, float[]> S)
        {
            float len = r.Range(15, 26), m = -.5f;
            float[] Tip(float z, float k = 1) => [z, .1f * k, m + .3f * k, .25f * k, m + .2f * k, .35f * k, m, .25f * k, m - .2f * k, .1f * k, m - .3f * k];
            switch (kind)
            {
                case "needle": { var h = Hull.FromStations(S(end, w, roof, keel), [end + len * .4f, w * .2f, roof - 1.6f, w * .5f, 1.6f, w * .62f, -.4f, w * .5f, -2.6f, w * .2f, keel + 1.4f], Tip(end + len)); Plated(h, "nose"); Ends(h, true, false); b.Cylinder(Surf.Metal, V(0, m, end + len - .3f), V(0, m, end + len + 4), .09f, 6); break; }
                case "fork":
                    House(S(end + 3.5f, w * .88f, roof - 1, keel + .7f)); Machinery("fork", V(0, m, end + 3.6f), w * .8f, 5, 1.2f, true); float x = w * .56f;
                    b.Both(() => b.At(V(x, m, 0), () => { var h = Hull.FromStations(Edge(end - 1, 3.4f, .1f, 3.6f), Edge(end + len * .4f, 2.7f, 0, 2.7f), Edge(end + len, .1f, -.6f, .12f)); Plated(h, "prong"); Ends(h); })); b.Beam(Surf.Dark, V(-x, m, end + len * .32f), V(x, m, end + len * .32f), 2.4f, .8f, .3f); break;
                case "manta": // the whole front becomes a wing
                {
                    House(S(end + 1, w * .97f, roof - .3f, keel + .2f)); float o = w + r.Range(4, 9); var h = Hull.FromStations([end + 1, w * .3f, roof - .4f, w * .8f, 2.4f, w * .95f, -.3f, w * .7f, -3.2f, w * .3f, keel + .6f], [end + len * .45f, w * .22f, roof - 2, o * .6f, 1, o, -.4f, o * .6f, -1.9f, w * .22f, keel + 2], [end + len * .62f, w * .18f, roof - 2.8f, o * .5f, .7f, o * .96f, -.4f, o * .5f, -1.6f, w * .18f, keel + 2.6f], Tip(end + len)); Plated(h, "nose"); Ends(h); break;
                }
                default: // a tall blade standing on the centreline
                {
                    var h = Hull.FromStations(S(end, w, roof, keel), S(end + 4, w * .7f, roof - 1, keel + 1), [end + len * .55f, .8f, 2, 2.6f, 1, 3.2f, -.4f, 2.6f, -2, .8f, -3.4f]); Plated(h, "nose"); Ends(h, true, false); float up = r.Range(2, 4.5f), dn = r.Range(3, 6), tip = end + len;
                    b.Blade(Surf.Hull, Vector3.UnitX, (V(0, m, tip - 3), V(0, m, end + 3), 2.4f), (V(0, roof, tip - 1.5f), V(0, roof, end + len * .55f), 1.1f), (V(0, roof + up, tip + 2), V(0, roof + up, end + len * .8f), .3f)); b.Blade(Surf.Hull, Vector3.UnitX, (V(0, m, tip - 3), V(0, m, end + 3), 2.4f), (V(0, keel, tip - .5f), V(0, keel, end + len * .5f), 1.2f));
                    b.Blade(Surf.Accent, Vector3.UnitX, (V(0, keel - .1f, tip), V(0, keel - .1f, end + len * .48f), 1.5f), (V(0, keel - dn, tip + 4), V(0, keel - dn, end + len * .85f), .3f)); b.Both(() => b.Beam(Surf.Accent, V(.9f, m + .6f, end + 4), V(.75f, m + .6f, tip - 5), .7f, .7f, .3f)); break;
                }
            }
            void House(float[] front) { var h = Hull.FromStations(S(end, w, roof, keel), front); Plated(h, "collar"); Ends(h, true, false); }
        }

        /// <summary>Around the passage between house and engine. There is always a spine; the seed decides how much more.</summary>
        protected void Middle(string kind, Rng r, float back, float front)
        {
            float y = Low + 1.4f, len = front - back; var c = rng.Fork("middle"); bool bare = kind == "ribs"; float k = kind == "spine" ? r.Range(1.25f, 1.7f) : 1;
            float[] Spine(float z, float q) => [z, 1.6f * q, y + 3.1f * q, 3.3f * q, y + 1.9f * q, 4.7f * q, y, 3.3f * q, y - 1.9f * q, 1.4f * q, y - 3 * q];
            if (!bare) { var h = Hull.FromStations(Spine(back - 2, k * 1.3f), Spine(back + len * .4f, k), Spine(front - 3, k), Spine(front + 2, k * 1.4f)); Plated(h, "spine"); Ends(h); }
            switch (kind)
            {
                case "spine": { float s = r.Range(4, 8); b.Both(() => b.Blade(Surf.Dark, Vector3.UnitY, (V(4 * k, y, front - 2), V(4 * k, y, back + 3), .8f), (V(4 * k + s, y - .4f, front + 2 - len * .3f), V(4 * k + s, y - .4f, back + len * .35f), .25f))); break; }
                case "outriggers":
                {
                    float x = r.Range(11, 15.5f), lead = r.Range(2, 6), v = r.Range(-1, 2.5f); b.Both(() =>
                    {
                        b.At(V(x, y + v, 0), () => { var h = Hull.FromStations(Edge(back - 9, .6f, 0, 1), Edge(back - 2, 2, .2f, 3), Edge(back + len * .55f, 1.7f, 0, 2.5f), Edge(front - lead, .1f, -.6f, .14f)); Plated(h, "outrigger"); Ends(h); b.Beam(Surf.Accent, V(1.55f, .75f, back), V(1.3f, .6f, back + len * .45f), .5f, .5f, .3f); });
                        b.Blade(Surf.Hull, Vector3.UnitY, (V(3.4f, y, back + len * .45f), V(3.4f, y, back + 1), 1.5f), (V(x - 1, y + v, back + len * .62f), V(x - 1, y + v, back + 3), 1)); b.Blade(Surf.Dark, Vector3.UnitY, (V(3.4f, y + .3f, back + len * .7f), V(3.4f, y + .3f, back + len * .58f), .7f), (V(x - .8f, y + v, back + len * .78f), V(x - .8f, y + v, back + len * .7f), .5f));
                    }); break;
                }
                case "cells":
                {
                    int n = Math.Max(2, (int)((len - 6) / 9)); float step = (len - 5) / n, x = r.Range(6.4f, 7.6f), h = r.Range(2.6f, 3.6f); foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < n; i++) { if (c.Chance(.14f)) continue; float z = back + 1.5f + step * i; b.Tint = c.Range(.85f, 1.12f); bool dark = c.Chance(.35f); b.At(V(s * x, y, 0), () => { var q = Hull.FromStations(Edge(z, 2.3f, 0, h * .8f), Edge(z + 1.4f, 3, 0, h), Edge(z + step - 2.2f, 3, 0, h), Edge(z + step - .9f, 2.2f, 0, h * .75f)); Plated(q, "cell" + i, dark ? Surf.Dark : Surf.Hull, false); Ends(q); b.Beam(Surf.Accent, V(0, h - .1f, z + step * .3f), V(0, h - .1f, z + step * .5f), 1.6f, .4f, .2f); }); b.Tint = 1; }
                    break;
                }
                default: // bare passage inside a cage of raked hoops
                {
                    int n = (int)(len / 4.4f); b.Beam(Surf.Dark, V(0, y + 3.4f, back - 1), V(0, y + 3.4f, front + 2), 1.8f, 1.3f, .3f); b.Beam(Surf.Dark, V(0, y - 3.2f, back - 1), V(0, y - 3.2f, front + 2), 1.8f, 1.1f, .3f); float x = r.Range(5.5f, 8.5f);
                    for (int i = 0; i < n; i++) { float z = back + (i + .3f) * len / n, q = x * (.75f + .35f * MathF.Sin(MathF.PI * (i + .5f) / n)); var s = i % 3 == 1 ? Surf.Accent : Surf.Hull; b.Both(() => { b.Blade(s, Vector3.Normalize(V(-3.2f, q, 0)), (V(.5f, y + 3.6f, z + 1), V(.5f, y + 3.6f, z - 1.2f), .7f), (V(q, y + .2f, z + 3.6f), V(q, y + .2f, z + 1.6f), .6f)); b.Blade(s, Vector3.Normalize(V(3.2f, q, 0)), (V(q, y + .2f, z + 3.6f), V(q, y + .2f, z + 1.6f), .6f), (V(.5f, y - 3.4f, z + 1), V(.5f, y - 3.4f, z - 1.2f), .7f)); }); }
                    break;
                }
            }
        }

        protected void Stern(string kind, Rng r, float e0, float e1)
        {
            float half = MothershipPlan.EngineHalf, top = Low + MothershipPlan.EngineTall, m = Low + MothershipPlan.EngineTall / 2, w = (half + .4f) / .8f, z0 = e0 - 1.6f, z1 = e1 + 1.6f;
            float[] S(float z, float x, float up, float dn, float k = 1) => [z, x * .36f * k, m + (top - m + 1.6f + up) * k, x * .84f * k, m + (top - m + .3f) * k, x * k, m, x * .84f * k, m - (m - Low + .5f) * k, x * .36f * k, m - (m - Low + 1.9f + dn) * k];
            switch (kind)
            {
                case "wedge": // wide and flat, one long row of slots
                {
                    float o = r.Range(12, 16); var h = Hull.FromStations([z0 - 5, o * .3f, m + 4, o * .9f, m + 2.2f, o, m, o * .9f, m - 2.2f, o * .3f, m - 3.8f], [z0 + 2, o * .32f, top + 2, o * .86f, top - .2f, o * 1.04f, m, o * .86f, Low - .2f, o * .3f, Low - 2], S(z1, w, .3f, 0), S(z1 + 7, w, -1, -1, .55f)); Plated(h, "drive"); Ends(h); Machinery("drive", V(0, m, z0 - 5), o * 1.4f, 3.4f, .8f); int n = r.Int(3, 5); for (int i = 0; i < n; i++) Slot((i - (n - 1) / 2f) * o * 1.75f / n, m, z0 - 5.2f, o * 1.5f / n, 3.6f); break;
                }
                case "claw":
                {
                    Block(0, 0); Slot(0, m, z0, 6.5f, 5); float x = w + r.Range(4, 8), y = r.Range(-2, 3), len = r.Range(20, 30), a = e0 - r.Range(4, 9);
                    b.Both(() => { b.At(V(x, m + y, 0), () => { var h = Hull.FromStations(Edge(a, 2.6f, 0, 2.9f), Edge(a + 5, 3.2f, 0, 3.6f), Edge(a + len * .6f, 2.6f, 0, 2.6f), Edge(a + len, .1f, -.8f, .14f)); Plated(h, "nacelle"); Ends(h); }); b.Blade(Surf.Hull, Vector3.UnitY, (V(w - 2, m, e1 - 1), V(w - 2, m, e0), 2), (V(x - 1.5f, m + y, e1 + 1), V(x - 1.5f, m + y, e0 + 2), 1.3f)); }); foreach (float s in new[] { -1f, 1f }) Slot(s * x, m + y, a, 3.8f, 3.6f); break;
                }
                case "stack":
                {
                    float up = r.Range(4, 8), dn = r.Range(2, 5); Block(up, dn); float t = top + 1.6f + up, q = (t - Low + 1.9f + dn) / 3, c = (t + Low - 1.9f - dn) / 2; Slot(0, c, z0, w * 1.15f, q * .9f); Slot(0, c + q, z0, w * .75f, q * .72f); Slot(0, c - q, z0, w * .75f, q * .72f); break;
                }
                default: // engines spread like tail feathers
                {
                    Block(0, 0); int n = 5; float a0 = r.Range(.5f, .75f), rad = r.Range(8, 11); for (int i = 0; i < n; i++) { float a = (i - 2) * a0; var d = V(MathF.Sin(a), MathF.Cos(a), 0); var o = V(0, m - 1.5f, 0) + d * rad; b.With(Matrix4x4.CreateRotationZ(-a) * Matrix4x4.CreateTranslation(o), () => { var h = Hull.FromStations(Edge(e0 - 5, 1.7f, 0, 2.2f), Edge(e0 + 1, 2, 0, 2.6f), Edge(e1 - 2, .1f, -1.8f, .14f)); Plated(h, "feather" + Math.Abs(i - 2), i % 2 == 0 ? Surf.Hull : Surf.Dark); Ends(h); }); Slot(o.X, o.Y, e0 - 5, 2.6f, 2.6f); } Slot(0, m - .5f, z0, 5, 4); break;
                }
            }
            void Block(float up, float dn) { var h = Hull.FromStations(S(z0, w, up, dn), S(z0 + 6, w * 1.03f, up, dn), S(z1, w, up * .4f, dn * .3f), S(z1 + 8, w, -1, -1, .5f)); Plated(h, "drive"); Ends(h); Machinery("drive", V(0, m, z0), w * 1.3f, 6.5f, .8f); }
        }

        protected void Wings(string kind, Rng r, float e0, float e1, float h0)
        {
            float top = Low + MothershipPlan.EngineTall, m = Low + MothershipPlan.EngineTall / 2, span = r.Range(13, 21), sweep = r.Range(5, 12), room = h0 - 9 - e1; sweep = MathF.Min(sweep, room - 4);
            // A wing with a coloured tip that leads
            void Wing(Vector3 root, Vector3 d, float l, float chord, float lead)
            {
                var n = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, d)); var a = root + d * l * .82f; var tip = root + d * l; var z = Vector3.UnitZ;
                b.Blade(Surf.Hull, n, (root + z * chord / 2, root - z * chord / 2, 1.3f), (a + z * (lead + chord * .28f), a + z * (lead - chord * .12f), .55f)); b.Blade(Surf.Accent, n, (a + d * .1f + z * (lead + chord * .32f), a + d * .1f + z * (lead - chord * .15f), .7f), (tip + z * (lead * 1.35f + chord * .3f), tip + z * (lead * 1.3f + chord * .08f), .15f));
                if (Fine) foreach (float t in new[] { .3f, .55f }) b.Beam(Surf.Dark, root + n * .35f + z * chord * (.35f - t), Vector3.Lerp(root, a, .92f) + n * .2f + z * (lead + chord * (.18f - t * .4f)), .35f, .7f, .3f);
            }
            switch (kind)
            {
                case "swept": { float lift = r.Range(-.25f, .3f); b.Both(() => Wing(V(6, m, e1 - 4), Vector3.Normalize(V(1, lift, 0)), span, 11, sweep)); break; }
                case "canted": { float lean = r.Range(.3f, .9f); b.Both(() => { Wing(V(4, top, e0 + 7), Vector3.Normalize(V(lean, 1, 0)), span * .75f, 10, -3); Wing(V(5, Low, e0 + 6), Vector3.Normalize(V(1, -.7f, 0)), span * .4f, 7, 2); }); break; }
                case "cross": b.Both(() => { Wing(V(5.5f, top - 1, e0 + 8), Vector3.Normalize(V(1, r.Fork("up").Range(.45f, .8f), 0)), span * .85f, 9, sweep * .7f); Wing(V(5.5f, Low + .6f, e0 + 8), Vector3.Normalize(V(1, -r.Fork("down").Range(.45f, .8f), 0)), span * .85f, 9, sweep * .7f); }); break;
                case "keel": Wing(V(0, Low - 1, e0 + 7), -Vector3.UnitY, span * .8f, 12, sweep * .5f); b.Both(() => Wing(V(5, top - .5f, e0 + 6), Vector3.Normalize(V(1, .5f, 0)), span * .5f, 8, -2)); break;
                default: for (int i = 0; i < 5; i++) { float a = (i - 2) * .42f; Wing(V(MathF.Sin(a) * 5.5f, top - .6f - MathF.Abs(i - 2) * .5f, e0 + 6), V(MathF.Sin(a), MathF.Cos(a), 0), span * (.7f - MathF.Abs(i - 2) * .12f), 7, 4); } break;
            }
        }
    }
}
