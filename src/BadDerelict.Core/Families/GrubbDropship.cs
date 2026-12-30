using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

/// <summary>A delivery van that was told it could fly. Boxy cabin, whatever engines were in stock, and luggage on the roof.</summary>
public sealed partial class Grubb
{
    protected override ShipModel Dropship(ShipRecipe r) => new Van(r).Build();

    private sealed class Van(ShipRecipe recipe) : DropshipYard(recipe, Paint(new Rng(recipe.Seed).Fork("grubbpaint")).WithWalls(0xB3A27C, 0x4A4238, 0x6A3420), Christened)
    {
        private static readonly string[] Christened = ["Next Stop, Please", "Door to Door", "Curb Your Enthusiasm", "Mind the Step", "Handle With Care", "Return Ticket", "No Refunds", "Exact Change", "Sorry We Missed You", "School Run", "Last Bus", "Room for One More", "Loading Zone", "Wide Load", "Fragile", "Are We There Yet"];
        private static readonly Style St = Rugged with { Panel = 1.5f, PlateHeight = .05f, Gap = .022f, BayDepth = .12f, Hatch = .12f, Bay = .2f };

        protected override void Shape()
        {
            string lift = Choose("lift", "drums", "fans", "quad", "saddle"), nose = Choose("nose", "snout", "bullbar", "plough", "jaw"), roof = Choose("roof", "rack", "tanks", "winch", "stacks"), gear = Choose("gear", "skids", "legs", "wheels");
            var r = rng.Fork("proportions"); float w = r.Range(2.32f, 2.42f), top = r.Range(3.7f, 3.8f), bot = .58f; var p = Plan(r, top); float zb = p.GlassFoot.X, yb = p.GlassFoot.Y;
            float[] S(float z, float x, float t, float u) { float c = MathF.Min(.4f, (t - u) * .25f); return [z, x * .85f, t, x, t - c, x, u + c, x * .85f, u]; }
            float len = nose switch { "snout" => r.Range(6.0f, 6.35f), "plough" => r.Range(5.9f, 6.3f), _ => r.Range(5.6f, 5.85f) }, front = nose switch { "snout" => yb - r.Range(.02f, .15f), "plough" => r.Range(1.0f, 1.2f), _ => yb - r.Range(.1f, .25f) }, chin = nose == "plough" ? .42f : r.Range(.62f, .8f);
            var body = Hull.FromStations(S(Tail, w * .97f, top - .08f, bot + .05f), S(-5.3f, w, top, bot), S(1.4f, w, top, bot), S(p.GlassTop.X, w * .98f, top, bot), S(zb, w * .9f, yb, bot + .04f), S(len, w * (nose == "plough" ? .92f : .8f), front, chin));
            var s = Simple(St); DressAll(b, body, rng.Fork("body"), s, body.Z0, body.Z1, Fine ? new() { [Hull.Top] = s with { Bay = 0, Vent = 0 }, [Hull.Bottom] = s with { Bay = .8f }, [1] = s with { Main = Surf.Accent, AltChance = 0, Bay = 0, Vent = .1f } } : null);
            body.Cap(b, false, Surf.Dark, Surf.Dark, (.03f, .05f), (.06f, .05f)); body.Cap(b, true, Surf.Hull, Surf.Dark, (.1f, .06f), (.16f, -.05f)); GlassFrame(p, Surf.Dark); TailSides(w * .93f, 2, 1.7f);

            Lift(lift, r, w, top); Nose(nose, w, len, front, chin); Roof(roof, r, w, top); Gear(gear, r, w);
            b.Both(() => { b.Beam(Surf.Dark, V(w - .02f, 1.35f, -5.2f), V(w - .02f, 1.35f, 3.9f), .1f, .16f); if (Detail < 2) b.With(body.FrameAt(1, .55f, -1.2f, .055f), () => ShipParts.Marking(b, $"G-{Number}", .5f)); Lamp(V(w * .93f, top + .02f, 3.7f), .1f); });
            ship.NavLights(V(w + .03f, 3.0f, 3.75f), .14f); Rooms(p, body, V(1, .8f, .55f));
        }

        private void Arm(float w, float x, float y, float z, float l = .8f) { b.Beam(Surf.Dark, V(w - .3f, y, z), V(x, y, z), l, .34f, .2f); b.Beam(Surf.Accent, V(w - .1f, y - .5f, z), V(x - .1f, y - .1f, z), l * .4f, .14f); }

        private void Lift(string kind, Rng r, float w, float top)
        {
            switch (kind)
            {
                case "drums":
                {
                    float q = r.Range(.82f, .95f), x = MaxX - q * 1.06f, y = r.Range(2.3f, 2.9f), z0 = r.Range(-5.2f, -4), z1 = z0 + r.Range(3.4f, 4.6f);
                    b.Both(() => { Arm(w, x, y, (z0 + z1) / 2, 1.5f); Drum(x, y, z0, z1, q); }); break;
                }
                case "fans":
                {
                    float q = r.Range(1.0f, 1.12f), x = MaxX - q, y = r.Range(2.5f, 3.2f), za = r.Range(.2f, 1), zb = r.Range(-4.6f, -3.6f), lean = r.Range(-.12f, .12f);
                    b.Both(() => { foreach (float z in new[] { za, zb }) { b.Beam(Surf.Dark, V(w - .3f, y - .1f, z), V(x - q * .8f, y - .1f, z), .5f, .3f, .2f); Fan(V(x, y, z), q, .62f, z == za ? Surf.Accent : Surf.Hull, lean); } b.Beam(Surf.Hull, V(x - q * .2f, y - .1f, zb + q * .9f), V(x - q * .2f, y - .1f, za - q * .9f), .34f, .3f); });
                    b.Both(() => { b.Cylinder(Surf.Mech, V(w - .1f, 2.75f, -5.9f), V(w - .1f, 2.75f, -4.6f), .36f, 16); Nozzle(V(w - .1f, 2.75f, -5.85f), .3f, .5f); }); break;
                }
                case "quad":
                {
                    float q = r.Range(.5f, .62f), y = r.Range(2.9f, 3.4f), low = r.Range(1.5f, 2.2f), za = r.Range(.4f, 1.2f), zb = r.Range(-4.9f, -4.2f), x = MaxX - q * 1.1f - r.Range(0, .4f);
                    b.Both(() => { Arm(w, x, y, za, .6f); Drum(x, y, za - 1.3f, za + .9f, q); Arm(w, x, low, zb, .6f); Drum(x, low, zb - .9f, zb + 1.6f, q * 1.15f); }); break;
                }
                default: // saddle
                {
                    float q = r.Range(.56f, .66f), x = w + q * .55f, y = top - q * .6f, z1 = r.Range(.2f, 1.6f), tip = r.Range(4.2f, 4.6f), sweep = r.Range(-.8f, .9f);
                    b.Both(() => { Drum(x, y, -5.7f, z1, q); b.Blade(Surf.Hull, Vector3.UnitY, (V(w - .2f, 1.7f, -.6f), V(w - .2f, 1.7f, -4), .32f), (V(tip, 1.9f, -1.4f + sweep), V(tip, 1.9f, -3.2f + sweep), .16f)); b.Beam(Surf.Accent, V(tip, 1.9f, -3.3f + sweep), V(tip, 1.9f, -1.2f + sweep), .1f, .5f); }); break;
                }
            }
        }

        /// <summary>Barrel of an engine: intake grille at the front, bands round the middle, bell behind.</summary>
        private void Drum(float x, float y, float z0, float z1, float q)
        {
            float l = z1 - z0; b.At(V(x, y, z0), () =>
            {
                b.SmoothDegrees = 40; b.Lathe(i => i is 3 or 5 ? Surf.Accent : i is 0 or >= 8 ? Surf.Dark : Surf.Hull, [new(0, .14f), new(q * .7f, 0), new(q * .96f, l * .1f), new(q, l * .2f), new(q * 1.04f, l * .22f), new(q * 1.04f, l * .3f), new(q, l * .32f), new(q, l * .86f), new(q * .93f, l), new(q * .8f, l), new(q * .74f, l * .82f), new(0, l * .8f)], Sides(28)); b.SmoothDegrees = 28;
                for (int i = 0; i < 5; i++) b.Beam(Surf.Metal, V(-q * .78f, q * (i - 2) * .3f, l - .06f), V(q * .78f, q * (i - 2) * .3f, l - .06f), .05f, .05f, 0);
                b.At(V(0, q * .98f, l * .6f), () => b.Block(Surf.Mech, Vector3.Zero, q * .6f, .1f, l * .3f, .03f));
            });
            Nozzle(V(x, y, z0 + .12f), q * .72f, MathF.Min(q * .8f, z0 + MaxZ + .1f));
        }

        private void Nose(string kind, float w, float len, float front, float chin)
        {
            float m = (front + chin) / 2, h = front - chin;
            switch (kind)
            {
                case "snout": b.Both(() => { Lamp(V(w * .52f, m + h * .1f, len - .02f), .17f); b.Beam(Surf.Dark, V(w * .2f, m, len - .1f), V(w * .2f, m, len + .06f), .12f, h * .6f); }); b.Beam(Surf.Accent, V(-w * .75f, chin + .02f, len - .05f), V(w * .75f, chin + .02f, len - .05f), .3f, .2f, .2f); break;
                case "bullbar":
                    b.Both(() => { b.Pipe(Surf.Metal, [V(w * .62f, .8f, len - .3f), V(w * .62f, .75f, 6.3f), V(w * .5f, front + .1f, 6.3f), V(w * .5f, front + .15f, len - .5f)], .07f, Sides(10)); Lamp(V(w * .34f, front - .12f, 6.35f), .13f); });
                    foreach (float y in new[] { .85f, 1.2f }) b.Cylinder(Surf.Metal, V(-w * .64f, y, 6.3f), V(w * .64f, y, 6.3f), .06f, 10); b.Beam(Surf.Accent, V(-.5f, m, len), V(.5f, m, len), .24f, .3f, .2f); break;
                case "plough": b.Extrude2(Surf.Accent, w * 1.9f, [new(len - .5f, .3f), new(6.42f, .26f), new(6.36f, .5f), new(len - .02f, front + .1f), new(len - .4f, front + .1f)]); b.Both(() => Lamp(V(w * .6f, front + .28f, len - .3f), .14f)); break;
                default: // jaw
                    b.Both(() => { b.Beam(Surf.Accent, V(w * .8f, .95f, 3.6f), V(w * .72f, .9f, 6.4f), .42f, .62f, .2f); b.Beam(Surf.Dark, V(w * .72f, .9f, 6.1f), V(w * .72f, .9f, MaxZ), .5f, .7f, .25f); Lamp(V(w * .34f, m, len + .02f), .16f); }); Gun(V(0, chin - .02f, len + .1f), .9f); break;
            }
        }

        private void Roof(string kind, Rng r, float w, float top)
        {
            switch (kind)
            {
                case "rack":
                {
                    float z0 = -5.1f, z1 = r.Range(.5f, 3), h = .24f; b.Both(() => { b.Cylinder(Surf.Metal, V(w * .7f, top + h, z0), V(w * .7f, top + h, z1), .04f, 8); for (float z = z0; z <= z1; z += 1.2f) b.Cylinder(Surf.Metal, V(w * .7f, top - .05f, z), V(w * .7f, top + h, z), .035f, 6); });
                    var c = rng.Fork("luggage"); for (float z = z0 + .5f; z < z1 - .3f; z += c.Range(.9f, 1.3f)) for (float x = -1; x < 1.2f; x += 1) { float q = c.Range(.3f, .5f), l = c.Range(.5f, .85f), t = c.Range(.7f, .95f), y = .5f; if (c.Chance(.25f)) continue; b.Tint = c.Range(.85f, 1.1f); b.Block(c.Pick(Surf.Metal, Surf.Accent, Surf.Dark, Surf.Hull), V(x, top + .03f, z), t, MathF.Min(q, y), l, .05f); b.Tint = 1; }
                    break;
                }
                case "tanks":
                {
                    float q = .3f, z0 = r.Range(-5.3f, -4.2f), z1 = r.Range(-.5f, 2); foreach (float x in new[] { -.95f, 0, .95f }) { b.Tank(x == 0 ? Surf.Accent : Surf.Metal, V(x, top + q - .02f, z0), V(x, top + q - .02f, z1), q, Sides(16)); }
                    foreach (float t in new[] { .2f, .8f }) { float z = float.Lerp(z0, z1, t); b.Beam(Surf.Dark, V(-1.35f, top + q, z), V(1.35f, top + q, z), .12f, .16f); } b.Pipe(Surf.Dark, [V(0, top + q, z0 + .1f), V(0, top + q, z0 - .3f), V(0, top - .1f, z0 - .3f)], .06f); break;
                }
                case "winch":
                {
                    float z = r.Range(-1.5f, .5f); b.Cylinder(Surf.Dark, V(-.8f, top + .28f, z), V(.8f, top + .28f, z), .26f, 16); foreach (float x in new[] { -.85f, .85f }) b.Beam(Surf.Accent, V(x, top + .26f, z - .45f), V(x, top + .26f, z + .45f), .12f, .6f);
                    foreach (float x in new[] { -.5f, .5f }) b.Beam(Surf.Accent, V(x, top + .3f, z - .3f), V(x * .5f, top + .42f, Tail - .3f), .16f, .2f); for (float q = z - 1; q > Tail; q -= 1.1f) b.Beam(Surf.Accent, V(-.5f, top + .34f, q), V(.5f, top + .34f, q), .09f, .09f); b.Cylinder(Surf.Metal, V(-.3f, top + .42f, Tail - .25f), V(.3f, top + .42f, Tail - .25f), .16f, 12); break;
                }
                default: // stacks
                    b.Both(() => { for (int i = 0; i < 3; i++) { float z = -5 + i * .75f; b.Pipe(Surf.Metal, [V(w * .6f, top - .2f, z), V(w * .6f, top + .3f, z), V(w * .6f, top + .46f, z - .35f)], .13f, Sides(12)); b.Cylinder(Surf.Dark, V(w * .6f, top + .05f, z), V(w * .6f, top + .2f, z), .18f, 12); } });
                    b.At(V(0, top - .03f, r.Range(-3, -1)), () => { b.Block(Surf.Mech, Vector3.Zero, 1.7f, .3f, 2.6f, .1f); if (Fine) b.At(V(0, .3f, 0), () => Greebles.Patch(b, rng.Fork("intake"), 1.4f, 2.3f, .12f)); }); break;
            }
        }

        private void Gear(string kind, Rng r, float w)
        {
            float x = w * .82f; switch (kind)
            {
                case "skids": b.Both(() => { b.Pipe(Surf.Metal, [V(x, .4f, 4.9f), V(x, .08f, 4.3f), V(x, .08f, -4.9f), V(x, .22f, -5.3f)], .08f, Sides(10)); foreach (float z in new[] { 3.2f, 0, -3.6f }) b.Cylinder(Surf.Dark, V(x * .8f, .75f, z), V(x, .1f, z), .07f, 8); }); break;
                case "legs": b.Both(() => { foreach (float z in new[] { r.Range(3, 3.8f), -4.4f }) Leg(V(x * .9f, .9f, z), V(x + .2f, 0, z), .1f, Surf.Accent, f => { Pad(Surf.Dark, f, .62f, .1f, .8f); }); }); break;
                default: b.Both(() => { foreach (float z in new[] { 3.4f, -3.4f, -4.2f }) { Wheel(V(x, .38f, z), .38f, .34f); b.Beam(Surf.Dark, V(x - .3f, .38f, z), V(x - .3f, .95f, z), .2f, .2f); } }); break;
            }
        }
    }
}
