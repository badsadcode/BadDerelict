using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

/// <summary>A strongbox with thrusters. The hull is pipes and boxes, and armour slabs are bolted on wherever somebody once got hurt.</summary>
public sealed partial class Halvorn
{
    protected override ShipModel Dropship(ShipRecipe r) => new Casket(r).Build();

    private sealed class Casket(ShipRecipe recipe) : DropshipYard(recipe, Paint(new Rng(recipe.Seed).Fork("halvornpaint")).WithWalls(0x8A8F94, 0x33373C, 0x3C4650), Christened)
    {
        private static readonly string[] Christened = ["Hard Landing", "Eight Good Reasons", "Blunt Instrument", "Door Prize", "Paperweight", "Terms of Delivery", "Dead Weight", "Heavy Handed", "Solid Advice", "Brick With Ambitions", "Gravity Assisted", "Dent Pending", "Percussive Greeting", "Doorstop", "Return to Sender", "Mostly Armour"];
        private static readonly Style St = new() { Panel = 2.1f, Plate = 3, Flat = .8f, Bay = .1f, Vent = .16f, Hatch = .08f, PlateHeight = .06f, Gap = .028f, BayDepth = .12f, Split = .7f, AltChance = .06f, TintSpread = .16f, Louvre = Surf.Dark };

        protected override void Shape()
        {
            string armour = Choose("armour", "skirts", "shoulders", "slabs"), drive = Choose("drive", "cans", "blocks", "gimbals", "sponsons"), nose = Choose("nose", "ram", "visor", "jowls", "wedge"), roof = Choose("roof", "turret", "hatches", "radiators", "keel"), gear = Choose("gear", "stilts", "slabs", "tracks");
            var r = rng.Fork("proportions"); float w = r.Range(2.25f, 2.34f), top = r.Range(3.7f, 3.78f), bot = .58f; var p = Plan(r, top); float zb = p.GlassFoot.X, yb = p.GlassFoot.Y, len = nose == "wedge" ? r.Range(6.1f, 6.4f) : r.Range(5.65f, 6), front = nose == "wedge" ? .95f : yb - r.Range(.05f, .3f);
            float[] S(float z, float x, float t, float u) { float h = t - u; return [z, x * .88f, t, x, t - h * .12f, x, u + h * .42f, x * .95f, u + h * .38f, x * .97f, u + h * .1f, x * .87f, u]; }
            var core = Hull.FromStations(S(Tail, w * .97f, top - .06f, bot + .06f), S(-5.4f, w, top, bot), S(p.GlassTop.X, w, top, bot), S(zb, w * .94f, yb, bot), S(len, w * .84f, front, nose == "wedge" ? .6f : .7f));
            var s = Simple(St); var g = rng.Fork("guts"); ulong side = g.NextU64(); DressAll(b, core, rng.Fork("core"), s, core.Z0, core.Z1, new() { [Hull.Top] = s with { Bay = 0 }, [3] = Fine ? null : s with { Main = Surf.Mech, Plate = 0 }, [1] = s with { Bay = 0 } });
            if (Fine) b.Both(() => core.Guts(b, new Rng(side), 3, core.Z0, core.Z1, .8f, .1f, .12f));
            core.Cap(b, false, Surf.Hull, Surf.Dark, (.03f, .06f), (.07f, .05f)); core.Cap(b, true, Surf.Hull, Surf.Mech, (.08f, .08f), (.16f, -.08f)); GlassFrame(p, Surf.Hull, .2f, .16f); TailSides(w * .95f, 2, 1.6f);

            Armour(armour, r, w, top); Drive(drive, r, w); Nose(nose, r, w, len, front); Roof(roof, r, top); Gear(gear, w);
            if (Detail < 2) b.Both(() => b.With(core.FrameAt(1, .3f, 1.1f, .062f), () => ShipParts.Marking(b, $"H-{Number}", .4f)));
            ship.NavLights(V(w + .05f, 3.2f, 3.7f), .13f); Rooms(p, core, V(.9f, .93f, 1));
        }

        /// <summary>Armour plate in the plane of z and y, its outer face at x + thick/2, with every edge bevelled.</summary>
        private void Slab(string id, float x, float thick, float y0, float y1, float z0, float z1, float rake = 0, Surf main = Surf.Hull)
        {
            float bev = MathF.Min(.3f, (z1 - z0) * .15f), h = y1 - y0; float[] Q(float z, float k, float d) => [z, thick * .2f * k, y1 - (1 - k) * h * .3f + d, thick * .5f * k, y1 - h * .1f - (1 - k) * h * .2f + d, thick * .5f * k, y0 + h * .1f + (1 - k) * h * .2f + d, thick * .2f * k, y0 + (1 - k) * h * .3f + d];
            var q = Hull.FromStations(Q(z0, .55f, 0), Q(z0 + bev, 1, 0), Q(z1 - bev, 1, rake), Q(z1, .55f, rake)); b.At(V(x, 0, 0), () => { var s = Simple(St with { Main = main, Bay = 0, Vent = .06f }); DressAll(b, q, rng.Fork(id), s, q.Z0, q.Z1); q.Cap(b, false, Surf.Hull, Surf.Dark, (.1f, .02f)); q.Cap(b, true, Surf.Hull, Surf.Dark, (.1f, .02f)); });
        }

        private void Armour(string kind, Rng r, float w, float top) => b.Both(() =>
        {
            switch (kind)
            {
                case "skirts": { float z = r.Range(-.6f, .8f); Slab("skirta", w + .16f, .3f, .35f, 1.75f, z + .1f, 4.4f, r.Range(0, .25f)); Slab("skirtb", w + .16f, .3f, .35f, 1.75f, -5.7f, z - .1f); break; }
                case "shoulders": Slab("shoulder", w + .1f, .5f, 2.35f, top + .1f, -5.8f, r.Range(-.5f, 1.6f)); Slab("cheek", w + .06f, .3f, .8f, 1.9f, 1.8f, 4.9f, -.1f, Surf.Accent); break;
                default: { float z = -5.8f; int n = r.Int(3, 4); float l = (4.2f - z) / n; for (int i = 0; i < n; i++) Slab("slab" + i, w + .1f, .34f, i % 2 == 0 ? .7f : 1.05f, i % 2 == 0 ? 2.9f : 3.3f, z + i * l + .06f, z + (i + 1) * l - .06f, 0, i == 1 ? Surf.Accent : Surf.Hull); break; }
            }
        });

        private void Can(float x, float y, float z, float q, float l = 1.6f)
        {
            b.At(V(x, y, z), () => { b.SmoothDegrees = 35; b.Lathe(i => i is 3 or 7 ? Surf.Metal : i == 5 ? Surf.Hull : Surf.Dark, [new(0, .08f), new(q * .8f, -.1f), new(q * .98f, 0), new(q * 1.02f, .06f), new(q * 1.02f, l * .24f), new(q * .9f, l * .28f), new(q * .9f, l * .62f), new(q * 1.04f, l * .66f), new(q * 1.04f, l * .92f), new(q * .6f, l), new(0, l)], Sides(24)); b.SmoothDegrees = 28; });
            Nozzle(V(x, y, z + .05f), q * .8f, MathF.Min(q, z + MaxZ));
        }

        private void Drive(string kind, Rng r, float w)
        {
            float x = r.Range(3.4f, 3.75f), y = r.Range(2.2f, 3.1f); b.Both(() =>
            {
                switch (kind)
                {
                    case "cans": foreach (float s in new[] { -1f, 1f }) { b.Beam(Surf.Mech, V(w - .2f, y + s * .6f, -4.2f), V(x, y + s * .6f, -4.2f), .7f, .4f, .2f); Can(x, y + s * .6f, -5.6f, .54f, 2.2f); } b.Beam(Surf.Hull, V(x + .4f, y, -5.2f), V(x + .4f, y, -3.6f), .3f, 1.5f, .3f); break;
                    case "blocks": foreach (var (z, h) in new[] { (r.Range(-.4f, .9f), y), (-4.4f, y - .4f) }) { b.Beam(Surf.Dark, V(w - .3f, h, z), V(x - .2f, h, z), .7f, .5f, .2f); b.Beam(Surf.Hull, V(x + .1f, h, z - .9f), V(x + .1f, h, z + .9f), 1.3f, 1.05f, .22f); b.Beam(Surf.Accent, V(x + .1f, h, z - .3f), V(x + .1f, h, z + .3f), 1.36f, 1.11f, .22f); b.At(V(x + .1f, h - .5f, z), () => { b.Beam(Surf.Dark, V(0, 0, -.6f), V(0, 0, .6f), .9f, .16f, .1f); b.Beam(Surf.Glow, V(0, -.07f, -.5f), V(0, -.07f, .5f), .7f, .06f, 0); }); Nozzle(V(x + .1f, h, z - .85f), .4f, .5f); } break;
                    case "gimbals": { float z = r.Range(-3.4f, -1.4f), q = .86f; b.Cylinder(Surf.Dark, V(w - .3f, y, z), V(x - q + .15f, y, z), .42f, 16); b.With(Matrix4x4.CreateRotationX(r.Range(-.7f, -.2f)) * Matrix4x4.CreateTranslation(x, y, z), () => { b.Cylinder(Surf.Hull, V(0, 0, -.7f), V(0, 0, 1.1f), q * .86f, 18); foreach (float a in new[] { -.4f, .5f }) b.Cylinder(Surf.Accent, V(0, 0, a), V(0, 0, a + .22f), q * .92f, 18); b.Cylinder(Surf.Mech, V(0, 0, 1.1f), V(0, 0, 1.25f), q * .6f, 18); b.Both(() => b.Beam(Surf.Dark, V(q * .9f, 0, -.35f), V(q * .9f, 0, .6f), .16f, .5f)); Nozzle(V(0, 0, -.65f), q * .74f, .8f); }); break; }
                    default: { float z1 = r.Range(-1.2f, .8f); Slab("sponson", x - .1f, 1.7f, y - .75f, y + .75f, -5.6f, z1, r.Range(-.3f, .2f)); b.Beam(Surf.Mech, V(w - .2f, y, -4.6f), V(x - .8f, y, -4.6f), 1.4f, .9f, .1f); foreach (float s in new[] { -.36f, .36f }) Nozzle(V(x - .1f + s, y, -5.5f), .32f, .6f); Gun(V(x, y - .1f, z1 + .2f), 1, .07f); break; }
                }
            });
        }

        private void Nose(string kind, Rng r, float w, float len, float front)
        {
            float m = (front + .7f) / 2; switch (kind)
            {
                case "ram": b.Beam(Surf.Accent, V(0, m, len - .3f), V(0, m, 6.4f), 1.5f, .7f, .25f); b.Both(() => { b.Beam(Surf.Dark, V(w * .56f, m, len - .2f), V(w * .56f, m, 6.2f), .4f, .9f, .2f); Lamp(V(w * .74f, m + .1f, len), .12f); }); break;
                case "visor": b.Both(() => { b.Beam(Surf.Hull, V(w * .8f, yTop - .1f, 4.0f), V(w * .8f, yTop - .1f, r.Range(4.6f, 4.75f)), .5f, .4f, .2f); Gun(V(w * .8f, .95f, len - .1f), .9f); Lamp(V(w * .35f, m, len + .02f), .14f); }); b.Beam(Surf.Hull, V(-w * .82f, yTop + .08f, 4.2f), V(w * .82f, yTop + .08f, 4.2f), .7f, .16f, .2f); break;
                case "jowls": b.Both(() => { b.At(V(w * .82f, 0, 0), () => b.Extrude2(Surf.Hull, .55f, [new(3.9f, .45f), new(6.1f, .5f), new(6.42f, .8f), new(6.2f, 1.4f), new(4.6f, 1.7f), new(3.9f, 1.6f)])); b.Beam(Surf.Accent, V(w * .82f, 1.0f, 5.2f), V(w * .82f, 1.0f, 5.7f), .6f, .5f, .1f); Lamp(V(w * .4f, m, len + .02f), .13f); }); b.Beam(Surf.Mech, V(-w * .5f, .8f, len), V(w * .5f, .8f, len), .3f, .3f, .2f); break;
                default: for (int i = 0; i < 3; i++) b.Beam(i == 1 ? Surf.Accent : Surf.Dark, V((i - 1) * w * .5f, front + .3f - .05f * MathF.Abs(i - 1), len - .8f), V((i - 1) * w * .5f, front + .04f, len + .02f), .3f, .12f, .2f); b.Both(() => Gun(V(w * .9f, 1.05f, len - .7f), .9f)); break;
            }
        }
        private const float yTop = 3.72f;

        private void Roof(string kind, Rng r, float top)
        {
            switch (kind)
            {
                case "turret": { float z = r.Range(-3, 1.4f); b.Cylinder(Surf.Dark, V(0, top - .05f, z), V(0, top + .12f, z), .85f, 20); b.At(V(0, top + .1f, z), () => { b.Block(Surf.Hull, Vector3.Zero, 1.1f, .4f, 1.3f, .14f); b.Block(Surf.Accent, V(0, 0, -.5f), 1.2f, .3f, .4f, .06f); foreach (float x in new[] { -.2f, .2f }) b.Cylinder(Surf.Metal, V(x, .22f, .5f), V(x, .22f, 1.9f), .06f, 8); }); ship.Socket("turret", V(0, top + .32f, z), Vector3.UnitY, .9f); break; }
                case "hatches": foreach (float z in new[] { r.Range(1.6f, 2.8f), -.6f, -3.6f }) { b.Cylinder(Surf.Dark, V(0, top - .05f, z), V(0, top + .16f, z), .62f, 18); b.Cylinder(Surf.Accent, V(0, top + .14f, z), V(0, top + .24f, z), .52f, 18); } b.Both(() => { b.Beam(Surf.Hull, V(1.35f, top + .08f, -5.3f), V(1.35f, top + .08f, 2.8f), .7f, .3f, .3f); }); break;
                case "radiators": { int n = r.Int(5, 8); float z0 = -5.2f, z1 = r.Range(1, 3); for (int i = 0; i < n; i++) { float z = float.Lerp(z0, z1, (float)i / (n - 1)); b.Beam(Surf.Metal, V(-1.45f, top + .27f, z), V(1.45f, top + .27f, z - .001f), .07f, .52f, 0); } foreach (float x in new[] { -.9f, .9f }) b.Beam(Surf.Dark, V(x, top + .08f, z0 - .2f), V(x, top + .08f, z1 + .2f), .2f, .2f); break; }
                default: { float z = r.Range(1.4f, 3.4f); var h = Hull.FromStations([-5.9f, .3f, top + .4f, .5f, top + .1f, .55f, top - .1f], [-4.8f, .5f, MaxY - .13f, .8f, top + .25f, .95f, top - .1f], [z - 1.4f, .5f, MaxY - .13f, .8f, top + .25f, .95f, top - .1f], [z, .3f, top + .12f, .5f, top + .05f, .6f, top - .1f]); var s = Simple(St with { Main = Surf.Accent, Bay = 0 }); DressAll(b, h, rng.Fork("keel"), s, h.Z0, h.Z1); h.Cap(b, false, Surf.Dark, Surf.Mech, (.1f, .02f)); h.Cap(b, true, Surf.Dark, Surf.Dark, (.1f, .02f)); break; }
            }
        }

        private void Gear(string kind, float w) => b.Both(() =>
        {
            switch (kind)
            {
                case "stilts": foreach (float z in new[] { 3.2f, -4.4f }) { Leg(V(w * .7f, .95f, z), V(w * .95f, 0, z), .12f, Surf.Hull, f => { Pad(Surf.Dark, f, .75f, .09f, .75f); Pad(Surf.Metal, f + V(0, .01f, 0), .4f, .16f, .4f); }); b.Beam(Surf.Dark, V(w * .7f, .75f, z - .7f), V(w * .9f, .15f, z), .1f, .1f); } break;
                case "slabs": foreach (float z in new[] { 3f, -.6f, -4.3f }) { b.Beam(Surf.Hull, V(w * .72f, .3f, z - .5f), V(w * .72f, .3f, z + .5f), .5f, .6f, .15f); Pad(Surf.Dark, V(w * .72f, 0, z), .8f, .1f, 1.3f); } break;
                default: b.At(V(w * .78f, 0, 0), () => { foreach (var (a, e) in new[] { (1.6f, 4.3f), (-5, -1.4f) }) { b.Extrude2(Surf.Dark, .5f, [new(a + .15f, 0), new(e - .3f, 0), new(e, .3f), new(e - .2f, .62f), new(a + .1f, .62f), new(a - .1f, .3f)]); for (float z = a + .3f; z < e - .3f; z += .55f) b.Cylinder(Surf.Metal, V(-.28f, .24f, z), V(.28f, .24f, z), .18f, 12); } }); break;
            }
        });
    }
}
