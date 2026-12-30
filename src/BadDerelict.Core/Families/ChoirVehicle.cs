using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Vehicles;

namespace BadDerelict.Core.Families;

/// <summary>The Choir was shown a wheel once and liked the idea of a ring with a light in it. The rest walks, except that it rolls.</summary>
public sealed partial class Choir
{
    protected override ShipModel Vehicle(ShipRecipe r) => new Scarab(r).Build();

    private sealed class Scarab(ShipRecipe recipe) : VehicleYard(recipe, Paint(new Rng(recipe.Seed).Fork("choirpaint")).WithWalls(0xC2BBAF, 0x35303F, 0x463A66), Christened)
    {
        private static readonly string[] Christened = ["It Rolls Softly", "Four Moons Turning", "Pilgrim of Dust", "The Patient Circle", "Low Hymn", "Beetle at Evening", "Humming Stone", "Where the Road Sings", "Small Procession", "Round Prayer", "Carried Gently", "Shell of Morning", "Slow Comet", "Garden in Motion", "A Ring Remembers", "Dune Psalm"];
        private static readonly Style St = new() { Panel = 1.6f, Plate = 4, Flat = 1, Bay = 0, Vent = 0, Hatch = 0, Split = 0, Gap = .012f, PlateHeight = .022f, AltChance = 0, TintSpread = .035f };
        private Vector3 Dawn => Vector3.Lerp(Vector3.One, Vector3.Normalize(ship.Palette[Surf.Glow].Emissive + new Vector3(.01f)), .35f);

        private GearLook Look(string rings) => new(rings, "halo", Surf.Hull, Surf.Accent, true);
        private string Rings() => Choose("rings", "ripples", "chevrons", "blocks");

        /// <summary>Half section of a shell: 7 points, so bands 0 to 5. Windows go high, into 0 and 1.</summary>
        private static float[] Egg(float z, float w, float top, float mid, float bot) => [z, w * .3f, top, w * .7f, float.Lerp(mid, top, .82f), w * .94f, float.Lerp(mid, top, .42f), w, mid, w * .93f, float.Lerp(mid, bot, .55f), w * .76f, float.Lerp(mid, bot, .9f), w * .58f, bot];
        /// <summary>Smooth shell through a few key sections.</summary>
        private Hull Husk(int steps, params (float z, float w, float top, float mid, float bot)[] k)
        {
            Curve C(Func<(float z, float w, float top, float mid, float bot), float> v) => new(true, k.Select(q => (q.z, v(q))).ToArray()); Curve w = C(q => q.w), top = C(q => q.top), mid = C(q => q.mid), bot = C(q => q.bot);
            var zs = Enumerable.Range(0, steps + 1).Select(i => float.Lerp(k[0].z, k[^1].z, (float)i / steps)); return Hull.FromStations(zs.Select(z => Egg(z, w.At(z), top.At(z), mid.At(z), bot.At(z))).ToArray());
        }

        private BodyShell Husked(Hull h, float z0, float z1, float panel, float wall = .05f) { b.SmoothDegrees = 42; var st = St with { Panel = panel }; var s = Coach(h, st, z0, z1, wall); s.Bands[2] = Simple(st) with { Main = Surf.Accent }; s.Bands[5] = Simple(st) with { Main = Surf.Dark }; s.Lining = Surf.Wall; return s; }

        /// <summary>A lid over everything, or two wings.</summary>
        private void Open(BodyShell s, string kind, float z0, float z1)
        {
            if (kind != "lid") { SideDoors(kind, kind == "gull" ? 0 : 1, 3, z0, z1); return; }
            s.Door("canopy", 0, 1, z0, z1, Hinge.Canopy, 46); foreach (float x in new[] { 1f, -1f }) Entry(V(x * (Body.Section((z0 + z1) / 2).Max(p => p.X) + 1.15f), 0, (z0 + z1) / 2), V(-x, 0, 0), "canopy_" + (x > 0 ? "left" : "right"));
        }

        protected override void BuildScout()
        {
            string brow = Choose("brow", "antennae", "mandibles", "crest"), tail = Choose("tail", "star", "wings", "spines"), rings = Rings(), doors = Hinges("lid", "gull", "scissor"); var r = Chosen();
            float w = r.Range(.98f, 1.1f), top = r.Range(2.06f, 2.18f), len = r.Range(2.2f, 2.5f), back = -r.Range(2.2f, 2.6f), q = r.Range(.56f, .64f), fl = .6f, hump = r.Range(1.3f, 1.46f), mid = 1.08f;
            var h = Husk(24, (back, w * .22f, 1.16f, 1.0f, .84f), (back + .55f, w * .6f, hump, 1.05f, .68f), (-.95f, w * .94f, top - .14f, mid, fl), (-.1f, w, top, mid, fl), (.75f, w * .84f, float.Lerp(top, 1.3f, .55f), mid - .02f, fl), (1.35f, w * .58f, 1.26f, 1.0f, .64f), (len, w * .2f, .98f, .88f, .76f));
            var s = Husked(h, -.9f, 1.42f, .9f, .045f); s.Window(Hull.Top, .22f, 1.32f, .04f, .96f); s.Window(0, .22f, 1.32f, .06f, .92f); s.Window(1, -.42f, .12f, .1f, .84f); s.Window(1, .22f, .82f, .1f, .8f); if (doors == "lid") s.Window(0, -.42f, .12f, .1f, .9f);
            Open(s, doors, -.52f, doors == "lid" ? 1.37f : .16f); Seat(.4f, -.42f, 1, .92f); Seat(-.4f, -.42f, 1, .92f); Dash(.86f, 1.1f, .4f, .2f, true, .28f); Console(0, -.6f, .3f, .2f, .28f); Lamp(-.6f, Dawn, 1.6f, .2f); s.Build(); Ends(h);

            Gear(Look(rings)); float zf = len - q * .95f, zb = back + q * 1.0f, tw = q * .56f, xb = Pair(zb, q, tw, -8, .15f, perch: .42f), xf = Pair(zf, q, tw, 32, .15f, perch: .42f, min: xb - .06f); Keel(w * .34f, fl, back + .4f, len - .5f);
            Petal(xf, zf, q, tw, w * .45f, .15f); Petal(xb, zb, q, tw, w * .5f, .15f); Brow(brow, w * .3f, len, .9f, .3f); Tail(tail, w, back, 1.05f, hump, .5f); ship.Socket("engine", V(0, 1, back), -Vector3.UnitZ, .3f); Eyes(w * .34f, 1.0f, len - .3f, .06f);
        }

        protected override void BuildRover()
        {
            string brow = Choose("brow", "antennae", "mandibles", "crest"), tail = Choose("tail", "star", "wings", "spines"), legs = Choose("legs", "arms", "wishes"), axles = Choose("axles", "four", "six"), rings = Rings(), doors = Hinges("gull", "scissor", "front"); var r = Chosen(); bool six = axles == "six", arms = legs == "arms";
            float w = r.Range(1.28f, 1.44f), lift = arms ? r.Range(.12f, .24f) : 0, fl = .92f + lift, top = r.Range(2.78f, 2.94f) + lift, mid = 1.68f + lift, len = r.Range(3.0f, 3.3f), back = six ? -r.Range(3.7f, 4.0f) : -r.Range(3.0f, 3.3f), q = r.Range(.62f, .7f), hump = top - r.Range(.3f, .5f);
            var h = Husk(30, (back, w * .2f, mid + .24f, mid, mid - .26f), (back + .6f, w * .66f, hump - .1f, mid, fl + .16f), (-1.7f, w * .97f, top - .1f, mid, fl), (-.2f, w, top, mid, fl), (.95f, w * .88f, top - .34f, mid - .03f, fl), (1.9f, w * .62f, mid + .24f, mid - .1f, fl + .06f), (len, w * .2f, mid - .08f, mid - .22f, fl + .26f));
            var s = Husked(h, MathF.Max(back + .75f, -2.6f), 2.24f, 1.3f, .055f); s.Window(Hull.Top, .68f, 2.12f, .04f, .96f); s.Window(0, .68f, 2.12f, .06f, .92f); s.Window(1, .68f, 1.4f, .1f, .8f); s.Window(1, -.42f, .42f, .14f, .8f); foreach (float z in new[] { -1.1f, -1.75f }) s.Window(1, z, z + .4f, .3f, .74f);
            Open(s, doors, -.54f, .54f); Seat(.52f, .2f); Seat(-.52f, .2f); Seat(.62f, -1.2f, 0); Seat(-.62f, -1.2f, 0); Seat(.56f, -1.85f, 0, .94f); Seat(-.56f, -1.85f, 0, .94f); Dash(1.44f, mid + .02f, .52f, .24f, true, .34f); Console(0, 0, .8f, .22f, .32f); Lamp(-.1f, Dawn, 2, .3f); Lamp(-1.5f, Dawn, 2, .3f); s.Build(); Ends(h);

            Gear(Look(rings)); float tw = q * .54f, zf = len - q * .9f, zb = back + q * 1.1f, reach = arms ? q * 1.7f : 0; float xb = Pair(zb, q, tw, six ? -12 : -8, .2f, arm: reach, perch: .55f + lift, min: arms ? w * .62f + tw : 0), xf = Pair(zf, q, tw, 32, .2f, arm: -reach, perch: .55f + lift, min: xb - .05f); if (six) Pair(-1.0f - q * .3f, q, tw, 0, .2f, perch: .55f + lift); Keel(w * .36f, fl, back + .6f, len - .7f);
            Petal(xf, zf, q, tw, w * .45f, .2f); Petal(xb, zb, q, tw, w * .5f, .2f); Brow(brow, w * .3f, len, mid - .2f, .42f); Tail(tail, w, back, mid, hump, .72f); ship.Socket("engine", V(0, mid, back), -Vector3.UnitZ, .4f); Eyes(w * .36f, mid - .1f, len - .36f, .085f); Steps(w * .94f, 0, .46f, fl + .06f, .6f, .16f);
        }

        protected override void BuildHauler()
        {
            string brow = Choose("brow", "antennae", "mandibles", "crest"), load = Choose("load", "cradle", "jars", "garden"), axles = Choose("axles", "six", "eight"), rings = Rings(), doors = Hinges("gull", "scissor", "front"); var r = Chosen(); bool eight = axles == "eight";
            float w = r.Range(1.46f, 1.62f), q = r.Range(.94f, 1.04f), fl = r.Range(1.66f, 1.76f), top = fl + r.Range(1.84f, 1.98f), mid = fl + .72f, len = r.Range(5.0f, 5.4f), back = eight ? -r.Range(5.9f, 6.2f) : -r.Range(4.9f, 5.3f), deck = r.Range(2.34f, 2.46f);
            var h = Husk(40, (back, w * .16f, 2.0f, 1.8f, 1.6f), (back + 1.1f, w * .5f, deck - .06f, 1.84f, 1.36f), (-.6f, w * .54f, deck, 1.9f, 1.36f), (.5f, w * .78f, top - .5f, mid - .2f, fl - .14f), (1.5f, w, top, mid, fl), (2.5f, w * .95f, top - .3f, mid, fl), (3.7f, w * .7f, mid + .08f, mid - .2f, fl - .04f), (len, w * .2f, mid - .3f, mid - .44f, fl + .06f));
            var s = Husked(h, .72f, 4.0f, 1.7f, .06f); s.Window(Hull.Top, 2.24f, 3.86f, .04f, .96f); s.Window(0, 2.24f, 3.86f, .06f, .92f); s.Window(1, 2.24f, 2.96f, .1f, .8f); s.Window(1, 1.2f, 1.96f, .14f, .8f); Open(s, doors, 1.08f, 2.08f); Seat(.58f, 1.6f); Seat(-.58f, 1.6f); Dash(3.02f, mid + .06f, .58f, .28f, true, .4f); Console(0, 1.4f, 2.4f, .26f, .34f); Lamp(1.5f, Dawn, 2.2f, .3f); s.Build(); Ends(h);

            Gear(Look(rings)); float tw = q * .58f, zf = len - q * 1.0f, zb = back + q * 1.0f, step = q * 2.16f; int n = eight ? 3 : 2; float xf = Pair(zf, q, tw, 28, .22f, perch: .65f), xb = xf; for (int i = 0; i < n; i++) xb = Pair(zb + step * i, q, tw, i == 0 && eight ? -10 : 0, .22f, perch: .65f, min: xf - .1f); Keel(w * .34f, 1.34f, back + .8f, len - 1.0f);
            Petal(xf, zf, q, tw, w * .45f, .22f); for (int i = 0; i < n; i++) Petal(xb, zb + step * i, q, tw, w * .4f, .22f, .74f); Brow(brow, w * .3f, len, mid - .42f, .5f); Eyes(w * .36f, mid - .32f, len - .5f, .12f); Steps(w * .96f, 1.56f, .5f, fl + .08f, .64f, .26f); ship.Socket("engine", V(0, 1.8f, back), -Vector3.UnitZ, .4f);
            float z0 = back + .5f, z1 = .1f, c = (z0 + z1) / 2, l = z1 - z0, half = MathF.Min(xb - tw * .5f - .36f, 1.8f);
            switch (load)
            {
                case "cradle":
                    b.At(V(0, deck + .86f, c), () => b.Lathe(i => i is > 5 and < 9 ? Surf.GlowSoft : Surf.Accent, Enumerable.Range(0, 15).Select(i => new Vector2(.78f * MathF.Pow(MathF.Max(0, MathF.Sin(MathF.PI * i / 14)), .8f), -l * .4f * MathF.Cos(MathF.PI * i / 14))).ToArray(), Sides(30)));
                    for (int i = 0; i < 5; i++) { float z = float.Lerp(z0 + .5f, z1 - .5f, i / 4f), k = 1 - MathF.Abs(i - 2) * .08f; b.Both(() => Limb(b, t => Shapes.Bezier(V(.3f, deck - .3f, z), V(half * k, deck - .1f, z), V(half * .97f * k, deck + 1.5f, z + .1f), V(.42f, deck + 1.66f * k, z + .24f), t), t => new Vector2(.13f, .09f) * (1.15f - .8f * t), _ => V(0, .01f, 1), 10, -1)); } break;
                case "jars": for (int i = 0; i < 3; i++) { float z = float.Lerp(z0 + .75f, z1 - .75f, i / 2f); b.Both(() => { b.At(V(half * .46f, deck - .08f, z), () => b.With(Matrix4x4.CreateRotationX(-MathF.PI / 2), () => b.Lathe(j => j is 4 or 5 ? Surf.Glow : j > 8 ? Surf.Accent : Surf.Hull, [new(0, 0), new(.34f, .02f), new(.56f, .26f), new(.62f, .56f), new(.58f, .82f), new(.5f, .92f), new(.52f, 1.02f), new(.44f, 1.24f), new(.24f, 1.4f), new(.27f, 1.5f), new(.16f, 1.58f), new(0, 1.58f)], Sides(26)))); Limb(b, t => Shapes.Bezier(V(.2f, deck - .3f, z + .5f), V(half * .9f, deck - .3f, z + .6f), V(half * 1.05f, deck + .5f, z + .5f), V(half * .95f, deck + .9f, z + .3f), t), t => new Vector2(.1f, .08f) * (1.1f - .8f * t), _ => V(0, .01f, 1), 8, -1); }); } break;
                default: // garden: a shallow bowl of stones, stems and lights
                    b.Both(() => { for (int i = 0; i < 6; i++) { float z = float.Lerp(z0 + .3f, z1 - .3f, i / 5f); Limb(b, t => Shapes.Bezier(V(.1f, deck - .24f, z), V(half * .7f, deck - .3f, z), V(half * .84f, deck, z), V(half * .84f, deck + .55f, z), t), t => new Vector2(l * .115f, .06f) * (1.05f - .5f * t * t), _ => V(0, .01f, 1), 9, -1); } });
                    var g = rng.Fork("garden"); for (int i = 0; i < 16; i++) { float x = g.Range(-.62f, .62f) * half, z = g.Range(z0 + .5f, z1 - .5f), tall = g.Range(.5f, 1.5f) * (1 - MathF.Abs(x) / half * .4f), lean = g.Range(-.3f, .3f), fat = g.Range(.1f, .24f); var foot = V(x, deck - .16f, z); var tip = foot + V(lean, tall, lean * .7f); Limb(b, t => Shapes.Bezier(foot, foot + V(0, tall * .4f, 0), tip - V(lean * .8f, tall * .3f, 0), tip, t), t => new Vector2(.045f, .045f) * (1.4f - t), _ => V(0, .01f, 1), 7, -1, Surf.Accent); b.At(tip, () => b.Lathe(j => j > 3 ? Surf.GlowSoft : Surf.Hull, Enumerable.Range(0, 8).Select(j => new Vector2(fat * MathF.Sin(MathF.PI * j / 7), -fat * 1.3f * MathF.Cos(MathF.PI * j / 7))).ToArray(), 14)); } break;
            }
        }

        /// <summary>The yard's limb, with fewer rings the further away it is seen from.</summary>
        private void Limb(MeshBuilder b, Func<float, Vector3> path, Func<float, Vector2> size, Func<float, Vector3> up, int segments, float inner, Surf main = Surf.Hull)
        {
            var (steps, sides) = Detail switch { 0 => (4, 12), 1 => (2, 8), _ => (1, 6) }; if (Detail > 1) segments = Math.Max(4, segments / 2); b.SmoothDegrees = 38;
            for (int i = 0; i < segments; i++) { float a = (float)i / segments, e = MathF.Min(1, (i + 1.12f) / segments); int k = i; b.Tint = 1 + .05f * MathF.Sin(i * 2.4f); b.Sweep(_ => k >= segments * .72f ? Surf.Accent : main, t => path(a + (e - a) * t), t => size(a + (e - a) * t) * (1.13f - .2f * t), t => up(a + (e - a) * t), steps, sides, 1.7f); }
            b.Tint = 1; if (inner != 0 && Detail < 2)
            {
                Vector3 Side(float t) { const float d = .01f; var f = Vector3.Normalize(path(MathF.Min(1, t + d)) - path(MathF.Max(0, t - d))); return Vector3.Normalize(Vector3.Cross(up(t), f)); }
                b.Sweep(_ => Surf.GlowSoft, t => { float q = .1f + .74f * t; return path(q) + Side(q) * size(q).X * inner; }, t => size(.1f + .74f * t) * .17f, t => up(.1f + .74f * t), segments * steps / 2, 6);
            }
            b.SmoothDegrees = 28;
        }

        private void Ends(Hull h) { h.Cap(b, false, Surf.Accent, Surf.GlowSoft, (.02f, .03f), (.02f, -.01f)); h.Cap(b, true, Surf.Accent, Surf.Dark, (.02f, .03f)); b.SmoothDegrees = 28; }
        /// <summary>Spine underneath that the limbs grow from.</summary>
        private void Keel(float x, float y, float z0, float z1) { b.Both(() => { Limb(b, t => V(x * MathF.Sin(MathF.PI * (.2f + .6f * t)), y - .17f, float.Lerp(z0, z1, t)), t => new Vector2(.1f, .09f) * (.5f + MathF.Sin(MathF.PI * t)), _ => Vector3.UnitY, 14, -1, Surf.Accent); }); for (int i = 0; i < 6; i++) { float z = float.Lerp(z0 + .2f, z1 - .2f, i / 5f); b.Cylinder(Surf.Dark, V(-x, y - .15f, z), V(x, y - .15f, z), .045f, 10); } }

        /// <summary>Leaf over a wheel on one curved stem.</summary>
        private void Petal(float x, float z, float q, float tw, float body, float travel, float arc = 1.05f)
        {
            float R = q + travel + .15f; b.Both(() =>
            {
                Limb(b, t => { float a = (arc - 2 * arc * t); return V(x, q + R * MathF.Cos(a), z + R * MathF.Sin(a)); }, t => new Vector2(tw * .78f, .035f) * MathF.Pow(MathF.Max(.03f, MathF.Sin(MathF.PI * (.08f + .86f * t))), .6f), t => { float a = arc - 2 * arc * t; return V(0, MathF.Cos(a), MathF.Sin(a)); }, 14, -1);
                Limb(b, t => Shapes.Bezier(V(Flank(body, q + R - .02f, z - q * .3f), q + R - .02f, z - q * .3f), V(body + .15f, q + R + .16f, z - q * .2f), V(x - tw * .5f, q + R + .16f, z), V(x, q + R + .02f, z), t), t => new Vector2(.07f, .05f) * (1.2f - .5f * t), _ => V(0, .01f, 1), 8, -1, Surf.Accent);
            });
        }

        private void Eyes(float x, float y, float z, float r) => b.Both(() => { b.At(V(x, y, z), () => { b.Lathe(i => i > 3 ? Surf.LightWhite : Surf.Dark, Enumerable.Range(0, 9).Select(i => new Vector2(r * MathF.Sin(MathF.PI * i / 8), -r * 1.5f * MathF.Cos(MathF.PI * i / 8))).ToArray(), 18); }); b.At(V(x, y, z + r * .2f), () => b.ArcBand(Surf.Accent, r * 1.15f, r * .4f, r * .8f, 0, 360, 18)); ship.Socket("headlight", V(x, y, z + r * 1.5f), Vector3.UnitZ, r); });

        private void Brow(string kind, float x, float len, float y, float s)
        {
            switch (kind)
            {
                case "antennae": b.Both(() => { Limb(b, t => Shapes.Bezier(V(x * .5f, y + s * .2f, len - s * 1.2f), V(x * 1.4f, y + s * 1.7f, len - s * .7f), V(x * 2.4f, y + s * 1.7f, len + s * .1f), V(x * 2.6f, y + s * 1.05f, len + s * .8f), t), t => new Vector2(s * .1f, s * .1f) * (1.1f - .85f * t), _ => V(.01f, 0, 1), 12, -1, Surf.Accent); b.At(V(x * 2.6f, y + s * 1.05f, len + s * .8f), () => b.Lathe(Surf.Glow, Enumerable.Range(0, 7).Select(i => new Vector2(s * .13f * MathF.Sin(MathF.PI * i / 6), -s * .13f * MathF.Cos(MathF.PI * i / 6))).ToArray(), 12)); }); break;
                case "mandibles": b.Both(() => Limb(b, t => Shapes.Bezier(V(x * .8f, y, len - s * .8f), V(x * 2.2f, y - s * .1f, len - s * .2f), V(x * 2.0f, y - s * .2f, len + s * 1.0f), V(x * .5f, y - s * .15f, len + s * 1.25f), t), t => new Vector2(s * .24f, s * .16f) * (1.1f - .92f * t), _ => Vector3.UnitY, 12, -1)); break;
                default: Limb(b, t => Shapes.Bezier(V(0, y - s * .1f, len - s * .1f), V(0, y + s * .7f, len + s * .5f), V(0, y + s * 1.3f, len - s * .2f), V(0, y + s * 1.5f, len - s * 1.4f), t), t => new Vector2(s * .3f, s * .09f) * MathF.Max(.05f, MathF.Sin(MathF.PI * (.2f + .78f * t))), _ => V(0, 1, .4f), 12, -1, Surf.Accent); break;
            }
        }

        private void Tail(string kind, float w, float back, float y, float hump, float s)
        {
            switch (kind)
            {
                case "star": b.Both(() => Limb(b, t => Shapes.Bezier(V(w * .4f, y, back + s * .85f), V(w * .95f, y + s * .3f, back + s * .2f), V(w * .8f, y + s * .9f, back - s * .4f), V(w * .14f, y + s * 1.0f, back - s * .2f), t), t => new Vector2(s * .16f, s * .1f) * (1.15f - .85f * t), _ => Vector3.UnitY, 11, -1)); Star(ship, V(0, y + s * .55f, back - s * .1f), s * .26f, 6); break;
                case "wings": b.Both(() => { for (int i = 0; i < 2; i++) { float k = i * .3f; Limb(b, t => Shapes.Bezier(V(w * .3f, Roof(w * .3f, back + s * (1.9f - k)) - .02f, back + s * (1.9f - k)), V(w * .7f, hump + s * (.5f - k), back + s * 1.2f), V(w * .95f, hump + s * (.55f - k), back + s * .3f), V(w * (.9f + k * .4f), hump + s * (.3f - k), back - s * .6f), t), t => new Vector2(s * .36f, s * .05f) * MathF.Max(.05f, MathF.Sin(MathF.PI * (.15f + .83f * t))), _ => V(.2f, 1, 0), 12, -1, i == 0 ? Surf.Hull : Surf.Accent); } }); break;
                default: for (int i = 0; i < 5; i++) { float z = float.Lerp(back + s * .9f, back + s * 2.4f, i / 4f), tall = s * (.5f + .55f * MathF.Sin(MathF.PI * (.25f + i * .16f))); if (Body.Section(z) is var q) Limb(b, t => Shapes.Bezier(V(0, q[0].Y - .003f, z), V(0, q[0].Y + tall * .5f, z), V(0, q[0].Y + tall, z - s * .2f), V(0, q[0].Y + tall * 1.05f, z - s * .7f), t), t => new Vector2(s * .06f, s * .14f) * (1.1f - .95f * t), _ => V(0, .01f, 1), 8, -1, i % 2 == 0 ? Surf.Hull : Surf.Accent); } break;
            }
        }
    }
}
