using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;
using BadDerelict.Core.Vehicles;

namespace BadDerelict.Core.Families;

/// <summary>A bunker that has to be somewhere else by morning. Flat plates, narrow windows, steel-shod tyres and a ramp at the back.</summary>
public sealed partial class Halvorn
{
    protected override ShipModel Vehicle(ShipRecipe r) => new Bulwark(r).Build();

    private sealed class Bulwark(ShipRecipe recipe) : VehicleYard(recipe, Paint(new Rng(recipe.Seed).Fork("halvornpaint")).WithWalls(0x8A8F94, 0x33373C, 0x3C4650), Christened)
    {
        private static readonly string[] Christened = ["Paperweight", "Closed on Sundays", "Second Opinion", "Immovable", "Moving Violation", "Load Bearing", "House Call", "Doorstop", "Polite Notice", "Ballast", "Heavy Traffic", "The Long Way", "Kerb Weight", "Statement of Intent", "Unladen", "Firm Handshake"];
        private static readonly Style St = new() { Panel = 1.3f, Plate = 3, Flat = .8f, Bay = .08f, Vent = .12f, Hatch = .1f, PlateHeight = .035f, Gap = .014f, BayDepth = .05f, Split = .5f, AltChance = .06f, TintSpread = .12f, Louvre = Surf.Dark };
        private static readonly Vector3 White = new(.92f, .96f, 1);

        private GearLook Look(string tyres) => new(tyres, "armour", Surf.Dark, Surf.Hull);
        private string Tyres() => Choose("tyres", "plates", "blocks", "lugs");
        private BodyShell Fort(Hull h, float z0, float z1, float panel) { var st = St with { Panel = panel }; var s = Coach(h, st, z0, z1, .08f); s.Bands[2] = Simple(st) with { Bay = 0, PlateHeight = .05f }; s.Bands[3] = Simple(st) with { Main = Surf.Dark }; s.Doors = Simple(st) with { Panel = 9, Bay = 0, Vent = 0, Hatch = 0 }; return s; }
        private float Ramp(float fl, float high) => 90 + MathF.Asin(MathF.Min(.95f, (fl - .13f) / (high + .04f))) * 180 / MathF.PI;

        protected override void BuildScout()
        {
            string nose = Choose("nose", "wedge", "ram", "plates"), roof = Choose("roof", "gun", "hatch", "periscopes"), tail = Choose("tail", "boxes", "spare", "launchers"), tyres = Tyres(), doors = Hinges("front", "suicide"); var r = Chosen();
            float w = r.Range(1.02f, 1.18f), top = r.Range(2.12f, 2.36f), q = r.Range(.53f, .67f), fl = .68f, len = r.Range(2.15f, 2.75f), back = -r.Range(2f, 2.7f), wide = r.Range(1.16f, 1.28f), hood = r.Range(1.36f, 1.46f);
            var h = Hull.FromStations(S(back, w * .5f, 1.42f, w * .66f, 1.3f, w * .7f, 1.1f, w * .6f, .84f, w * .46f, .78f), S(-1.1f, w * .62f, top - .1f, w * .76f, 1.6f, w * .84f, wide, w * .74f, .8f, w * .58f, fl), S(-.95f, w * .72f, top, w * .9f, 1.58f, w, wide, w * .86f, .8f, w * .66f, fl), S(.5f, w * .72f, top, w * .9f, 1.58f, w, wide, w * .86f, .8f, w * .66f, fl),
                S(.95f, w * .7f, 1.62f, w * .84f, 1.5f, w * .94f, wide, w * .8f, .8f, w * .62f, fl), S(1.12f, w * .54f, 1.52f, w * .64f, 1.4f, w * .7f, wide, w * .62f, .82f, w * .48f, fl), S(len, w * .46f, hood - .12f, w * .54f, hood - .24f, w * .58f, 1.04f, w * .5f, .84f, w * .4f, .76f));
            var s = Fort(h, -.92f, .92f, .95f); s.Window(Hull.Top, .55f, .9f, .1f, .46f); s.Window(Hull.Top, .55f, .9f, .54f, .9f); s.Window(0, -.3f, .32f, .22f, .78f); SideDoors(doors, 0, 2, -.52f, .46f);
            Seat(.44f, -.2f); Seat(-.44f, -.2f); Dash(.86f, 1.46f, .44f, .14f, false, .26f); Console(0, -.4f, .3f, .22f, .32f); Lamp(-.5f, White, 1.5f, .3f); s.Build(); Ends(h);

            Gear(Look(tyres)); float zf = len - q * .78f, zb = back + q * .82f, tw = q * .7f, xf = Pair(zf, q, tw, 28, .12f), xb = Pair(zb, q, tw, 0, .12f, min: xf - .06f); Rails(w * .38f, fl - .04f, back + .1f, len - .15f, .13f, .14f, 5);
            foreach (var (x, z) in new[] { (xf, zf), (xb, zb) }) Slabs(Surf.Hull, x + .02f, z, q * 2 + .25f, q * .95f, tw * 1.12f, .08f, .3f, w * .5f); Prow(nose, w * .58f, len, hood - .14f, .78f, xf);
            Bastion(roof, w * .62f, top, -.2f, .3f); b.Both(() => { b.Beam(Surf.Hull, V(w * .8f, .67f, -.86f), V(w * .8f, .67f, .86f), .14f, .14f, .3f); b.Beam(Surf.Dark, V(w * .8f, .58f, -.8f), V(w * .8f, .58f, .8f), .16f, .06f); });
            switch (tail)
            {
                case "boxes": b.Beam(Surf.Hull, V(0, 1.5f, back + .06f), V(0, 1.56f, -1.2f), w * 1.0f, .34f, .1f); foreach (float x in new[] { -.25f, .25f }) b.Beam(Surf.Dark, V(x * w, 1.6f, back + .04f), V(x * w, 1.72f, -1.18f), .07f, .16f, 0); break;
                case "spare": Spare(V(0, 1.36f, back - .1f), -Vector3.UnitZ, q * .85f, tw * .8f); b.Beam(Surf.Dark, V(0, 1.2f, back - .02f), V(0, 1.2f, back + .1f), .3f, .4f); break;
                default: Smoke(w * .62f, 1.5f, -1.45f, 3, .06f); Works("engine", V(0, 1.6f, (back - 1.1f) / 2), Vector3.UnitY, Vector3.UnitZ, w * .8f, .8f, .14f); break;
            }
            b.Both(() => { TailLight(V(w * .5f, 1.12f, back - .04f), .1f, .06f); Pipe(V(w * .34f, .9f, back - .14f), .055f, .3f); }); Whip(V(-w * .55f, top - .05f, -.85f), .9f); Number_(1, .5f, -.76f, .15f, "H");
        }

        protected override void BuildRover()
        {
            string nose = Choose("nose", "wedge", "ram", "plates"), roof = Choose("roof", "gun", "hatch", "periscopes", "dish"), axles = Choose("axles", "four", "six"), flank = Choose("flank", "boxes", "skirts", "cages"), tyres = Tyres(), doors = Hinges("front", "suicide"); var r = Chosen(); bool six = axles == "six";
            float w = r.Range(1.32f, 1.46f), top = r.Range(2.86f, 3.02f), q = r.Range(.64f, .72f), fl = r.Range(.98f, 1.06f), len = r.Range(2.9f, 3.2f), back = six ? -r.Range(3.6f, 3.9f) : -r.Range(2.6f, 2.9f), wide = r.Range(1.46f, 1.56f), hood = r.Range(1.58f, 1.68f), belt = 1.74f;
            var h = Hull.FromStations(S(back, w * .7f, top - .06f, w * .88f, belt + .04f, w * .96f, wide, w * .84f, fl + .16f, w * .7f, fl), S(.6f, w * .7f, top, w * .9f, belt, w, wide, w * .86f, fl + .16f, w * .7f, fl), S(1.3f, w * .68f, belt + .1f, w * .84f, belt - .06f, w * .94f, wide, w * .8f, fl + .16f, w * .64f, fl), S(1.5f, w * .52f, belt, w * .62f, belt - .16f, w * .68f, wide, w * .6f, fl + .16f, w * .48f, fl), S(len, w * .44f, hood - .1f, w * .52f, hood - .26f, w * .56f, wide - .2f, w * .5f, fl + .16f, w * .4f, fl + .06f));
            var s = Fort(h, back + .14f, 1.26f, 1.2f); s.Window(Hull.Top, .68f, 1.2f, .08f, .47f); s.Window(Hull.Top, .68f, 1.2f, .53f, .92f); s.Window(0, -.2f, .44f, .3f, .74f); for (float z = -.78f; z - .34f > back + .3f; z -= .85f) s.Window(0, z - .34f, z, .42f, .72f);
            SideDoors(doors, 0, 2, -.48f, .58f); float high = 1.52f, gh = w * .6f; s.Tailgate("tailgate", gh, fl + .1f, fl + .1f + high, true, Ramp(fl + .1f, high), Surf.Hull, Surf.Dark); Entry(V(0, 0, back - 2.4f), Vector3.UnitZ, "tailgate");
            Seat(.56f, -.02f); Seat(-.56f, -.02f); int rows = six ? 3 : 2; for (int i = 0; i < rows; i++) foreach (float x in new[] { .78f, -.78f }) Seat(x * w / 1.36f, -1.1f - i * .62f, 0, .92f);
            Dash(1.2f, belt - .1f, .56f, .18f, false, .34f); Console(0, -.1f, .5f, .22f, .34f); Lamp(.1f, White); Lamp(-1.6f, White); s.Build(); h.Cap(b, true, Surf.Hull, Surf.Dark, (.05f, .03f), (.05f, -.05f));

            Gear(Look(tyres)); float zf = len - q * .75f, zb = back + q * .95f, tw = q * .7f, xf = Pair(zf, q, tw, 26, .15f), xb = Pair(zb, q, tw, six ? -10 : 0, .15f, min: xf - .05f), zm = zb + q * 2.3f; if (six) Pair(zm, q, tw, 0, .15f, min: xb); Rails(w * .4f, fl - .08f, back + .1f, len - .2f, .17f, .18f, 6);
            Slabs(Surf.Hull, xf + .02f, zf, q * 2 + .3f, q * .95f, tw * 1.12f, .1f, .38f, w * .5f); float a = six ? zm : zb, y = q * 2 + .31f; b.Both(() => { b.Beam(Surf.Hull, V(xb + .02f, y, zb - q * 1.02f), V(xb + .02f, y, a + q * .7f), tw * 1.12f, .1f, .3f); b.Beam(Surf.Hull, V(xb + .02f, y, a + q * .68f), V(xb + .02f, y - .4f, a + q * 1.12f), tw * 1.12f, .1f, .3f); for (float z = zb - q * .8f; z < a + q * .7f; z += q) b.Beam(Surf.Dark, V(Flank(w * .6f, y - .02f, z), y - .02f, z), V(xb, y - .02f, z), .12f, .08f); });
            b.Both(() =>
            {
                switch (flank)
                {
                    case "boxes": for (float z = zb - q * .8f; z < a + q * .3f; z += .72f) { b.Beam(Surf.Hull, V(xb, y + .22f, z), V(xb, y + .22f, z + .64f), tw * .9f, .34f, .1f); b.Beam(Surf.Dark, V(xb + tw * .46f, y + .24f, z + .2f), V(xb + tw * .46f, y + .24f, z + .44f), .03f, .06f, 0); } break;
                    case "skirts": for (float z = zb - q * .9f; z < a + q * .4f; z += .66f) b.Beam(Surf.Accent, V(xb + tw * .66f + (six ? .13f : 0), y - .16f, z), V(xb + tw * .66f + (six ? .13f : 0), y - .16f, z + .6f), .05f, .42f, .2f); break;
                    default: for (int i = 0; i < 4; i++) Tube(Surf.Dark, .022f, V(xb + tw * .4f, y + .12f + i * .16f, zb - q * .8f), V(xb + tw * .4f, y + .12f + i * .16f, a + q * .5f)); for (float z = zb - q * .8f; z <= a + q * .55f; z += .55f) b.Beam(Surf.Dark, V(xb + tw * .4f, y, z), V(xb + tw * .4f, y + .62f, z), .04f, .04f); break;
                }
                TailLight(V(w * .78f, wide + .1f, back - .04f), .1f, .1f); Mirror(V(w * .92f, belt, 1.0f), .24f, .24f);
            });
            Steps(w * .92f, .05f, .5f, fl + .08f, .66f, .16f); Prow(nose, w * .56f, len, hood - .1f, fl + .06f, xf); if (roof == "dish") Dish(V(0, top - .04f, back + 1.0f), .42f); else Bastion(roof, w * .62f, top, -1.2f, .42f); Smoke(w * .6f, top + .02f, .25f, 3, .055f); Whip(V(-w * .6f, top - .04f, back + .3f), 1.0f); Number_(1, .5f, -.95f, .26f, "H");
        }

        protected override void BuildHauler()
        {
            string nose = Choose("nose", "wedge", "ram", "plates"), load = Choose("load", "turret", "mortars", "vault", "tanks"), roof = Choose("roof", "gun", "hatch", "periscopes"), axles = Choose("axles", "six", "eight"), tyres = Tyres(), doors = Hinges("front", "suicide"); var r = Chosen(); bool eight = axles == "eight";
            float w = r.Range(1.5f, 1.64f), q = r.Range(.98f, 1.08f), fl = r.Range(1.76f, 1.84f), top = fl + r.Range(1.66f, 1.74f), belt = fl + .64f, wide = fl + .32f, len = r.Range(4.5f, 4.9f), back = eight ? MathF.Min(-r.Range(5.6f, 5.9f), .66f - q * 6.12f) : -r.Range(4.8f, 5.2f), hood = belt - r.Range(.26f, .36f), deck = 2.62f, bw = w * .62f;
            var h = Hull.FromStations(S(back, bw * .86f, deck - .2f, bw, deck - .34f, bw, 1.9f, bw * .9f, 1.36f, bw * .7f, 1.26f), S(.3f, bw * .9f, deck, bw, deck - .14f, bw, 1.9f, bw * .9f, 1.36f, bw * .7f, 1.26f), S(.42f, w * .72f, top - .06f, w * .9f, belt, w, wide, w * .88f, fl + .12f, w * .7f, fl - .1f), S(1.95f, w * .72f, top, w * .9f, belt, w, wide, w * .88f, fl + .12f, w * .7f, fl - .1f),
                S(2.55f, w * .7f, belt + .12f, w * .86f, belt - .04f, w * .95f, wide, w * .82f, fl + .12f, w * .62f, fl - .1f), S(2.75f, w * .5f, belt, w * .6f, belt - .16f, w * .66f, wide, w * .58f, fl, w * .46f, fl - .2f), S(len, w * .42f, hood - .08f, w * .5f, hood - .28f, w * .56f, wide - .1f, w * .48f, fl - .06f, w * .38f, fl - .26f));
            var s = Fort(h, .52f, 2.5f, 1.4f); s.Window(Hull.Top, 2.02f, 2.46f, .08f, .47f); s.Window(Hull.Top, 2.02f, 2.46f, .53f, .92f); s.Window(0, 1.06f, 1.74f, .24f, .76f); SideDoors(doors, 0, 2, .82f, 1.92f); Seat(.66f, 1.3f); Seat(-.66f, 1.3f); Seat(0, 1.0f, 1, .9f); Dash(2.44f, belt - .06f, .66f, .2f, false, .36f); Lamp(1.2f, White); s.Build(); Ends(h);

            Gear(Look(tyres)); float tw = q * .7f, zf = len - q * .85f, zb = back + q * .8f, step = q * 2.14f; int n = eight ? 3 : 2; float xf = Pair(zf, q, tw, 24, .18f, perch: .7f), xb = Pair(zb, q, tw, eight ? -10 : 0, .18f, perch: .7f, min: xf - .08f), za = zb + step * (n - 1); for (int i = 1; i < n; i++) Pair(zb + step * i, q, tw, 0, .18f, perch: .7f, min: xb);
            Rails(bw * .7f, 1.22f, back + .1f, len - .3f, .24f, .28f, 8); Slabs(Surf.Hull, xf + .03f, zf, q * 2 + .34f, q * .95f, tw * 1.12f, .13f, .5f, w * .48f); float y = q * 2 + .34f; b.Both(() => { b.Beam(Surf.Hull, V(xb + .03f, y, zb - q), V(xb + .03f, y, za + q * .72f), tw * 1.14f, .13f, .3f); b.Beam(Surf.Hull, V(xb + .03f, y - .01f, zb - q * .98f), V(xb + .03f, y - .5f, zb - q * 1.22f), tw * 1.14f, .13f, .3f); b.Beam(Surf.Hull, V(xb + .03f, y - .01f, za + q * .7f), V(xb + .03f, y - .5f, za + q * 1.02f), tw * 1.14f, .13f, .3f); for (float z = zb - q * .8f; z < za + q * .7f; z += q * .9f) { b.Beam(Surf.Dark, V(bw * .9f, y - .04f, z), V(xb, y - .03f, z), .18f, .12f); b.Beam(Surf.Accent, V(xb + tw * .6f, y - .02f, z), V(xb + tw * .6f, y - .02f, z + q * .5f), .05f, .16f, .1f); } });
            Prow(nose, w * .56f, len, hood - .08f, fl - .24f, xf); Steps(w * .94f, 1.38f, .55f, fl + .08f, .7f, .26f); b.Both(() => { Mirror(V(w * .92f, belt + .04f, 2.2f), .3f, .4f); Stack(V(w * .7f, deck - .1f, .16f), top - deck + .4f, .09f); TailLight(V(bw * .75f, 1.9f, back - .04f), .18f, .1f); });
            float z0 = back + .1f, z1 = 0, half = xb * .8f, mid = (z0 + z1) / 2, l = z1 - z0, bed = MathF.Max(deck, y + .1f);
            switch (load)
            {
                case "turret": b.Beam(Surf.Hull, V(0, bed, z0 + .4f), V(0, bed, z1 - .2f), half * 1.5f, .3f, .2f); b.Cylinder(Surf.Dark, V(0, bed + .1f, mid - .3f), V(0, bed + .26f, mid - .3f), half * .62f, Sides(32)); Gun(V(0, bed + .2f, mid - .3f), 1.15f, 2, Surf.Hull); break;
                case "mortars": b.Beam(Surf.Dark, V(0, bed + .02f, z0), V(0, bed + .02f, z1 - .1f), half * 1.9f, .14f, .2f); b.Both(() => { for (int i = 0; i < 3; i++) { float z = float.Lerp(z0 + .7f, z1 - 1.3f, i / 2f); b.Beam(Surf.Hull, V(half * .5f, bed + .3f, z - .45f), V(half * .5f, bed + .3f, z + .45f), half * .7f, .5f, .2f); var at = V(half * .5f, bed + .4f, z - .2f); var to = Vector3.Normalize(V(.12f, 1, .62f)); b.Cylinder(Surf.Dark, at, at + to * .8f, .26f, Sides(22)); b.Cylinder(Surf.Metal, at + to * .7f, at + to * .92f, .2f, Sides(20)); ship.Socket("missile", at + to * .92f, to, .2f); } }); break;
                case "vault": { float tall = 4.18f - bed; b.With(Matrix4x4.CreateTranslation(0, bed, 0), () => { b.Extrude2(Surf.Hull, half * 1.66f, [new(z0 + .1f, 0), new(z1 - .2f, 0), new(z1 - .2f, tall * .72f), new(z1 - .6f, tall), new(z0 + .5f, tall), new(z0 + .1f, tall * .72f)]); b.Both(() => { for (float z = z0 + .5f; z < z1 - .8f; z += .9f) { b.Beam(Surf.Dark, V(half * .84f, .1f, z), V(half * .84f, tall * .8f, z), .1f, .16f, .1f); if (Fine) b.With(Shapes.Frame(V(half * .83f, tall * .45f, z + .45f), V(0, -1, 0), Vector3.UnitX, V(0, 0, -1)), () => Greebles.Patch(b, new Rng((ulong)(z * 100 + 5000)), tall * .5f, .6f, .1f, 1, 3)); } }); b.Cylinder(Surf.Metal, V(0, tall * .5f, z0 + .12f), V(0, tall * .5f, z0 - .0f), tall * .32f, Sides(26)); b.Cylinder(Surf.Accent, V(0, tall * .5f, z0 + .02f), V(0, tall * .5f, z0 - .06f), tall * .16f, 18); }); break; }
                default: for (int i = 0; i < 3; i++) { float z = float.Lerp(z0 + .75f, z1 - .85f, i / 2f), t = MathF.Min(.62f, l * .15f); b.Tank(i == 1 ? Surf.Accent : Surf.Hull, V(-half * .95f, bed + t + .05f, z), V(half * .95f, bed + t + .05f, z), t, Sides(28)); b.Both(() => { b.Beam(Surf.Dark, V(half * .55f, bed - .02f, z), V(half * .55f, bed + t * .5f, z), .16f, t * 1.7f, 0); b.At(V(half * .55f, bed + t + .05f, z), () => b.With(Matrix4x4.CreateRotationY(MathF.PI / 2), () => b.ArcBand(Surf.Dark, t + .02f, .04f, .16f, 0, 360, Sides(28)))); }); } b.Beam(Surf.Dark, V(0, bed, z0), V(0, bed, z1 - .1f), half * 1.7f, .12f, .2f); break;
            }
            Bastion(roof, w * .62f, top, .9f, .4f); Whip(V(-w * .6f, top - .04f, .55f), .7f); Number_(1, .5f, 3.3f, .32f, "H");
        }

        private void Ends(Hull h) { h.Cap(b, false, Surf.Hull, Surf.Dark, (.05f, .02f), (.04f, -.04f)); h.Cap(b, true, Surf.Hull, Surf.Dark, (.05f, .03f), (.05f, -.05f)); }

        private void Prow(string kind, float w, float len, float hood, float low, float track)
        {
            float y = (hood + low) / 2, h = hood - low; ship.Socket("engine", V(0, y, len - .4f), Vector3.UnitZ, h / 2); b.Both(() => { Headlight(V(w * .66f, y + h * .16f, len + .05f), h * .15f, true); b.Beam(Surf.Hull, V(w * .66f, y + h * .36f, len - .02f), V(w * .66f, y + h * .32f, len + .14f), h * .5f, h * .08f, .1f); });
            for (int i = 0; i < 5; i++) b.Beam(Surf.Dark, V(-w * .34f, low + h * (.36f + i * .11f), len - .01f), V(w * .34f, low + h * (.36f + i * .11f), len - .01f), .06f, h * .05f, 0);
            switch (kind)
            {
                case "wedge": b.Extrude2(Surf.Accent, w * 2.1f, [new(len - .1f, low - .1f), new(len + .34f, low - .06f), new(len + .3f, low + h * .1f), new(len - .02f, low + h * .3f), new(len - .1f, low + h * .3f)]); b.Both(() => b.Beam(Surf.Dark, V(w * .7f, low + h * .1f, len + .24f), V(w * .7f, low + h * .1f, len + .4f), h * .12f, h * .16f)); break;
                case "ram": b.Beam(Surf.Dark, V(-w * 1.1f, low + h * .08f, len + .16f), V(w * 1.1f, low + h * .08f, len + .16f), .3f, h * .3f, .25f); b.Both(() => { b.Beam(Surf.Accent, V(w * .5f, low + h * .1f, len + .2f), V(w * .5f, low + h * .1f, len + .48f), h * .34f, h * .24f, .3f); Tube(Surf.Dark, .03f + h * .02f, V(w * .95f, low + h * .1f, len + .2f), V(w * .98f, hood + .04f, len + .2f), V(w * .7f, hood + .1f, len - .1f)); }); break;
                default: b.Both(() => { b.With(Matrix4x4.CreateRotationY(.24f) * Matrix4x4.CreateTranslation(w * .52f, low + h * .14f, len + .14f), () => { b.Beam(Surf.Hull, V(0, 0, -.05f), V(0, 0, .05f), w * 1.0f, h * .42f, .3f); foreach (float x in new[] { -.36f, .36f }) b.Cylinder(Surf.Metal, V(w * x, h * .1f, .04f), V(w * x, h * .1f, .08f), h * .035f, 8); }); }); Winch(V(0, low - .02f, len + .1f), w * .7f); break;
            }
        }

        private void Bastion(string kind, float half, float top, float z, float s)
        {
            switch (kind)
            {
                case "gun": Gun(V(0, top - .04f, z), s, 1, Surf.Hull); break;
                case "hatch": b.Cylinder(Surf.Dark, V(half * .3f, top - .02f, z), V(half * .3f, top + .06f, z), s * 1.0f, Sides(24)); b.Cylinder(Surf.Hull, V(half * .3f, top + .04f, z), V(half * .3f, top + .11f, z), s * .86f, Sides(24)); b.Beam(Surf.Metal, V(half * .3f - s * .3f, top + .14f, z), V(half * .3f + s * .3f, top + .14f, z), .04f, .04f); b.Beam(Surf.Hull, V(-half * .55f, top + .05f, z - s), V(-half * .55f, top + .05f, z + s), half * .5f, .14f, .2f); break;
                default: for (int i = 0; i < 3; i++) { float x = (i - 1) * half * .62f; b.Beam(Surf.Dark, V(x, top - .02f, z + s * .5f), V(x, top + .16f, z + s * .5f), .16f, .13f, .2f); b.Beam(Surf.Glass, V(x, top + .1f, z + s * .5f + .06f), V(x, top + .1f, z + s * .5f + .075f), .12f, .06f, 0); } b.Beam(Surf.Hull, V(0, top + .04f, z - s * 1.4f), V(0, top + .04f, z - s * .2f), half * .9f, .1f, .2f); break;
            }
        }

        private void Smoke(float x, float y, float z, int n, float r) => b.Both(() => { for (int i = 0; i < n; i++) { var p = V(x, y, z - i * r * 2.6f); var d = Vector3.Normalize(V(.55f, .7f, .35f)); b.Cylinder(Surf.Dark, p, p + d * r * 3.6f, r, 12); b.Cylinder(Surf.Metal, p + d * r * 3.4f, p + d * r * 3.8f, r * .7f, 10); } });
    }
}
