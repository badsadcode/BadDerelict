using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;
using BadDerelict.Core.Vehicles;

namespace BadDerelict.Core.Families;

/// <summary>Things that chase other things. Low wedges with the cabin pushed back, blades over the wheels, and doors that make an entrance.</summary>
public sealed partial class Kestrane
{
    protected override ShipModel Vehicle(ShipRecipe r) => new Prowler(r).Build();

    private sealed class Prowler(ShipRecipe recipe) : VehicleYard(recipe, Paint(new Rng(recipe.Seed).Fork("kestranepaint")).WithWalls(0x7C848C, 0x24282E, 0x5E1A1E), Christened)
    {
        private static readonly string[] Christened = ["Dust Devil", "Jackal", "Right of Way", "Tailgater", "Quick Word", "Pursuit Special", "Coyote", "No Brakes", "Hard Shoulder", "Night Errand", "Apex", "Viper Season", "Last Exit", "Points on Licence", "Rattlesnake", "Overtake"];
        private static readonly Style St = Sleek with { Panel = 1.1f, Plate = 2.4f, PlateHeight = .016f, Gap = .01f, BayDepth = .028f, Hatch = .06f };
        private static readonly Vector3 Cold = new(.62f, .8f, 1);

        private GearLook Look(string tyres) => new(tyres, "turbine", Surf.Metal, Surf.Hull);
        private string Tyres() => Choose("tyres", "chevrons", "blocks", "chains");
        /// <summary>Everything narrows towards the nose and leans forward.</summary>
        private Vector3 Fast => V(0, 0, 1);

        protected override void BuildScout()
        {
            string nose = Choose("nose", "splitter", "tusks", "guns"), tail = Choose("tail", "thruster", "wing", "cage"), roof = Choose("roof", "scoop", "lamps", "bare"), tyres = Tyres(), doors = Hinges("scissor", "gull", "suicide"); var r = Chosen();
            float w = r.Range(.92f, 1.04f), top = r.Range(1.94f, 2.04f), len = r.Range(2.35f, 2.7f), back = -r.Range(2.0f, 2.3f), q = r.Range(.5f, .57f), fl = .54f, tip = r.Range(.8f, .9f), hump = r.Range(1.2f, 1.34f);
            var h = Hull.FromStations(S(back, w * .46f, hump - .14f, w * .62f, 1.04f, w * .68f, .92f, w * .6f, .7f, w * .46f, .64f), S(-1.0f, w * .56f, hump + .14f, w * .84f, 1.18f, w * .92f, .95f, w * .84f, .64f, w * .66f, fl + .02f), S(-.42f, w * .6f, top - .02f, w * .92f, 1.26f, w, .95f, w * .9f, .62f, w * .72f, fl),
                S(.06f, w * .58f, top, w * .92f, 1.24f, w, .93f, w * .9f, .62f, w * .72f, fl), S(1.2f, w * .44f, 1.12f, w * .6f, 1.02f, w * .68f, .86f, w * .62f, .64f, w * .52f, fl + .02f), S(len, w * .14f, tip, w * .2f, tip - .04f, w * .25f, tip - .1f, w * .22f, .66f, w * .16f, .63f));
            var s = Coach(h, St, -.92f, 1.14f, .045f); s.Bands[1] = Simple(St) with { Main = Surf.Accent, Bay = 0 }; s.Bands[3] = Simple(St) with { Main = Surf.Dark };
            s.Window(Hull.Top, .1f, .98f, .05f, .95f); s.Window(0, -.4f, .4f, .16f, .86f); s.Window(0, .56f, .98f, .16f, .8f); s.Window(Hull.Top, -.88f, -.5f, .12f, .88f);
            SideDoors(doors, 0, 2, -.5f, .5f); Seat(.4f, -.38f, 1, .94f); Seat(-.4f, -.38f, 1, .94f); Dash(.96f, 1.08f, .4f, .2f, true, .3f); Console(0, -.6f, .5f, .2f, .3f); Lamp(-.36f, Cold, 1.4f, .2f); s.Build(); Ends(h);

            Gear(Look(tyres)); float zf = len - q * 1.55f, zb = back + q * 1.0f, tw = q * .68f, xb = Pair(zb, q, tw, 0, .14f), xf = Pair(zf, q, tw, 30, .14f, min: xb - .12f); Rails(w * .3f, fl - .06f, back + .1f, len - .7f, .09f, .1f, 5, Surf.Dark);
            Talon(xf, zf, q, tw, .75f, w * .4f, .14f); Talon(xb, zb, q, tw, 1.0f, w * .55f, .14f); b.Both(() => { b.Blade(Surf.Accent, Vector3.UnitX, (V(w * .84f, .46f, .95f), V(w * .84f, .46f, -.6f), .07f), (V(w * 1.05f, .56f, .7f), V(w * 1.05f, .56f, -.7f), .03f)); Tube(Surf.Metal, .03f, Off(1, .2f, -1.05f), V(w * .72f, 1.16f, -1.5f), V(w * .5f, 1.08f, back + .06f)); });
            Snout(nose, w * .26f, len, tip, .63f);
            switch (tail)
            {
                case "thruster": Thruster(V(0, .92f, back + .1f), w * .8f, .26f); b.Both(() => Fin(V(w * .56f, 1.05f, -1.3f), .52f, .85f, .22f)); break;
                case "wing": b.Both(() => { Fin(V(w * .58f, 1.0f, -1.45f), .66f, .6f, .1f); Pipe(V(w * .3f, .86f, back - .12f), .06f, .3f); }); b.Blade(Surf.Accent, Vector3.UnitY, (V(-w * .85f, 1.7f, -1.6f), V(-w * .85f, 1.7f, -2.0f), .03f), (V(0, 1.74f, -1.5f), V(0, 1.74f, -2.0f), .05f), (V(w * .85f, 1.7f, -1.6f), V(w * .85f, 1.7f, -2.0f), .03f)); break;
                default: b.Both(() => { Tube(Surf.Dark, .035f, V(w * .52f, top - .06f, -.5f), V(w * .56f, top + .02f, -1.0f), V(w * .62f, .98f, back + .02f)); Tube(Surf.Dark, .028f, V(w * .56f, top - .02f, -1.0f), V(w * .7f, 1.1f, -1.25f)); Pipe(V(w * .3f, .86f, back - .12f), .06f, .3f); }); Tube(Surf.Dark, .028f, V(-w * .56f, top + .01f, -1.0f), V(w * .56f, top + .01f, -1.0f)); Works("engine", V(0, hump - .03f, -1.55f), Vector3.UnitY, Vector3.UnitZ, w * .6f, .7f, .12f); break;
            }
            b.Both(() => TailLight(V(w * .46f, .98f, back - .02f), .24f, .035f)); Crown(roof, w * .5f, top, -.36f, .06f); Whip(V(w * .4f, hump, -1.3f), .9f, -.3f); Number_(2, .45f, .86f, .15f, "K"); if (tail != "thruster") ship.Socket("engine", V(0, .9f, back), -Vector3.UnitZ, .3f);
        }

        protected override void BuildRover()
        {
            string nose = Choose("nose", "splitter", "tusks", "guns"), tail = Choose("tail", "wing", "cells", "fins"), roof = Choose("roof", "scoop", "lamps", "turret", "bare"), axles = Choose("axles", "four", "six"), tyres = Tyres(), doors = Hinges("scissor", "gull", "suicide"); var r = Chosen(); bool six = axles == "six";
            float w = r.Range(1.24f, 1.38f), top = r.Range(2.62f, 2.8f), len = r.Range(3.3f, 3.7f), back = six ? -r.Range(3.6f, 3.9f) : -r.Range(2.7f, 3.0f), q = r.Range(.62f, .7f), fl = .86f, tip = r.Range(1.24f, 1.36f), hip = r.Range(2.2f, 2.4f);
            var h = Hull.FromStations(S(back, w * .52f, hip - .1f, w * .74f, 1.72f, w * .8f, 1.42f, w * .72f, 1.04f, w * .56f, .96f), S(back + .5f, w * .58f, hip + .06f, w * .88f, 1.8f, w * .96f, 1.4f, w * .88f, .98f, w * .7f, fl), S(-.7f, w * .6f, top - .04f, w * .93f, 1.86f, w, 1.4f, w * .92f, .96f, w * .74f, fl),
                S(.45f, w * .58f, top, w * .93f, 1.84f, w, 1.38f, w * .92f, .96f, w * .74f, fl), S(1.85f, w * .46f, 1.58f, w * .64f, 1.46f, w * .72f, 1.3f, w * .66f, .98f, w * .54f, fl + .03f), S(len, w * .16f, tip, w * .22f, tip - .06f, w * .27f, tip - .16f, w * .24f, 1.02f, w * .18f, .98f));
            var s = Coach(h, St with { Panel = 1.4f }, back + .45f, 1.78f, .055f); s.Bands[1] = Simple(St with { Panel = 1.4f }) with { Main = Surf.Accent, Bay = 0 }; s.Bands[3] = Simple(St) with { Main = Surf.Dark };
            s.Window(Hull.Top, .5f, 1.66f, .05f, .95f); s.Window(0, -.38f, .62f, .2f, .84f); s.Window(0, .86f, 1.58f, .16f, .8f); for (float z = -.72f; z - .75f > back + .55f; z -= 1.0f) s.Window(0, z - .75f, z, .42f, .8f);
            SideDoors(doors, 0, 2, -.5f, .74f); Seat(.52f, .1f); Seat(-.52f, .1f); Seat(.5f, -1.15f); Seat(-.5f, -1.15f); if (six) { Seat(.48f, -2.25f); Seat(-.48f, -2.25f); }
            Dash(1.5f, 1.54f, .52f, .24f, true, .36f); Console(0, -.15f, 1.0f, .24f, .34f); Lamp(-.1f, Cold); Lamp(-1.5f, Cold); s.Build(); Ends(h);

            Gear(Look(tyres)); float zf = len - q * 1.7f, zb = back + q * .95f, tw = q * .66f, xb = Pair(zb, q, tw, six ? -10 : 0, .17f), xf = Pair(zf, q, tw, 30, .17f, min: xb - .14f); if (six) { float zm = zb + q * 2.4f; xb = MathF.Max(xb, Pair(zm, q, tw, 0, .17f, min: xb)); Talon(xb, zm, q, tw, .8f, w * .6f, .17f); }
            Rails(w * .34f, fl - .08f, back + .15f, len - .9f, .12f, .14f, 6); Talon(xf, zf, q, tw, .85f, w * .45f, .17f); Talon(xb, zb, q, tw, 1.0f, w * .55f, .17f); Steps(w * .96f, .12f, .46f, fl + .04f, .7f, .12f); Snout(nose, w * .28f, len, tip, .98f);
            switch (tail)
            {
                case "wing": b.Both(() => Fin(V(w * .6f, hip - .3f, back + .75f), .95f, .85f, .1f)); b.Blade(Surf.Accent, Vector3.UnitY, (V(-w * .9f, hip + .6f, back + .55f), V(-w * .9f, hip + .6f, back + .05f), .04f), (V(0, hip + .66f, back + .7f), V(0, hip + .66f, back + .05f), .07f), (V(w * .9f, hip + .6f, back + .55f), V(w * .9f, hip + .6f, back + .05f), .04f)); break;
                case "cells": b.Both(() => { b.Tank(Surf.Metal, V(w * .3f, Roof(w * .3f, back + .3f) + .24f, back + .1f), V(w * .3f, Roof(w * .3f, -1.1f) + .22f, -1.1f), .2f, Sides(18)); foreach (float t in new[] { .25f, .7f }) { float z = float.Lerp(back, -1.1f, t), y = Roof(w * .3f, z); b.Beam(Surf.Dark, V(w * .3f, y - .02f, z), V(w * .3f, y + .16f, z), .3f, .1f); } }); break;
                default: b.Both(() => Fin(V(w * .5f, hip - .04f, back + 1.0f), .75f, 1.1f, .34f)); break;
            }
            Thruster(V(0, 1.42f, back + .1f), w * .7f, .34f); b.Both(() => TailLight(V(w * .52f, 1.76f, back - .02f), .36f, .045f)); if (roof == "turret") Gun(V(0, top - .05f, -.3f), .34f, 2, Surf.Dark); else Crown(roof, w * .54f, top, -.62f, .42f); Whip(V(w * .4f, hip, back + .7f), 1.0f, -.35f); Number_(2, .42f, -1.4f, .24f, "K");
        }

        protected override void BuildHauler()
        {
            string nose = Choose("nose", "splitter", "tusks", "guns"), load = Choose("load", "missiles", "cells", "racks"), axles = Choose("axles", "six", "eight"), roof = Choose("roof", "turret", "scoop", "lamps"), tyres = Tyres(), doors = Hinges("scissor", "suicide", "gull"); var r = Chosen(); bool eight = axles == "eight";
            float w = r.Range(1.34f, 1.5f), q = r.Range(.86f, .96f), fl = 1.5f, top = fl + r.Range(1.62f, 1.76f), len = r.Range(5.2f, 5.7f), back = eight ? -r.Range(5.3f, 5.65f) : -r.Range(4.6f, 5.0f), tip = r.Range(1.96f, 2.1f), deck = r.Range(1.96f, 2.04f), wide = fl + .5f, spine = w * .56f;
            var h = Hull.FromStations(S(back, spine * .7f, deck, spine * .94f, deck - .1f, spine, deck - .24f, spine * .94f, 1.36f, spine * .7f, 1.26f), S(.35f, spine * .8f, deck + .08f, spine * .96f, deck - .06f, spine, deck - .24f, spine * .94f, 1.36f, spine * .8f, 1.26f), S(.95f, w * .62f, top - .16f, w * .94f, fl + .92f, w, wide, w * .92f, fl + .1f, w * .74f, fl),
                S(1.5f, w * .62f, top, w * .94f, fl + .92f, w, wide, w * .92f, fl + .1f, w * .74f, fl), S(3.5f, w * .46f, fl + .86f, w * .62f, fl + .7f, w * .7f, wide - .04f, w * .64f, fl + .08f, w * .5f, fl - .02f), S(len, w * .18f, tip, w * .24f, tip - .08f, w * .29f, tip - .2f, w * .25f, 1.6f, w * .2f, 1.54f));
            var s = Coach(h, St with { Panel = 1.7f, PlateHeight = .022f }, 1.0f, 3.42f, .06f); s.Bands[1] = Simple(St with { Panel = 1.7f }) with { Main = Surf.Accent, Bay = 0 }; s.Bands[3] = Simple(St) with { Main = Surf.Dark };
            s.Window(Hull.Top, 1.58f, 3.3f, .05f, .95f); s.Window(0, 1.24f, 2.14f, .18f, .84f); s.Window(0, 2.42f, 2.95f, .16f, .8f); SideDoors(doors, 0, 2, 1.12f, 2.28f); Seat(.56f, 1.52f); Seat(-.56f, 1.52f); Dash(2.9f, fl + .72f, .56f, .3f, true, .4f); Console(0, 1.2f, 2.4f, .3f, .36f); Lamp(1.5f, Cold); s.Build(); Ends(h);

            Gear(Look(tyres)); float tw = q * .68f, zf = len - q * 1.35f, zb = back + q * .85f, step = q * 2.2f; int n = eight ? 3 : 2; float xb = Pair(zb, q, tw, eight ? -10 : 0, .2f, perch: .65f, min: spine + tw * .5f + .42f), xf = Pair(zf, q, tw, 26, .2f, perch: .6f, min: xb); for (int i = 1; i < n; i++) Pair(zb + step * i, q, tw, 0, .2f, perch: .65f, min: xb);
            Rails(spine * .8f, 1.2f, back + .1f, len - 1.4f, .18f, .22f, 8); Talon(xf, zf, q, tw, .95f, w * .4f, .2f); for (int i = 0; i < n; i++) Talon(xb, zb + step * i, q, tw, i == 0 ? 1 : .7f, spine * .9f, .2f); Steps(w * .98f, 1.7f, .5f, fl + .04f, .66f, .26f); Snout(nose, w * .3f, len, tip, 1.54f);
            float z0 = back + .1f, z1 = .3f, y = MathF.Max(deck + .05f, q * 2 + .36f), half = xb * .82f;
            switch (load)
            {
                case "missiles":
                    foreach (float x in new[] { -1f, 1f }) b.With(Matrix4x4.CreateRotationX(-.13f) * Matrix4x4.CreateTranslation(x * half * .5f, y + .62f, z0 + 1.0f), () => { b.Beam(Surf.Hull, V(0, 0, -.6f), V(0, 0, 3.0f), half * .82f, .86f, .16f); b.Beam(Surf.Dark, V(0, 0, 2.95f), V(0, 0, 3.05f), half * .76f, .8f, .12f); for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) { var c = V((i - .5f) * half * .38f, (j - .5f) * .4f, 3.04f); b.Cylinder(Surf.Metal, c, c + V(0, 0, .05f), .17f, 18); b.Cylinder(Surf.Accent, c + V(0, 0, .04f), c + V(0, 0, .1f), .11f, 14, .4f); } ship.Socket("missile", V(0, 0, 3.1f), Fast, .3f); });
                    b.Beam(Surf.Dark, V(-half * .7f, y + .16f, z0 + 1.0f), V(half * .7f, y + .16f, z0 + 1.0f), .5f, .4f, .2f); b.Both(() => b.Cylinder(Surf.Metal, V(half * .5f, y, z1 - .7f), V(half * .5f, y + .62f, z1 - .9f), .08f, 12)); break;
                case "cells": for (int i = 0; i < 4; i++) { float z = float.Lerp(z0 + .7f, z1 - .6f, i / 3f); b.At(V(0, y + .7f, z), () => { b.Cylinder(Surf.Metal, V(-half * .86f, 0, 0), V(half * .86f, 0, 0), .5f, Sides(28)); b.Both(() => { b.Cylinder(Surf.Accent, V(half * .8f, 0, 0), V(half * .92f, 0, 0), .53f, Sides(28)); b.Cylinder(Surf.Glow, V(half * .91f, 0, 0), V(half * .94f, 0, 0), .2f, 16); b.Cylinder(Surf.Dark, V(half * .3f, 0, 0), V(half * .42f, 0, 0), .53f, Sides(28)); }); b.Beam(Surf.Dark, V(0, -.7f, 0), V(0, -.3f, 0), half * 1.5f, .5f, 0); }); } break;
                default: Rack(z0, z1 - .15f, half * .95f, y, .95f); b.Beam(Surf.Dark, V(0, y, z0), V(0, y, z1 - .1f), half * 1.94f, .08f, 0); Cargo("deck", z0 + .1f, z1 - .3f, half * .86f, y + .04f, 1.1f, .85f); break;
            }
            b.Both(() => { Fin(V(w * .62f, 0, .4f), .8f, .9f, .3f); TailLight(V(spine * .7f, deck - .24f, back - .02f), .34f, .05f); b.Blade(Surf.Accent, Vector3.UnitX, (V(w * .84f, fl - .1f, 2.9f), V(w * .84f, fl - .1f, .95f), .09f), (V(w * 1.05f, fl + .02f, 2.6f), V(w * 1.05f, fl + .02f, .85f), .04f)); }); Thruster(V(0, 1.62f, back + .1f), spine * 1.3f, .3f);
            if (roof == "turret") Gun(V(0, top - .06f, 1.3f), .4f, 2, Surf.Dark); else Crown(roof, w * .58f, top, 1.0f, 1.48f); Number_(2, .42f, 3.0f, .26f, "K");
        }

        private void Ends(Hull h) { h.Cap(b, false, Surf.Dark, Surf.Dark, (.03f, .015f), (.03f, -.03f)); h.Cap(b, true, Surf.Hull, Surf.Dark, (.015f, .02f)); }

        /// <summary>Swept blade over a wheel, thicker at the front, with a bright edge.</summary>
        private void Talon(float x, float z, float q, float tw, float tail, float body, float travel)
        {
            float y = q * 2 + travel + .06f; b.Both(() =>
            {
                b.Blade(Surf.Hull, Vector3.UnitY, (V(x - tw * .55f, y, z + q * 1.1f), V(x - tw * .55f, y + .05f, z - q * (.9f + tail * .4f)), .07f), (V(x + tw * .3f, y + .02f, z + q * .8f), V(x + tw * .3f, y + .08f, z - q * (1.05f + tail * .4f)), .06f), (V(x + tw * .62f, y - .03f, z + q * .2f), V(x + tw * .62f, y + .04f, z - q * (1.2f + tail * .4f)), .03f));
                b.Blade(Surf.Accent, Vector3.UnitY, (V(x - tw * .5f, y - .16f, z + q * 1.42f), V(x - tw * .5f, y + .02f, z + q * 1.0f), .04f), (V(x + tw * .3f, y - .12f, z + q * 1.12f), V(x + tw * .3f, y + .03f, z + q * .72f), .03f));
                foreach (float e in new[] { -.35f, .45f }) b.Beam(Surf.Dark, V(Flank(body, y - .1f, z + q * e), y - .1f, z + q * e), V(x - tw * .3f, y + .02f, z + q * e), .1f, .05f, .3f);
            });
        }

        private void Fin(Vector3 p, float high, float chord, float lean)
        {
            // Rooted just below the skin, wherever that is
            float z1 = p.Z + chord * .5f, z0 = MathF.Max(Body.Z0 + .02f, p.Z - chord * .5f), y1 = Roof(p.X, z1) - .03f, y0 = Roof(p.X, z0) - .03f, y = MathF.Max(y0, y1) + high;
            b.Blade(Surf.Hull, Vector3.UnitX, (V(p.X, y1, z1), V(p.X, y0, z0), .06f), (V(p.X + lean * high, y, p.Z - chord * .2f), V(p.X + lean * high, y, p.Z - chord * .62f), .025f));
        }
        private void Thruster(Vector3 p, float w, float h) { b.With(Shapes.Frame(p, V(-1, 0, 0), Vector3.UnitY, V(0, 0, -1)), () => ShipParts.SlotThruster(b, w, h, .3f)); ship.Socket("engine", p, -Vector3.UnitZ, h); }

        private void Snout(string kind, float w, float len, float tip, float low)
        {
            float y = (tip + low) / 2, h = tip - low; b.Both(() => { Headlight(V(w * 1.7f, y + h * .32f, len - .46f), h * .24f, true, 2.2f); b.Beam(Surf.Dark, V(w * .5f, y + h * .1f, len - .5f), V(w * 1.75f, y + h * .1f, len - .56f), .24f, h * .9f, .2f); });
            switch (kind)
            {
                case "splitter": b.Both(() => b.Blade(Surf.Accent, Vector3.UnitY, (V(0, low - .02f, len + .3f), V(0, low - .02f, len - .5f), .05f), (V(w * 2.2f, low + .02f, len - .3f), V(w * 2.2f, low + .02f, len - .72f), .025f))); break;
                case "tusks": b.Both(() => { b.Blade(Surf.Accent, Vector3.UnitX, (V(w * .95f, low - .05f, len - .4f), V(w * .95f, low - .05f, len - .75f), .07f), (V(w * 1.2f, low - .02f, len + .12f), V(w * 1.2f, low - .1f, len - .2f), .05f), (V(w * .9f, y + h * .4f, len + .42f), V(w * .9f, y + h * .3f, len + .34f), .02f)); }); Tube(Surf.Dark, .03f, V(-w * 1.1f, low, len - .1f), V(w * 1.1f, low, len - .1f)); break;
                default: b.Both(() => { b.Beam(Surf.Dark, V(w * 1.3f, low + .02f, len - .9f), V(w * 1.3f, low + .02f, len - .2f), h * .5f, h * .5f, .2f); b.Cylinder(Surf.Metal, V(w * 1.3f, low + .02f, len - .3f), V(w * 1.3f, low + .02f, len + .32f), h * .12f, 12); b.Cylinder(Surf.Dark, V(w * 1.3f, low + .02f, len + .2f), V(w * 1.3f, low + .02f, len + .36f), h * .17f, 12); ship.Socket("gun", V(w * 1.3f, low + .02f, len + .36f), Fast, h * .12f); }); break;
            }
        }

        private void Crown(string kind, float half, float top, float z0, float z1)
        {
            if (kind == "scoop") { b.Extrude2(Surf.Dark, half * .8f, [new(z0, top - .025f), new(z1, top - .02f), new(z1 + .04f, top + .15f), new(z0 + .2f, top + .12f)]); b.Beam(Surf.Accent, V(0, top + .08f, z1 + .035f), V(0, top + .08f, z1 + .05f), half * .66f, .08f, 0); }
            else if (kind == "lamps") { b.Beam(Surf.Dark, V(0, top + .05f, z1 - .16f), V(0, top + .05f, z1 - .02f), half * 1.8f, .1f, .3f); b.Beam(Surf.LightWhite, V(0, top + .055f, z1 - .03f), V(0, top + .055f, z1 - .012f), half * 1.66f, .035f, 0); ship.Socket("headlight", V(0, top + .055f, z1), Fast, .1f); }
            else b.Block(Surf.Dark, V(0, top - .01f, (z0 + z1) / 2), half * .5f, .03f, (z1 - z0) * .6f, .01f);
        }
    }
}
