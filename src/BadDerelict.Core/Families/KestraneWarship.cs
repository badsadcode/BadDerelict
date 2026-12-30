using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

public sealed partial class Kestrane
{
    /// <summary>
    /// The armed mothership: the freighter always wanted to be this. One long blade from beak to drive, guns along its edges.
    /// Rooms are those of the <see cref="Eyrie"/>.
    /// </summary>
    private sealed class Raptor(ShipRecipe recipe) : Eyrie(recipe, Flown)
    {
        private static readonly string[] Flown =
        [
            "Previous Offer Withdrawn", "Regrettable Necessity", "Cordially Invited", "With Respect", "Parting Shot", "Unsigned Letter", "Cold Reception", "Last Known Address", "No Forwarding Address", "Kind Regards", "Open Season", "Swift Reply",
            "Credible Threat", "Under Separate Cover", "Pointed Remark", "Going Forward",
        ];

        protected override void Shape()
        {
            string gate = Choose("hangar", "bow", "port", "starboard"), nose = gate == "bow" ? Choose("nose", "mandibles", "lance", "crest") : Choose("nose", "spear", "trident", "axe"), hull = Choose("hull", "delta", "cleaver", "twinblade"), stern = Choose("stern", "wedge", "claw", "stack", "fan"), guns = Choose("guns", "line", "pinions", "citadel", "broadside");
            var r = rng.Fork("proportions"); var p = Plan(r, gate, r.Range(26, 36));

            float w = (p.House + .45f) / .87f + r.Range(.4f, 1.2f), roof = Low + r.Range(7.1f, 7.5f), keel = Low - r.Range(3, 4.4f), h0 = MothershipPlan.Aft - .8f, end = p.HangarLen + 1.6f;
            float[] S(float z, float x, float t, float u) => [z, x * .34f, t, x * .87f, 3.05f + (t - roof) * .5f, x, -.36f, x * .87f, Low - .7f + (u - keel) * .5f, x * .4f, u];
            float skin; Hull house; float gw = (p.HangarHalf + .45f) / .87f + .3f;
            if (p.ToBow)
            {
                house = Hull.FromStations(S(h0 - 6, w * .62f, roof - 1.8f, keel + 1.4f), S(h0, w, roof, keel), S(.6f, w, roof, keel), S(9, MathF.Max(gw, w * .86f), roof - .3f, keel + .4f), S(end, gw, roof - .6f, keel + .8f)); skin = end + .4f;
                Plated(house, "house"); Ends(house, false); house.Cap(b, true, Surf.Hull, Surf.Dark, (.04f, .25f)); AtGate(p, skin, () => Portal(p, skin, 1.7f)); Beak(nose, r, p, gw, end);
            }
            else
            {
                house = Hull.FromStations(S(h0 - 6, w * .62f, roof - 1.8f, keel + 1.4f), S(h0, w, roof, keel), S(end, w, roof, keel)); skin = Flank(house, p, 5); Plated(house, "house"); Ends(house, false);
                AtGate(p, skin, () => Portal(p, skin, w * .13f + 1.2f)); Spike(nose, r, w, roof, keel, end, S);
            }

            var tower = Tower(r, p); float e1 = p.EngineFront, e0 = e1 - MothershipPlan.EngineLen;
            // Ventral blade with two guns under it
            float d = r.Range(3, 6), f = p.ToBow ? 1 : end - 3; var fin = Hull.FromStations([h0 - 8, .3f, keel + 2, .9f, keel + .8f, .3f, keel - d * .4f], [h0 + 2, w * .3f, keel + 1, w * .34f, keel - .4f, .5f, keel - d], [-6, w * .3f, keel + 1, w * .34f, keel - .4f, .5f, keel - d * .9f], [f, .3f, keel + 1, .8f, keel, .2f, keel - .5f]); Plated(fin, "ventral", Surf.Dark); Ends(fin);
            Battery(house, 3, .5f, 2.6f, 2, Surf.Dark, p.ToBow ? [-17, -8, 5] : [-17, -8], "point_defence");
            var (deck, side, x) = Bladed(hull, r, p, w, h0, e1); Stern(stern, r, e0, e1); Guns(guns, r, deck, side, x, w, h0, e1);
            if (Detail < 2) FlankMarking(b, house, $"K-{Number}", -17, -2.2f, 1.3f, .2f); ship.NavLights(V(w + .1f, -.3f, h0 + .3f), .4f);
            Rooms(p, house, tower, skin, V(.78f, .88f, 1));
        }

        /// <summary>A blade-shaped gun mounting: knife hull with a barrel through its nose.</summary>
        private void Falcon(string id, float x, float h, float z0, float z1, float barrel, Surf main = Surf.Hull) { var q = Hull.FromStations(Edge(z0, x * .3f, .2f, h * .4f), Edge(z0 + (z1 - z0) * .3f, x, 0, h), Edge(z0 + (z1 - z0) * .7f, x * .92f, 0, h * .9f), Edge(z1, x * .4f, -.1f, h * .4f)); Plated(q, id, main); Ends(q); b.At(V(0, -.05f, z1 - 1.5f), () => Cannon(MathF.Min(x, h) * .26f, barrel, Surf.Dark)); }

        /// <summary>Around a hangar that opens forward. Everything stays outside the doors and the way out.</summary>
        private void Beak(string kind, Rng r, MothershipPlan p, float g, float end)
        {
            float x = MathF.Max(g, p.GateWide / 2 + 1.7f), top = Low + p.HangarTall + 2, len = r.Range(17, 27);
            switch (kind)
            {
                case "mandibles": // two long blades with the light coming in between
                {
                    float up = r.Range(3.4f, 5); b.Both(() =>
                    {
                        b.At(V(x + 3, -.8f, 0), () => { var h = Hull.FromStations(Edge(-12, .4f, .4f, .9f), Edge(-1.5f, 2.2f, 0, 3), Edge(end, 2.9f, 0, up), Edge(end + len * .5f, 2.4f, -.2f, up * .85f)); Plated(h, "mandible"); Ends(h); var t = Hull.FromStations(Edge(end + len * .5f + .5f, 2.3f, -.2f, up * .8f), Edge(end + len, .14f, -1.2f, .2f)); Plated(t, "tip", Surf.Accent); Ends(t); TurretAt(V(0, up - .1f, end), 0, 3, 2, Surf.Dark); TurretAt(V(0, up * .9f - .2f, end + len * .3f), 0, 2.6f, 2, Surf.Dark); b.At(V(0, -up * .75f - .6f, end - 3), () => Cannon(.7f, len * .85f, Surf.Accent)); });
                        b.Blade(Surf.Hull, Vector3.UnitY, (V(g - 2, -.5f, end - 1), V(g - 2, -.5f, 1), 1.6f), (V(x + 2.5f, -.7f, end + 1), V(x + 2.5f, -.7f, 2), 1.3f));
                    }); break;
                }
                case "lance": // one long needle slung under the doors
                {
                    float y = Low - 5.4f, k = r.Range(2.8f, 3.6f); var h = Hull.FromStations(Edge(-15, .6f, y + 1.4f, 1), Edge(-4, k, y, k), Edge(end + len * .3f, k * .9f, y, k * .82f), Edge(end + len * .7f, k * .5f, y - .2f, k * .5f)); Plated(h, "lance"); Ends(h); b.At(V(0, y - .2f, end + len * .6f), () => Cannon(k * .24f, len * .8f, Surf.Accent));
                    b.Both(() => { b.Blade(Surf.Accent, Vector3.UnitY, (V(k * .6f, y, end + len * .3f), V(k * .6f, y, -2), 1), (V(k + r.Fork("canard").Range(4, 7), y + .6f, end + len * .38f), V(k + 5, y + .6f, end - 1), .25f)); b.Blade(Surf.Dark, Vector3.UnitX, (V(k * .4f, y + 1, end - 3), V(k * .4f, y + 1, end - 13), .9f), (V(g * .5f, Low - 1, end - 4), V(g * .5f, Low - 1, end - 12), .9f)); }); break;
                }
                default: // a hooked crest over the doors, guns at its roots
                {
                    var h = Hull.FromStations([end - 13, 1.4f, top + 1.4f, x * .7f, top + .6f, x, top - .6f, x * .8f, top - .9f], [end, 1.8f, top + 2.6f, x * .85f, top + 1.4f, x * 1.12f, top, x * .84f, top - .2f], [end + len * .45f, 1.4f, top + 1.9f, x * .5f, top + 1.2f, x * .72f, top + .2f, x * .5f, top + .1f], [end + len * .95f, .1f, top - .9f, x * .08f, top - 1, x * .12f, top - 1.2f, x * .08f, top - 1.3f]); Plated(h, "crest"); Ends(h);
                    foreach (float s in new[] { -1f, 1f }) TurretAt(V(s * x * .5f, top + 1.9f, end - 2.5f), 0, 3.2f, 3, Surf.Dark); b.Both(() => b.At(V(x + 1.9f, Low - .6f, 0), () => Falcon("spur", 1.6f, 2, -3, end + 1, len * .6f, Surf.Accent))); break;
                }
            }
        }

        /// <summary>Ahead of a hangar that opens to the side.</summary>
        private void Spike(string kind, Rng r, float w, float roof, float keel, float end, Func<float, float, float, float, float[]> S)
        {
            float len = r.Range(20, 31), m = -.6f;
            switch (kind)
            {
                case "spear": // tapers for as long as the yard dared
                {
                    var h = Hull.FromStations(S(end, w, roof, keel), S(end + len * .22f, w * .74f, roof - .7f, keel + .8f), [end + len * .62f, w * .13f, 1.7f, w * .3f, .9f, w * .38f, m, w * .3f, -2.3f, w * .14f, -3.2f]); Plated(h, "nose"); Ends(h, true, false); b.At(V(0, m, end + len * .58f), () => Cannon(w * .085f, len * .6f, Surf.Accent));
                    foreach (float t in new[] { .16f, .36f }) { float z = end + len * t; TurretAt(V(0, h.Section(z)[0].Y - .1f, z), 0, 3.8f - t * 2, 3, Surf.Dark); } b.Both(() => b.Blade(Surf.Accent, Vector3.UnitY, (V(w * .5f, m, end + len * .4f), V(w * .72f, m, end + 2), .8f), (V(w * .95f, m - .3f, end + len * .55f), V(w * 1.15f, m - .3f, end + len * .2f), .2f))); break;
                }
                case "trident":
                {
                    var c = Hull.FromStations(S(end, w, roof, keel), S(end + 4.5f, w * .86f, roof - .9f, keel + .8f)); Plated(c, "collar"); Ends(c, true, false); Machinery("trident", V(0, m, end + 4.6f), w * 1.3f, 5, 1, true); b.At(V(0, m + .3f, end + 1), () => Falcon("tine", w * .2f, 2.6f, 0, len * .75f, len * .4f)); b.Both(() => b.At(V(w * .68f, m, end + 1), () => { Falcon("prong", w * .24f, 3.1f, -1, len * .56f, len * .32f, Surf.Accent); TurretAt(V(0, 2.8f, len * .22f), 0, 2.6f, 2, Surf.Dark); })); break;
                }
                default: // a head swept forward at the edges
                {
                    float o = w + r.Range(5, 9); var c = Hull.FromStations(S(end, w, roof, keel), S(end + len * .38f, w * .6f, roof - 1.3f, keel + 1.4f)); Plated(c, "neck"); Ends(c, true, false); float z = end + len * .3f; TurretAt(V(0, c.Section(end + len * .16f)[0].Y - .1f, end + len * .16f), 0, 4, 3, Surf.Dark);
                    b.Both(() => { b.Blade(Surf.Hull, Vector3.UnitY, (V(0, m, z + len * .34f), V(0, m, z - 2), 3.6f), (V(o * .6f, m, z + len * .36f), V(o * .6f, m, z + .5f), 2.6f), (V(o, m - .2f, z + len * .62f), V(o, m - .2f, z + len * .12f), .7f)); b.Blade(Surf.Accent, Vector3.UnitY, (V(o + .1f, m - .2f, z + len * .64f), V(o + .1f, m - .2f, z + len * .1f), .9f), (V(o + 1.7f, m - .4f, z + len * .86f), V(o + 1.7f, m - .4f, z + len * .3f), .2f)); b.At(V(o * .42f, m, z + len * .22f), () => Cannon(.62f, len * .4f, Surf.Dark)); }); break;
                }
            }
        }

        /// <summary>The blade around the passage. Returns what guns can stand on: a deck, a pair of flanks and how far out those are.</summary>
        private (Hull Deck, Hull Side, float X) Bladed(string kind, Rng r, MothershipPlan p, float w, float h0, float e1)
        {
            float y = Low + 1.4f, a = e1 - 2, e = h0 + 1; float[] Spine(float z, float q, float h = 1) => [z, 1.8f * q, y + 3.4f * q * h, 3.6f * q, y + 2 * q * h, 5 * q, y, 3.6f * q, y - 2.2f * q, 1.6f * q, y - 3.6f * q];
            switch (kind)
            {
                case "cleaver": // tall and narrow, edge up and edge down
                {
                    float t = r.Range(4.5f, 7), u = r.Range(11, 15); var h = Hull.FromStations([a, 1.2f, t, 4.4f, t - 2.6f, 6, y, 4.4f, -6, 1, -u + 1.5f], [a + (e - a) * .6f, 1.4f, t - .6f, 4.8f, t - 3, 6.6f, y, 4.8f, -6, 1, -u], [e, 1.6f, 2.8f, 5.4f, 1.6f, 7.6f, y, 5, -5.4f, 1.2f, -7.4f]); Plated(h, "cleaver"); Ends(h); b.Both(() => b.Beam(Surf.Accent, V(5.6f, y + 1.6f, a + 2), V(6.3f, y + 1.2f, e - 5), .8f, .9f, .3f)); return (h, h, 0);
                }
                case "twinblade": // the spine flanked by two hulls that lead it
                {
                    var h = Hull.FromStations(Spine(a, 1.35f), Spine(e, 1.45f)); Plated(h, "spine"); Ends(h); float x = r.Range(13, 17), k = r.Range(3, 4), f = p.ToBow ? r.Range(2, 9) : -1.5f; x = MathF.Max(x, w + 5.6f); float hang = Low - (ship.Recipe.WithPods ? 1 + k : .6f); /* below the way out of escape pods */ var s = Hull.FromStations(Edge(a - 12, .5f, 0, 1), Edge(a - 2, 2.4f, 0, k), Edge(h0 - 4, 2.6f, 0, k), Edge(h0 + 9, 1.7f, -.4f, k * .55f), Edge(f, .12f, -1, .15f));
                    b.Both(() => { b.At(V(x, hang, 0), () => { Plated(s, "twin"); Ends(s); }); b.Blade(Surf.Hull, Vector3.UnitY, (V(5, y, h0 - 2), V(5, y, a + 2), 2), (V(x - 1.6f, hang, h0 + 1), V(x - 1.6f, hang, a + 6), 1.3f)); }); return (h, s, x);
                }
                default: // one great triangle under everything, thin at the edge
                {
                    float o = r.Range(17, 23), t = -.6f, u = Low - 2.4f; float[] D(float z, float x, float h) => [z, x * .3f, t + .3f * h, x * .82f, t - .5f, x, t - 1.6f, x * .84f, t - 2.6f, x * .3f, u - .8f * h];
                    var wing = Hull.FromStations(D(a - 14, o * .92f, .6f), D(a - 8, o, 1), D(h0 + 2, w + 2.6f, 1), D(-8.5f, w + .3f, .6f)); Plated(wing, "delta"); Ends(wing); var h = Hull.FromStations(Spine(a, 1.7f, 1.1f), Spine(e, 1.65f, .95f)); Plated(h, "spine"); Ends(h);
                    b.Both(() => b.Blade(Surf.Accent, Vector3.UnitY, (V(o - .4f, t - 1.6f, a - 6), V(o - .4f, t - 1.6f, a - 15), 1), (V(o + 3.4f, t - 1.8f, a - 1), V(o + 3.4f, t - 1.8f, a - 12), .2f))); return (h, wing, 0);
                }
            }
        }

        private void Guns(string kind, Rng r, Hull deck, Hull side, float x, float w, float h0, float e1)
        {
            float a = e1 + 3, e = h0 - 5, l = e - a; float Top(float z) => deck.Section(z)[0].Y;
            switch (kind)
            {
                case "line":
                {
                    int n = r.Int(3, 4); float s = MathF.Min(r.Range(4.6f, 5.6f), l / n * .8f); for (int i = 0; i < n; i++) { float z = a + s * .7f + (l - s) * i / (n - 1), y = Top(z) + i * s * .17f; b.Cylinder(Surf.Dark, V(0, Top(z) - 1.5f, z), V(0, y, z), s * .74f, 22); TurretAt(V(0, y, z), MathF.PI, s, 3, Surf.Dark, .14f); }
                    break;
                }
                case "pinions": // wings that lead, a gun at every break
                {
                    float span = r.Range(16, 21), lift = r.Range(.35f, .65f), sweep = r.Range(4, 8), z = e1 - 2, m = Low + MothershipPlan.EngineTall / 2; var d = Vector3.Normalize(V(1, lift, 0)); var n = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, d)); var root = V(6, m, z); var mid = root + d * span * .62f; var tip = root + d * span; var u = Vector3.UnitZ;
                    b.Both(() =>
                    {
                        b.Blade(Surf.Hull, n, (root + u * 7, root - u * 7, 1.7f), (mid + u * (sweep * .6f + 3.6f), mid + u * (sweep * .6f - 3), .95f)); b.Blade(Surf.Accent, n, (mid + d * .1f + u * (sweep * .6f + 4.2f), mid + d * .1f + u * (sweep * .6f - 3.4f), 1.1f), (tip + u * (sweep + 4), tip + u * (sweep + .6f), .2f));
                        b.At(mid + u * sweep * .6f, () => Falcon("pinion", 1.5f, 1.8f, -8, 6, 9)); b.At(Vector3.Lerp(mid, tip, .5f) - n * .8f + u * sweep * .8f, () => Cannon(.45f, 11, Surf.Dark));
                    }); TurretAt(V(0, Top(a + 5) - .1f, a + 5), MathF.PI, 4.2f, 3, Surf.Dark); break;
                }
                case "citadel": // a tall fin with guns on its arms
                {
                    float z = a + l * .42f, y = Top(z), up = r.Range(9, 14); b.Blade(Surf.Hull, Vector3.UnitX, (V(0, y - 1, z + 6), V(0, y - 1, z - 8), 3.4f), (V(0, y + up * .7f, z + .5f), V(0, y + up * .7f, z - 7), 1.9f)); b.Blade(Surf.Accent, Vector3.UnitX, (V(0, y + up * .7f + .1f, z + .8f), V(0, y + up * .7f + .1f, z - 7.3f), 2.1f), (V(0, y + up, z - 2.6f), V(0, y + up, z - 8), .3f));
                    foreach (float t in new[] { .32f, .62f }) { float q = 6.4f - t * 4, v = y + up * t; b.Both(() => { b.Blade(Surf.Dark, Vector3.UnitY, (V(.6f, v, z + 2.4f), V(.6f, v, z - 4.4f), .9f), (V(q, v + .5f, z + 1.6f), V(q, v + .5f, z - 2.6f), .5f)); TurretAt(V(q - .5f, v + .75f, z - .4f), 0, 2.6f, 2, Surf.Hull, .16f); }); } b.At(V(0, y + up * .66f, z - 4), () => ShipParts.Mast(b, up * .7f)); break;
                }
                default: // broadside: guns along the edge
                {
                    int n = r.Int(3, 5); b.Both(() => b.At(V(x, 0, 0), () => { for (int i = 0; i < n; i++) { float z = a + l * (i + .5f) / n; b.With(side.FrameAt(x > 0 ? 1 : 0, x > 0 ? .4f : .75f, z, .1f), () => Turret(3, 2, Surf.Dark, .14f)); } }));
                    b.Both(() => { for (int i = 0; i < 2; i++) { float z = a + l * (.3f + i * .4f); b.With(deck.FrameAt(1, .5f, z, .1f), () => Turret(2.8f, 3, Surf.Accent, .14f)); } }); break;
                }
            }
        }
    }
}
