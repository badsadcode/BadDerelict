using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;
using BadDerelict.Core.Vehicles;

namespace BadDerelict.Core.Families;

/// <summary>Farm machinery with ambitions. Upright cabs, tractor tyres, and a bracket on everything in case something has to be hung on it.</summary>
public sealed partial class Grubb
{
    protected override ShipModel Vehicle(ShipRecipe r) => new Truck(r).Build();

    private sealed class Truck(ShipRecipe recipe) : VehicleYard(recipe, Paint(new Rng(recipe.Seed).Fork("grubbpaint")).WithWalls(0xB3A27C, 0x4A4238, 0x6A3420), Christened)
    {
        private static readonly string[] Christened = ["Muddy Waters", "Not My Fault", "Second Gear", "Farmer's Tan", "Off the Books", "Pothole Inspector", "Gravel Rash", "Honk If Parts Fall Off", "Company Car", "Pre-Dented", "Shortcut", "Low Mileage", "Tow Me", "Wide Turns", "Runs Fine", "Borrowed Time"];
        private static readonly Style St = Rugged with { Panel = .85f, Plate = 2, PlateHeight = .022f, Gap = .011f, BayDepth = .032f, Bay = .12f, Vent = .1f, Hatch = .1f };
        private static readonly Vector3 Warm = new(1, .8f, .55f);

        private string Tyres() => Choose("tyres", "lugs", "blocks", "chains");
        private GearLook Look(string tyres) => new(tyres, "steel", Surf.Dark, Surf.Accent);

        protected override void BuildScout()
        {
            string nose = Choose("nose", "winch", "bullbar", "grille"), roof = Choose("roof", "rack", "lamps", "bare"), tail = Choose("tail", "bed", "spare", "engine"), tyres = Tyres(), doors = Hinges("front", "suicide", "gull"); var r = Chosen();
            float w = r.Range(.86f, .98f), top = r.Range(2.0f, 2.14f), q = r.Range(.52f, .6f), len = r.Range(2.0f, 2.3f), fl = .66f, belt = 1.42f, back = -r.Range(1.95f, 2.25f), hood = r.Range(1.2f, 1.32f);
            var h = Hull.FromStations(S(back, w * .56f, belt - .16f, w * .62f, belt - .22f, w * .62f, 1.02f, w * .56f, .8f, w * .46f, fl + .08f), S(-1.0f, w * .66f, belt - .1f, w * .74f, belt - .16f, w * .74f, 1.0f, w * .7f, .76f, w * .6f, fl),
                S(-.96f, w * .8f, top - .06f, w, belt, w, 1.02f, w * .93f, .76f, w * .78f, fl), S(.42f, w * .8f, top, w, belt, w, 1.02f, w * .93f, .76f, w * .78f, fl), S(.86f, w * .8f, belt + .04f, w * .92f, belt - .04f, w * .92f, 1.02f, w * .86f, .76f, w * .7f, fl),
                S(.95f, w * .56f, belt, w * .64f, belt - .07f, w * .64f, 1.0f, w * .6f, .78f, w * .5f, fl), S(len, w * .48f, hood, w * .56f, hood - .08f, w * .56f, .98f, w * .52f, .8f, w * .44f, fl + .06f));
            var s = Coach(h, St, -.9f, .84f); s.Bands[1] = Simple(St) with { Main = Surf.Accent, Bay = 0 }; s.Bands[3] = Simple(St) with { Main = Surf.Dark };
            s.Window(Hull.Top, .47f, .82f, .08f, .92f); s.Window(0, -.42f, .3f, .14f, .88f); s.Window(0, -.84f, -.56f, .2f, .84f); SideDoors(doors, 0, 2, -.5f, .38f);
            Seat(.42f, -.18f); Seat(-.42f, -.18f); Dash(.84f, belt - .06f, .42f, .13f, false, .24f); Console(0, -.4f, .3f, .2f, .3f); Lamp(-.2f, Warm, 1.6f, .3f); s.Build(); Ends(h);

            Gear(Look(tyres)); float zf = len - q * .75f, zb = back + q * .8f, tw = q * .62f, xf = Pair(zf, q, tw, 32, .13f), xb = Pair(zb, q, tw, 0, .13f, min: xf - .08f); Rails(w * .4f, fl - .05f, back + .1f, len - .1f, .1f, .12f, 5);
            Slabs(Surf.Accent, xf + .02f, zf, q * 2 + .24f, q * .92f, tw * 1.05f, .035f, .24f, w * .5f); Slabs(Surf.Accent, xb + .02f, zb, q * 2 + .24f, q * .92f, tw * 1.05f, .035f, .24f, w * .5f);
            Nose(nose, w * .6f, len, hood, .75f); Roof(roof, w * .74f, top, -.85f, .36f, r); b.Both(() => { b.Beam(Surf.Dark, V(w * .96f, .72f, -.85f), V(w * .96f, .72f, .8f), .16f, .05f); Mirror(V(w * .93f, belt - .06f, .62f), .2f); });
            switch (tail)
            {
                case "bed": Rack(back, -1.06f, w * .8f, belt - .1f, .3f, open: true); Cargo("bed", back + .08f, -1.12f, w * .7f, belt - .08f, .42f); break;
                case "spare": Spare(V(0, belt + .12f, (back - 1) / 2), Vector3.UnitY, q * .92f, tw); b.Both(() => Tube(Surf.Dark, .03f, V(w * .7f, 1.0f, -1.0f), V(w * .72f, top - .1f, -1.05f), V(w * .5f, belt, back + .1f))); break;
                default: b.Beam(Surf.Mech, V(0, belt + .02f, back + .15f), V(0, belt + .02f, -1.1f), w * .8f, .34f, .2f); Works("engine", V(0, belt + .18f, (back - 1) / 2), Vector3.UnitY, Vector3.UnitZ, w * .7f, MathF.Abs(back + 1.15f), .12f); b.Both(() => Stack(V(w * .52f, belt - .1f, back + .3f), .7f, .05f)); break;
            }
            b.Both(() => TailLight(V(w * .5f, belt - .34f, back - .03f), .12f, .07f)); Pipe(V(w * .3f, .78f, back - .16f), .045f, .3f); Whip(V(-w * .6f, belt - .1f, back + .1f), 1.1f); Number_(2, .4f, 1.45f, .16f, "G"); Hoses(1, -.92f, -.56f, 2, .3f, .3f);
        }

        protected override void BuildRover()
        {
            string nose = Choose("nose", "winch", "bullbar", "grille"), roof = Choose("roof", "rack", "dish", "tanks"), axles = Choose("axles", "four", "six"), tail = Choose("tail", "lockers", "spare", "ladder"), tyres = Tyres(), doors = Hinges("front", "suicide", "gull"); var r = Chosen(); bool six = axles == "six";
            // With six wheels, the fender has to end behind the doors
            float w = r.Range(1.22f, 1.36f), top = r.Range(2.98f, 3.12f), q = r.Range(.6f, .68f), fl = r.Range(.94f, 1.0f), front = r.Range(1.0f, 1.2f), back = six ? MathF.Min(-r.Range(3.3f, 3.7f), front - 1.74f - q * 4.4f) : -r.Range(2.4f, 2.7f), len = front + r.Range(1.5f, 1.75f), belt = 1.8f, hood = r.Range(1.56f, 1.68f), wide = 1.4f;
            var h = Hull.FromStations(S(back, w * .84f, top - .1f, w * .92f, belt, w * .92f, wide, w * .86f, fl + .14f, w * .76f, fl + .04f), S(back + .2f, w * .88f, top, w, belt, w, wide, w * .94f, fl + .14f, w * .8f, fl), S(front - .55f, w * .88f, top, w, belt, w, wide, w * .94f, fl + .14f, w * .8f, fl),
                S(front + .25f, w * .86f, belt + .04f, w * .92f, belt - .05f, w * .92f, wide, w * .86f, fl + .14f, w * .7f, fl), S(front + .35f, w * .58f, belt - .03f, w * .66f, belt - .12f, w * .66f, wide, w * .62f, fl + .14f, w * .5f, fl), S(len, w * .52f, hood, w * .6f, hood - .1f, w * .6f, wide - .05f, w * .56f, fl + .16f, w * .48f, fl + .05f));
            var s = Coach(h, St with { Panel = 1.1f }, back + .1f, front + .22f, .06f); s.Bands[1] = Simple(St) with { Main = Surf.Accent, Bay = 0 }; s.Bands[3] = Simple(St) with { Main = Surf.Dark };
            float d1 = front - .62f, d0 = d1 - 1.0f; s.Window(Hull.Top, front - .48f, front + .2f, .06f, .94f); s.Window(0, d0 + .1f, d1 - .1f, .3f, .92f); for (float z = d0 - .2f; z - .7f > back + .25f; z -= .95f) s.Window(0, z - .7f, z, .36f, .86f);
            SideDoors(doors, 0, 2, d0, d1);
            Seat(.55f, front - .85f); Seat(-.55f, front - .85f); float zs = back + .62f; Seat(.55f, zs); Seat(-.55f, zs); if (six) { Lockers(1, zs + .5f, d0 - .06f, .78f, 2); Lockers(-1, zs + .5f, d0 - .06f, .78f, 2); }
            Dash(front + .2f, belt - .06f, .55f, .16f, false, .34f); Console(0, front - 1.0f, front - .3f, .24f, .34f); Lamp(front - .9f, Warm); Lamp(back + .9f, Warm); s.Build(); Ends(h);

            Gear(Look(tyres)); float zf = len - q * .7f, zb = back + q * (six ? .75f : .8f), tw = q * .62f, xf = Pair(zf, q, tw, 30, .16f), xb = Pair(zb, q, tw, six ? -14 : 0, .16f, min: xf - .06f); if (six) Pair(zb + q * 2.35f, q, tw, 0, .16f, min: xb); Rails(w * .42f, fl - .07f, back + .1f, len - .1f, .13f, .15f, 6);
            Slabs(Surf.Accent, xf + .02f, zf, q * 2 + .3f, q * .95f, tw * 1.05f, .04f, .3f, w * .5f); b.Both(() => { float a = six ? zb + q * 2.35f : zb; b.Beam(Surf.Accent, V(xb, q * 2 + .3f, zb - q), V(xb, q * 2 + .3f, a + q), tw * 1.05f, .04f, .3f); b.Beam(Surf.Accent, V(xb, q * 2 + .29f, zb - q), V(xb, q * 1.5f + .2f, zb - q * 1.3f), tw * 1.05f, .04f, .3f); b.Beam(Surf.Accent, V(xb, q * 2 + .29f, a + q), V(xb, q * 1.5f + .2f, a + q * 1.3f), tw * 1.05f, .04f, .3f); foreach (float z in new[] { zb - q * .7f, a + q * .7f }) b.Beam(Surf.Dark, V(Flank(w * .6f, q * 2 + .25f, z), q * 2 + .25f, z), V(xb, q * 2 + .26f, z), .08f, .06f); });
            Nose(nose, w * .6f, len, hood, fl + .08f); Roof(roof, w * .8f, top, back + .3f, front - .62f, r); Steps(w * .98f, (d0 + d1) / 2, .5f, fl + .05f, .6f, .14f); b.Both(() => { Mirror(V(w * .95f, belt + .02f, front - .3f), .26f, .3f); TailLight(V(w * .72f, belt - .1f, back - .03f), .1f, .2f); });
            switch (tail)
            {
                case "lockers": b.Both(() => { b.Beam(Surf.Accent, V(w * .4f, wide + .1f, back - .17f), V(w * .4f, wide + .1f, back + .02f), w * .66f, .8f, .04f); b.Beam(Surf.Dark, V(w * .4f, wide + .1f, back - .185f), V(w * .4f, wide + .1f, back - .17f), w * .5f, .1f, 0); }); break;
                case "spare": Spare(V(0, 1.95f, back - .16f), -Vector3.UnitZ, q * .95f, tw * .8f); b.Beam(Surf.Dark, V(0, 1.95f, back - .02f), V(0, 1.95f, back + .05f), .4f, .4f); break;
                default: foreach (float x in new[] { -.22f, .22f }) Tube(Surf.Metal, .022f, V(x, fl - .1f, back - .16f), V(x, top + .06f, back - .16f), V(x, top + .06f, back + .3f)); for (float y = fl + .1f; y < top; y += .3f) b.Cylinder(Surf.Metal, V(-.22f, y, back - .16f), V(.22f, y, back - .16f), .016f, 8); break;
            }
            Stack(V(-w * 1.02f, belt - .5f, front + .34f), 1.55f, .05f); Whip(V(w * .75f, top, back + .25f), 1.1f); Number_(1, .5f, back + .75f, .26f, "G"); Hoses(2, back + .3f, back + 1.1f, 3, .2f, .16f);
        }

        protected override void BuildHauler()
        {
            string nose = Choose("nose", "winch", "bullbar", "grille"), load = Choose("load", "tanks", "container", "crane", "flatbed"), axles = Choose("axles", "six", "eight"), roof = Choose("roof", "gun", "rack", "lamps"), tyres = Tyres(), doors = Hinges("front", "suicide"); var r = Chosen(); bool eight = axles == "eight";
            float w = r.Range(1.3f, 1.45f), q = r.Range(.96f, 1.08f), fl = r.Range(1.72f, 1.82f), top = fl + r.Range(1.66f, 1.74f), belt = fl + .72f, hood = belt - r.Range(.24f, .34f), len = r.Range(4.7f, 5.1f), back = eight ? -r.Range(5.7f, 6.1f) : -r.Range(4.5f, 4.9f), bw = w * .5f, deck = fl + .12f, wide = fl + .42f;
            var h = Hull.FromStations(S(back, bw * .8f, deck - .1f, bw, deck - .18f, bw, deck - .3f, bw, fl - .4f, bw * .8f, fl - .5f), S(.5f, bw * .8f, deck - .1f, bw, deck - .18f, bw, deck - .3f, bw, fl - .4f, bw * .8f, fl - .5f), S(.56f, w * .84f, top - .08f, w, belt, w, wide, w * .94f, fl + .06f, w * .8f, fl - .06f), S(2.1f, w * .84f, top, w, belt, w, wide, w * .94f, fl + .06f, w * .8f, fl - .06f),
                S(2.55f, w * .84f, belt + .05f, w * .94f, belt - .04f, w * .94f, wide, w * .88f, fl + .06f, w * .7f, fl - .06f), S(2.64f, w * .6f, belt, w * .7f, belt - .1f, w * .7f, wide, w * .64f, fl, w * .5f, fl - .2f), S(len, w * .52f, hood, w * .62f, hood - .12f, w * .62f, wide - .05f, w * .58f, fl - .1f, w * .48f, fl - .3f));
            var s = Coach(h, St with { Panel = 1.2f, PlateHeight = .03f, Gap = .015f }, .64f, 2.52f, .06f); s.Bands[1] = Simple(St) with { Main = Surf.Accent, Bay = 0 };
            s.Window(Hull.Top, 2.15f, 2.5f, .06f, .94f); s.Window(0, 1.0f, 1.94f, .16f, .9f); SideDoors(doors, 0, 2, .9f, 2.05f); Seat(.62f, 1.4f); Seat(-.62f, 1.4f); Dash(2.5f, belt - .06f, .62f, .2f, false, .34f); Console(0, 1.0f, 2.0f, .34f, .36f); Lamp(1.3f, Warm); s.Build(); Ends(h);

            Gear(Look(tyres)); float tw = q * .66f, zf = len - q * .85f, zb = back + q * .75f, xf = Pair(zf, q, tw, 26, .2f, perch: .7f), step = q * 2.16f, xb = Pair(zb, q, tw, eight ? -12 : 0, .2f, perch: .7f, min: xf - .1f); int n = eight ? 3 : 2; for (int i = 1; i < n; i++) Pair(zb + step * i, q, tw, 0, .2f, perch: .7f, min: xb); float za = zb + step * (n - 1);
            Rails(bw * .8f, fl - .62f, back + .05f, len - .2f, .2f, .26f, 8); Slabs(Surf.Accent, xf + .03f, zf, q * 2 + .34f, q * .95f, tw * 1.05f, .06f, .42f, w * .5f); b.Both(() => { b.Beam(Surf.Dark, V(xb, q * 2 + .36f, zb - q * 1.05f), V(xb, q * 2 + .36f, za + q * .9f), tw * 1.05f, .05f, .3f); for (float z = zb - q * .8f; z < za + q; z += step * .5f) b.Beam(Surf.Dark, V(bw * .8f, q * 2 + .32f, z), V(xb, q * 2 + .32f, z), .1f, .08f); });
            Nose(nose, w * .66f, len, hood, fl - .25f); Steps(w * .96f, 1.48f, .55f, fl + .05f, .62f, .3f); b.Both(() => { Mirror(V(w * .97f, belt + .05f, 2.3f), .3f, .4f); Stack(V(w * .78f, deck - .1f, .3f), top - deck + .45f, .085f); TailLight(V(bw * .8f, fl - .3f, back - .03f), .16f, .1f); b.Tank(Surf.Metal, V(bw + .34f, fl - .5f, .25f + .62f), V(bw + .34f, fl - .5f, za + q + .1f + .02f), .26f, Sides(20)); });
            float z0 = back + .15f, z1 = .1f, y = MathF.Max(deck, q * 2 + .54f), half = MathF.Min(w * 1.25f, xb + tw * .4f); b.Beam(Surf.Dark, V(0, y - .06f, z0), V(0, y - .06f, z1), half * 2, .12f, .2f); for (float z = z0 + .2f; z < z1; z += .7f) b.Beam(Surf.Dark, V(-half * .9f, y - .16f, z), V(half * .9f, y - .16f, z), .12f, .12f);
            switch (load)
            {
                case "tanks": { float t = MathF.Min(half * .46f, (4.3f - y) / 2.06f); b.Both(() => { b.Tank(Surf.Hull, V(half * .48f, y + t * 1.05f, z0 + .1f), V(half * .48f, y + t * 1.05f, z1 - .1f), t, Sides(28)); for (float z = z0 + .7f; z < z1 - .3f; z += 1.1f) { b.At(V(half * .48f, y + t * 1.05f, z), () => b.ArcBand(Surf.Accent, t + .015f, .03f, .1f, 0, 360, Sides(28))); b.Beam(Surf.Dark, V(half * .48f, y, z), V(half * .48f, y + t * .3f, z), t * 1.5f, .14f, 0); } }); b.Beam(Surf.Metal, V(0, y + t * 1.95f, z0 + .4f), V(0, y + t * 1.95f, z1 - .4f), .3f, .04f, 0); break; }
                case "container": b.At(V(0, y + MathF.Min(1.75f, 4.2f - y) / 2, (z0 + z1) / 2), () => ShipParts.Container(b, Surf.Accent, half * 1.9f, MathF.Min(1.75f, 4.2f - y), z1 - z0 - .3f)); break;
                case "crane": { Cargo("deck", z0 + 1.2f, z1 - .1f, half * .88f, y, .7f, .7f); var foot = V(0, y, z0 + .6f); b.Cylinder(Surf.Dark, foot, foot + V(0, .5f, 0), .36f, 20); b.Beam(Surf.Accent, foot + V(0, .4f, 0), foot + V(0, 1.15f, 0), .5f, .5f, .2f); var tip = V(0, 4.0f, z1 - .5f); ShipParts.Truss(b, foot + V(0, 1.1f, 0), tip, .34f, .05f, Surf.Accent); Tube(Surf.Dark, .02f, tip, tip - V(0, .75f, 0)); b.Beam(Surf.Accent, tip - V(0, .95f, 0), tip - V(0, .72f, 0), .16f, .12f); ship.Socket("crane", tip - V(0, .95f, 0), -Vector3.UnitY, .2f); break; }
                default: Rack(z0, z1 - .1f, half * .95f, y, .5f); Cargo("deck", z0 + .1f, z1 - .2f, half * .88f, y, 1.05f, .8f); break;
            }
            if (roof == "gun") Gun(V(0, top - .03f, 1.35f), .42f, 2, Surf.Dark); else Roof(roof, w * .76f, top, .7f, 2.0f, r); Whip(V(-w * .7f, top - .04f, .75f), .8f); Number_(1, .5f, 3.2f, .3f, "G");
        }

        private void Ends(Hull h) { h.Cap(b, false, Surf.Hull, Surf.Dark, (.04f, .02f), (.03f, -.03f)); h.Cap(b, true, Surf.Hull, Surf.Dark, (.04f, .02f), (.04f, -.05f)); }

        private void Nose(string kind, float w, float len, float hood, float low)
        {
            float y = (hood + low) / 2, hi = hood - low; for (int i = 0; i < 7; i++) { float x = (i - 3) * w * .16f; b.Beam(Surf.Metal, V(x, low + hi * .3f, len + .0f), V(x, hood - hi * .22f, len + .0f), .03f, .05f, 0); }
            b.Both(() => Headlight(V(w * .72f, y + hi * .12f, len + .07f), hi * .16f)); b.Beam(Surf.Accent, V(-w * 1.05f, low + hi * .1f, len + .05f), V(w * 1.05f, low + hi * .1f, len + .05f), .14f, hi * .2f, .2f); ship.Socket("engine", V(0, y, len - .4f), Vector3.UnitZ, hi / 2);
            if (kind == "winch") Winch(V(0, low + hi * .14f, len + .2f), w * 1.3f); else if (kind == "bullbar") BullBar(w * .95f, low, hood - .03f, len + .3f, .3f, Surf.Dark, .035f + hi * .012f);
            else b.Both(() => { b.Beam(Surf.Dark, V(w * .95f, low + hi * .1f, len + .1f), V(w * .95f, low + hi * .1f, len + .2f), .1f, .12f); for (int i = 0; i < 3; i++) b.Beam(Surf.Dark, V(0, low + hi * (.36f + i * .17f), len + .045f), V(w * .5f, low + hi * (.36f + i * .17f), len + .045f), .025f, .03f, 0); });
        }

        private void Roof(string kind, float half, float top, float z0, float z1, Rng r)
        {
            switch (kind)
            {
                case "rack": Rack(z0, z1, half, top + .04f, .2f); Cargo("roof", z0 + .08f, z1 - .08f, half * .9f, top + .08f, .34f, .7f); LightBar(top + .22f, z1 + .06f, half * .8f, 4, .055f); break;
                case "lamps": LightBar(top + .17f, z1, half * .92f, 5, .07f); break;
                case "dish": Dish(V(-half * .4f, top - .01f, z0 + .6f), .42f); LightBar(top + .15f, z1, half * .8f, 4, .06f); b.Beam(Surf.Dark, V(half * .45f, top + .08f, z0 + .3f), V(half * .45f, top + .08f, z0 + 1.3f), .5f, .18f, .1f); break;
                case "tanks": foreach (float x in new[] { -.5f, 0, .5f }) b.Tank(x == 0 ? Surf.Accent : Surf.Metal, V(x * half * 1.3f, top + half * .27f + .03f, z0 + .1f), V(x * half * 1.3f, top + half * .27f + .03f, z1 - .3f), half * .27f, Sides(18)); foreach (float t in new[] { .25f, .7f }) b.Beam(Surf.Dark, V(-half, top + .08f, float.Lerp(z0, z1, t)), V(half, top + .08f, float.Lerp(z0, z1, t)), .1f, .16f); LightBar(top + .16f, z1, half * .8f, 3, .06f); break;
                default: b.Block(Surf.Dark, V(half * .3f, top, (z0 + z1) / 2), half * .6f, .05f, half * .6f, .01f); break;
            }
        }
    }
}
