using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

/// <summary>Arrives fast and angry, and leaves the door open. A chined body between raked wings, with the engines hidden in slots.</summary>
public sealed partial class Kestrane
{
    protected override ShipModel Dropship(ShipRecipe r) => new Stoop(r).Build();

    private sealed class Stoop(ShipRecipe recipe) : DropshipYard(recipe, Paint(new Rng(recipe.Seed).Fork("kestranepaint")).WithWalls(0x7C848C, 0x24282E, 0x5E1A1E), Christened)
    {
        private static readonly string[] Christened = ["Knock Knock", "Surprise Visit", "Plus Eight", "Dress Code Optional", "RSVP", "Fashionably Early", "Gatecrasher", "By the Back Door", "Short Stay", "Express Delivery", "Hold My Seat", "Drop By", "Touch and Go", "Cold Call", "First Impression", "Party of Eight"];
        private static readonly Style St = Sleek with { Panel = 1.9f, PlateHeight = .035f, Gap = .016f, BayDepth = .1f, Vent = .12f, Bay = 0 };

        protected override void Shape()
        {
            string wings = Choose("wings", "talons", "gull", "delta", "blades"), drive = Choose("drive", "slots", "shoulders", "claws", "pods"), nose = Choose("nose", "beak", "fork", "shovel"), back = Choose("back", "ridge", "fins", "scoops", "crest"), gear = Choose("gear", "spurs", "runners", "struts");
            var r = rng.Fork("proportions"); float w = r.Range(2.68f, 2.9f), roof = r.Range(3.72f, 3.8f), c = r.Range(1.85f, 2.1f), bot = .58f; var p = Plan(r, roof); float zb = p.GlassFoot.X, yb = p.GlassFoot.Y, len = r.Range(6.1f, 6.42f), drop = nose == "shovel" ? .75f : r.Range(.95f, 1.25f);
            float[] S(float z, float x, float t, float ch, float u) => [z, x * .74f, t, x * .9f, float.Lerp(ch, t, .8f), x, ch, x * .9f, float.Lerp(ch, u, .8f), x * .68f, u];
            float tip = nose switch { "shovel" => .62f, "fork" => .5f, _ => .1f };
            var body = Hull.FromStations(S(Tail, w * .97f, roof - .06f, c, bot + .1f), S(-5, w, roof, c, bot), S(1, w, roof, c, bot), S(p.GlassTop.X, w * .93f, roof, c - .05f, bot), S(zb, w * .8f, yb, 1.3f, bot + .03f), S(len, w * tip, drop + .06f, drop - .06f, drop - .2f));
            var s = Simple(St); DressAll(b, body, rng.Fork("body"), s, body.Z0, body.Z1, Fine ? new() { [Hull.Top] = s with { Vent = 0, Main = Surf.Hull }, [1] = s with { Vent = .3f }, [2] = s with { Main = Surf.Dark, AltChance = 0 }, [0] = s with { Main = Surf.Accent, AltChance = 0, Vent = 0 } } : new() { [0] = s with { Main = Surf.Accent } });
            body.Cap(b, false, Surf.Dark, Surf.Dark, (.03f, .05f), (.06f, .05f)); body.Cap(b, true, Surf.Metal, Surf.Dark, (.2f, .02f)); GlassFrame(p, Surf.Dark, .12f, .08f); TailSides(w * .84f, 2.05f, 1.5f, Surf.GlowSoft);

            Wings(wings, r, w, c); Drive(drive, r, w, roof); Nose(nose, r, w, zb, len, drop); Back(back, r, roof, w); Gear(gear, r, w);
            if (Detail < 2) b.Both(() => b.With(body.FrameAt(1, .45f, -2.8f, .04f), () => ShipParts.Marking(b, $"K-{Number}", .36f)));
            ship.NavLights(V(w * .97f, c + .04f, 3.1f), .1f); Rooms(p, body, V(.82f, .9f, 1));
        }

        private void Wings(string kind, Rng r, float w, float c)
        {
            float tip = r.Range(4.35f, MaxX - .05f), sweep = r.Range(1.2f, 2.8f), up = r.Range(-.7f, .5f); var n = Vector3.Normalize(V(-up / 2, 1, 0));
            b.Both(() =>
            {
                switch (kind)
                {
                    case "talons": // swept forward, coloured tips leading
                        b.Blade(Surf.Hull, n, (V(w - .5f, c, .4f), V(w - .5f, c, -4.4f), .32f), (V(tip - .5f, c + up * .8f, sweep), V(tip - .5f, c + up * .8f, sweep - 2.6f), .18f)); b.Blade(Surf.Accent, n, (V(tip - .52f, c + up * .8f, sweep + .1f), V(tip - .52f, c + up * .8f, sweep - 2.4f), .2f), (V(tip, c + up, sweep + 2.4f), V(tip, c + up, sweep + .9f), .06f)); break;
                    case "gull": // up, then down to a tip beside the ground
                    {
                        float x = (w + tip) / 2 + .2f, hi = r.Range(3.1f, 3.7f); b.Blade(Surf.Hull, Vector3.Normalize(V(-1, .8f, 0)), (V(w - .5f, c + .2f, -.4f), V(w - .5f, c + .2f, -4.6f), .34f), (V(x, hi, -1), V(x, hi, -4), .24f)); b.Blade(Surf.Accent, Vector3.Normalize(V(1, .3f, 0)), (V(x - .06f, hi + .05f, -.9f), V(x - .06f, hi + .05f, -4), .24f), (V(tip, 1.05f, -2.6f + sweep), V(tip, 1.05f, -4 + sweep), .08f)); break;
                    }
                    case "delta": b.Blade(Surf.Hull, n, (V(w - .5f, c, 2.9f), V(w - .5f, c, -5), .36f), (V((w + tip) / 2, c + up * .5f, .1f), V((w + tip) / 2, c + up * .5f, -5), .24f), (V(tip, c + up, -3.2f), V(tip, c + up, -5.1f), .07f)); b.Blade(Surf.Dark, n, (V(w - .3f, c, -5.05f), V(w - .3f, c, -5.9f), .22f), (V(tip - .1f, c + up, -5.15f), V(tip - .1f, c + up, -5.6f), .06f)); break;
                    default: // two pairs of narrow blades
                        foreach (var (z, y, k) in new[] { (.9f, c - .1f, .7f), (-3.4f, c + .25f, 1f) }) { b.Blade(Surf.Hull, n, (V(w - .5f, y, z + .9f), V(w - .5f, y, z - 1.1f), .3f), (V(w + (tip - w) * k, y + up * k, z - sweep * .6f), V(w + (tip - w) * k, y + up * k, z - sweep * .6f - .9f), .08f)); b.Beam(Surf.Accent, V(w + (tip - w) * k, y + up * k, z - sweep * .6f - 1), V(w + (tip - w) * k, y + up * k, z - sweep * .6f + .5f), .06f, .34f); } break;
                }
            });
        }

        private void Slot(float x, float y, float z, float wide, float high) { float l = MathF.Min(high * .9f, z + MaxZ); if (Detail < 2) b.At(V(x, y, z), () => ShipParts.SlotThruster(b, wide, high, l, Fine ? 4 : 0)); else b.Beam(Surf.Dark, V(x, y, z - l), V(x, y, z), wide, high); ship.Socket("engine", V(x, y, z - l), -Vector3.UnitZ, high / 2); }

        private void Drive(string kind, Rng r, float w, float roof) => b.Both(() =>
        {
            switch (kind)
            {
                case "slots": { float y = r.Range(1.5f, 2.6f); var h = Edge([-5.9f, .5f, y, .42f], [-3.6f, .72f, y, .62f], [-.4f, .42f, y, .4f], [.7f, .1f, y, .1f]); b.At(V(w * .93f, 0, 0), () => { Plated(h, "slot"); Slot(0, y, -5.85f, .8f, .58f); }); break; }
                case "shoulders": { float y = roof - .28f, x = w * .74f; var h = Edge([-5.8f, .55f, y, .4f], [-3, .7f, y, .5f], [-.5f, .5f, y, .36f], [r.Range(.6f, 2), .12f, y - .2f, .08f]); b.At(V(x + .35f, 0, 0), () => { Plated(h, "shoulder"); Slot(0, y, -5.75f, .9f, .52f); }); break; }
                case "claws": { foreach (var (x, y) in new[] { (w * .9f, 3.1f), (w * .98f, 1.35f) }) { b.Beam(Surf.Dark, V(x - .2f, y, -4.6f), V(x, y, -5.6f), .52f, .46f, .3f); Slot(x, y, -5.55f, .5f, .44f); b.Blade(Surf.Accent, Vector3.UnitX, (V(x + .3f, y + .3f, -3.8f), V(x + .3f, y - .3f, -4.4f), .1f), (V(x + .34f, y + .16f, -6.1f), V(x + .34f, y - .16f, -6.35f), .04f)); } break; }
                default: { float x = r.Range(3.4f, 3.8f), y = r.Range(2.5f, 3.3f), z = r.Range(-1.6f, 0); b.Blade(Surf.Dark, Vector3.UnitY, (V(w - .6f, y - .3f, -1.2f), V(w - .6f, y - .3f, -4.4f), .3f), (V(x, y, -1.6f), V(x, y, -4.4f), .24f)); var h = Edge([-5.6f, .42f, y, .4f], [-3.4f, .62f, y, .6f], [z, .44f, y, .44f], [z + 1.4f, .06f, y - .1f, .06f]); b.At(V(x, 0, 0), () => { Plated(h, "pod"); Slot(0, y, -5.55f, .62f, .56f); }); break; }
            }
        });
        private static Hull Edge(params float[][] at) => Hull.FromStations(at.Select(q => new[] { q[0], q[1] * .3f, q[2] + q[3], q[1] * .8f, q[2] + q[3] * .55f, q[1], q[2], q[1] * .75f, q[2] - q[3] * .6f, q[1] * .28f, q[2] - q[3] }).ToArray());
        private void Plated(Hull h, string id) { var s = Simple(St with { Vent = 0 }); DressAll(b, h, rng.Fork(id), s, h.Z0, h.Z1, new() { [2] = s with { Main = Surf.Dark } }); h.Cap(b, false, Surf.Dark, Surf.Dark, (.1f, .02f)); h.Cap(b, true, Surf.Metal, Surf.Dark, (.2f, .02f)); }

        private void Nose(string kind, Rng r, float w, float zb, float len, float drop)
        {
            switch (kind)
            {
                case "beak": b.Blade(Surf.Accent, Vector3.UnitX, (V(0, drop + .25f, len - .7f), V(0, .62f, len - 1.2f), .16f), (V(0, drop - .05f, MaxZ - .04f), V(0, drop - .25f, MaxZ - .24f), .04f)); b.Both(() => Gun(V(w * .42f, .82f, zb), 1)); break;
                case "fork": b.Both(() => { b.Blade(Surf.Hull, Vector3.UnitX, (V(w * .72f, 1.75f, 4.2f), V(w * .72f, .8f, 4.0f), .34f), (V(w * .5f, 1.3f, MaxZ - .06f), V(w * .5f, .95f, MaxZ - .16f), .1f)); b.Beam(Surf.Accent, V(w * .74f, 1.5f, 3.4f), V(w * .62f, 1.35f, 5.5f), .12f, .16f); }); Gun(V(0, drop - .3f, len - .5f), .8f, .08f); break;
                default: b.Blade(Surf.Accent, Vector3.UnitY, (V(-w * .66f, drop - .05f, len + .02f), V(-w * .66f, drop - .05f, len - .9f), .14f), (V(w * .66f, drop - .05f, len + .02f), V(w * .66f, drop - .05f, len - .9f), .14f)); b.Both(() => { b.Beam(Surf.Dark, V(w * .3f, drop + .12f, len - .5f), V(w * .3f, drop, len + .04f), .3f, .08f, 0); Gun(V(w * .7f, 1.0f, zb - .1f), 1); }); break;
            }
        }

        private void Back(string kind, Rng r, float roof, float w)
        {
            float t = MaxY - .02f; switch (kind)
            {
                case "ridge": b.Blade(Surf.Accent, Vector3.UnitX, (V(0, roof - .1f, r.Range(1.6f, 3.4f)), V(0, roof - .1f, -5.8f), .5f), (V(0, t, -1.2f), V(0, t, -5.6f), .12f)); break;
                case "fins": { float x = w * .5f, z = r.Range(-2.6f, -1.4f); b.Both(() => b.Blade(Surf.Accent, Vector3.Normalize(V(1, -.25f, 0)), (V(x, roof - .2f, z), V(x, roof - .2f, z - 3.2f), .2f), (V(x + .3f, t, z - 1.9f), V(x + .3f, t, z - 3.7f), .06f))); b.At(V(0, roof - .04f, -2.5f), () => b.Block(Surf.Dark, Vector3.Zero, 1.2f, .16f, 3.4f, .08f)); break; }
                case "scoops": b.Both(() => { float z = r.Range(.2f, 1.6f); b.At(V(w * .32f, 0, 0), () => { var h = Edge([-4.6f, .2f, roof, .1f], [z - 1, .5f, roof + .06f, .42f], [z, .46f, roof + .08f, .4f]); Plated(h, "scoop"); b.Beam(Surf.Mech, V(0, roof + .14f, z - .1f), V(0, roof + .14f, z + .04f), .56f, .3f, .2f); }); }); break;
                default: for (int i = 0; i < 4; i++) { float z = 1.8f - i * 1.75f, h = (t - roof) * (.55f + .15f * i); b.Blade(i % 2 == 0 ? Surf.Accent : Surf.Dark, Vector3.UnitX, (V(0, roof - .1f, z), V(0, roof - .1f, z - 1.5f), .22f), (V(0, roof + h, z - 1.2f), V(0, roof + h, z - 1.9f), .05f)); } break;
            }
        }

        private void Gear(string kind, Rng r, float w) => b.Both(() =>
        {
            switch (kind)
            {
                case "spurs": foreach (float z in new[] { 3.3f, -4.3f }) { float x = w * .66f; b.Blade(Surf.Dark, Vector3.UnitX, (V(x, .8f, z + .7f), V(x, .8f, z - .5f), .24f), (V(x + .2f, .05f, z - .2f), V(x + .2f, .05f, z - .7f), .1f)); Pad(Surf.Metal, V(x + .2f, 0, z - .4f), .3f, .08f, .95f); } break;
                case "runners": b.Blade(Surf.Dark, Vector3.UnitX, (V(w * .6f, .75f, 3.9f), V(w * .6f, .75f, -4.8f), .16f), (V(w * .68f, .04f, 3.0f), V(w * .68f, .04f, -5.1f), .12f)); b.Beam(Surf.Metal, V(w * .68f, .04f, -5.2f), V(w * .68f, .04f, 3.4f), .24f, .08f, .2f); break;
                default: foreach (float z in new[] { 3.2f, -4.5f }) { float x = w * .62f; Leg(V(x, .85f, z + .5f), V(x + .25f, 0, z), .07f, Surf.Dark, f => b.Beam(Surf.Metal, f + V(0, .05f, -.45f), f + V(0, .05f, .4f), .24f, .1f, .3f)); } break;
            }
        });
    }
}
