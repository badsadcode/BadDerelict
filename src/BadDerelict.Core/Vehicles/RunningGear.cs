using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Interiors;

namespace BadDerelict.Core.Vehicles;

/// <param name="Tread">lugs, blocks, plates, chevrons, chains or ripples.</param>
/// <param name="Rim">steel, spokes, turbine, armour or halo.</param>
/// <param name="Grown">Arms are curved limbs instead of girders.</param>
public sealed record GearLook(string Tread, string Rim, Surf Arms = Surf.Metal, Surf Paint = Surf.Hull, bool Grown = false);

/// <summary>
/// Wheels with everything that holds them. Each wheel is a chain of moving parts, named by axle from the front and by side:
/// suspension_1_left on the chassis > hub_1_left > wheel_1_left, plus damper_1_left_top on the chassis and damper_1_left_foot on the arm.
/// </summary>
internal sealed class RunningGear(ShipModel ship, InteriorModel m, GearLook look)
{
    private static Vector3 V(float x, float y, float z) => new(x, y, z);
    private int axles; private readonly List<(float X, float Z, float R, float W, float Mount, float Steer, float Travel, float Arm, float Perch, float Under)> pairs = [];

    /// <summary>One pair of wheels.</summary>
    /// <param name="x">Middle of the left tyre, from the centreline.</param>
    /// <param name="mount">Where the chassis ends and the arms begin.</param>
    /// <param name="steer">Lock in degrees; negative steers against the front.</param>
    /// <param name="arm">0 for wishbones, else the length of a swing arm along the vehicle; positive trails behind its hinge.</param>
    /// <param name="perch">Height of the damper's upper end over its foot.</param>
    /// <param name="under">Floor of a cabin above the axle, which dampers have to stay below.</param>
    public void Axle(float x, float z, float r, float w, float mount, float steer, float travel, float arm = 0, float perch = .55f, float under = 99) => pairs.Add((x, z, r, w, mount, steer, travel, arm, perch, under));

    /// <summary>Call once, after the last axle. Counts them from the front.</summary>
    public void Build() { foreach (var p in pairs.OrderByDescending(p => p.Z)) Pair(p.X, p.Z, p.R, p.W, p.Mount, p.Steer, p.Travel, p.Arm, p.Perch, p.Under); }

    private void Pair(float x, float z, float r, float w, float mount, float steer, float travel, float arm, float perch, float under)
    {
        axles++; foreach (float side in new[] { 1f, -1f }) One(side, side > 0 ? "left" : "right");

        void One(float side, string name)
        {
            string id = $"{axles}_{name}"; var flip = V(side, 1, 1); bool swing = arm != 0; float knee = x - w * .38f, high = r + (swing ? 0 : -r * .1f), length = swing ? MathF.Abs(arm) : knee - mount, up = MathF.Asin(MathF.Min(.7f, travel / length)) * 180 / MathF.PI;
            var axis = swing ? V(MathF.Sign(arm), 0, 0) : V(0, 0, side); var wheel = new Wheel("wheel_" + id, V(x, r, z) * flip, r, w, axis, up, up, steer, travel); float inner = x - w / 2 - .09f;
            // Swing arms run beside the tyre, wishbones reach into the rim
            var hinge = swing ? V(inner, r + r * .12f, z + arm) : V(mount, high, z);
            Mover Part(string part, Turns turns, Vector3 at, Mover? on) { var v = new Mover(part, turns switch { Turns.Suspension => "suspension", Turns.Hub => "hub", Turns.Wheel => "wheel", _ => "damper" }, "running_gear", at * flip) { Turns = turns, Wheel = wheel, Carrier = on, Axis = turns == Turns.Suspension ? axis : default }; v.Mesh.MinSize = ship.Mesh.MinSize * .6f; m.Movers.Add(v); return v; }
            void Draw(Mover v, Action<MeshBuilder> body) => v.Mesh.At(-v.Pivot, () => v.Mesh.With(Matrix4x4.CreateScale(side, 1, 1), () => body(v.Mesh)));

            var lower = Part("suspension_" + id, Turns.Suspension, hinge, null); var hub = Part("hub_" + id, Turns.Hub, V(swing ? inner : knee, r, z), lower); var tyre = Part(wheel.Name, Turns.Wheel, V(x, r, z), hub); m.Wheels.Add(wheel);
            float bar = r * .11f; Vector3 end = V(knee, high, z), spring;
            if (swing)
            {
                spring = Vector3.Lerp(hinge, V(inner, r, z), .55f) + V(0, bar, 0);
                Draw(lower, q =>
                {
                    q.Cylinder(Surf.Dark, hinge - V(.09f, 0, 0), hinge + V(.07f, 0, 0), bar * 1.7f, 16); q.Cylinder(Surf.Metal, hinge - V(.1f, 0, 0), hinge + V(.085f, 0, 0), bar * .8f, 12);
                    if (look.Grown) { q.SmoothDegrees = 60; q.Sweep(t => t is > .3f and < .6f ? Surf.Accent : look.Arms, t => Shapes.Bezier(hinge, hinge + V(0, r * .34f, -arm * .25f), V(inner, r * 1.4f, z + arm * .3f), V(inner, r, z), t), t => new Vector2(bar * .8f, bar * (1.5f - t * .5f)), _ => V(0, 1, .01f), 14, 10, 2.4f); q.SmoothDegrees = 28; }
                    else { var hip = V(inner, r, z); q.Beam(look.Arms, hinge, hip, bar * 1.3f, bar * 2.2f, .25f); q.Beam(Surf.Dark, Vector3.Lerp(hinge, hip, .2f) + V(bar * .7f, 0, 0), Vector3.Lerp(hinge, hip, .8f) + V(bar * .7f, 0, 0), .03f, bar, 0); }
                    q.Cylinder(Surf.Dark, V(inner - .07f, r, z), V(inner + .06f, r, z), bar * 1.6f, 16);
                });
            }
            else
            {
                spring = V(float.Lerp(mount, knee, .62f), high + bar * .5f, z);
                void Bone(MeshBuilder q, float y, float spread, float thick)
                {
                    foreach (float e in new[] { -spread, spread })
                    {
                        if (look.Grown) { q.SmoothDegrees = 60; q.Sweep(_ => look.Arms, t => Shapes.Bezier(V(mount, y, z + e), V(mount + length * .3f, y + r * .14f, z + e), V(knee - length * .3f, y + r * .1f, z + e * .4f), V(knee, y, z), t), t => new Vector2(thick, thick) * (1.1f - .5f * t), _ => Vector3.UnitY, 10, 8); q.SmoothDegrees = 28; }
                        else q.Beam(look.Arms, V(mount, y, z + e), V(knee, y, z + e * .12f), thick * 1.5f, thick * 1.8f, .25f);
                        q.Cylinder(Surf.Dark, V(mount, y, z + e - thick * 1.6f), V(mount, y, z + e + thick * 1.6f), thick * 1.4f, 12);
                    }
                    q.Beam(Surf.Dark, V(float.Lerp(mount, knee, .5f), y, z - spread * .55f), V(float.Lerp(mount, knee, .5f), y, z + spread * .55f), thick * 1.2f, thick, .2f);
                }
                Draw(lower, q => Bone(q, high, r * .42f, bar * .5f));
                var top = Part("suspension_" + id + "_upper", Turns.Suspension, V(mount, high + r * .36f, z), null); Draw(top, q => Bone(q, high + r * .36f, r * .3f, bar * .36f));
            }
            Draw(hub, q =>
            {
                if (!swing) q.Beam(Surf.Dark, V(knee, high - r * .1f, z), V(knee, high + r * .46f, z), r * .2f, r * .18f, .25f);
                q.Cylinder(Surf.Metal, V(x - w * .3f, r, z), V(x - w * .24f, r, z), r * .36f, 24, .05f); q.Beam(Surf.Accent, V(x - w * .27f, r + r * .2f, z - r * .16f), V(x - w * .27f, r + r * .2f, z + r * .16f), w * .16f, r * .24f, .2f); q.Cylinder(Surf.Dark, V(swing ? inner : knee, r, z), V(x + w * .05f, r, z), r * .13f, 14);
            });
            Draw(tyre, q => q.With(Shapes.Frame(V(x, r, z), -Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX), () => Tyre(q, r, w)));

            // The shock absorber leans in towards the chassis
            var seat = swing ? V(inner - .02f, spring.Y + perch, z + arm * .75f) : V(mount + .02f, spring.Y + perch, z); if (seat.Y > under - .05f) seat = swing ? seat with { Y = under - .05f } : V(MathF.Max(.1f, mount - .28f), under - .05f, z); var foot = swing ? spring - V(.02f, 0, 0) : spring; float span = Vector3.Distance(seat, foot), fat = r * .09f; var along = Vector3.Normalize(foot - seat);
            var upper = Part($"damper_{id}_top", Turns.Damper, seat, null); var low = Part($"damper_{id}_foot", Turns.Damper, foot, lower); upper.Aim = low; low.Aim = upper;
            Draw(upper, q => { q.Cylinder(Surf.Dark, seat - along * .03f, seat + along * span * .55f, fat, 14); q.Cylinder(Surf.Accent, seat + along * span * .5f, seat + along * span * .56f, fat * 1.35f, 14); q.Cylinder(Surf.Dark, seat - V(fat, 0, 0), seat + V(fat, 0, 0), fat * 1.1f, 10); });
            Draw(low, q =>
            {
                q.Cylinder(Surf.Metal, foot, foot - along * span * .62f, fat * .55f, 10); q.Cylinder(Surf.Dark, foot, foot - along * span * .1f, fat * 1.5f, 14); q.Cylinder(Surf.Dark, foot - V(fat, 0, 0), foot + V(fat, 0, 0), fat, 10);
                if (ship.Mesh.MinSize == 0 && !look.Grown) { var (n, h) = (5, span * .5f); var right = Vector3.Normalize(Vector3.Cross(along, Vector3.UnitZ)); var fwd = Vector3.Cross(right, along); q.Pipe(Surf.Accent, Enumerable.Range(0, n * 10 + 1).Select(i => { float a = MathF.Tau * i / 10; return foot - along * (span * .08f + h * i / (n * 10)) + (right * MathF.Cos(a) + fwd * MathF.Sin(a)) * fat * 1.6f; }).ToArray(), fat * .2f, 5); }
            });
            ship.Mesh.With(Matrix4x4.CreateScale(side, 1, 1), () => { var b = ship.Mesh; if (swing) b.Cylinder(Surf.Dark, hinge - V(inner - mount + .06f, 0, 0), hinge - V(.08f, 0, 0), bar * 1.5f, 14); b.Beam(Surf.Dark, seat - V(swing ? inner - mount + .05f : .14f, 0, 0), seat + V(.03f, 0, 0), fat * 3, fat * 2.4f, .2f); if (!swing) { b.Beam(Surf.Dark, V(mount - .12f, high - bar, z), V(mount - .12f, seat.Y, z), .2f, r * .5f, .15f); foreach (float e in new[] { -.42f, .42f }) b.Beam(Surf.Dark, V(mount - .12f, high, z + r * e), V(mount + .02f, high, z + r * e), bar, bar * 1.4f); } });
            tyre.Solids.Add(new(V(-w / 2, -r, -r), V(w / 2, r, r)));
        }
    }

    // ------------------------------------------------------------------ tyres, standing on Z = outside, Y = up

    private void Tyre(MeshBuilder b, float r, float w)
    {
        float lug = look.Tread switch { "ripples" => .012f, "chevrons" => .035f, "blocks" => .05f, "chains" => .045f, _ => .075f } * r, c = r - lug, rim = look.Tread == "plates" ? .56f * r : look.Rim == "halo" ? .74f * r : .58f * r, h = w / 2; b.SmoothDegrees = 45;
        b.Lathe(i => i is >= 3 and <= 9 ? Surf.Rubber : i is 2 or 10 ? Surf.Metal : look.Rim == "halo" && i is 1 or 11 ? Surf.GlowSoft : Surf.Dark,
        [new(rim * .9f, -h * .2f), new(rim * .93f, -h * .7f), new(rim, -h * .78f), new(rim * 1.03f, -h * .84f), new(c * .86f, -h * .98f), new(c * .96f, -h * .9f), new(c, -h * .72f), new(c, h * .72f), new(c * .96f, h * .9f), new(c * .86f, h * .98f), new(rim * 1.03f, h * .84f), new(rim, h * .78f), new(rim * .93f, h * .7f), new(rim * .9f, h * .2f)], 40); b.SmoothDegrees = 28;
        void Round(int n, Action<int> body, float turn = 0) { for (int i = 0; i < n; i++) { int k = i; b.With(Matrix4x4.CreateRotationZ(-MathF.Tau * (i + turn) / n), () => body(k)); } }
        bool far = ship.Mesh.MinSize > .2f; if (far) goto rims;
        switch (look.Tread)
        {
            case "lugs": // tractor: two rows of slanted bars
                Round(17, _ => { b.Beam(Surf.Rubber, V(-r * .1f, c + lug * .4f, -h * .06f), V(r * .12f, c + lug * .25f, h * .93f), r * .1f, lug * 1.35f, .12f); b.Beam(Surf.Rubber, V(r * .12f, c * .95f, h * .9f), V(r * .13f, c * .8f, h * 1.0f), r * .1f, lug, .1f); });
                Round(17, _ => { b.Beam(Surf.Rubber, V(-r * .1f, c + lug * .4f, h * .06f), V(r * .12f, c + lug * .25f, -h * .93f), r * .1f, lug * 1.35f, .12f); b.Beam(Surf.Rubber, V(r * .12f, c * .95f, -h * .9f), V(r * .13f, c * .8f, -h * 1.0f), r * .1f, lug, .1f); }, .5f); break;
            case "blocks":
                foreach (var (z, wide, turn) in new[] { (-.72f, .42f, 0f), (-.24f, .36f, .5f), (.24f, .36f, 0f), (.72f, .42f, .5f) }) Round(22, _ => b.Beam(Surf.Rubber, V(0, c + lug * .3f, h * (z - wide / 2)), V(r * .03f, c + lug * .3f, h * (z + wide / 2)), r * .19f, lug * 1.4f, .15f), turn);
                if (ship.Mesh.MinSize == 0) foreach (float s in new[] { -1f, 1f }) Round(22, _ => b.Beam(Surf.Rubber, V(0, c * .97f, s * h * .9f), V(0, c * .87f, s * h * 1.0f), r * .15f, lug * .7f, .1f), s > 0 ? .5f : 0); break;
            case "plates": // steel-shod: heavy pads bolted round the tyre
                Round(14, _ =>
                {
                    b.Beam(Surf.Dark, V(0, c + lug * .35f, -h * .9f), V(0, c + lug * .35f, h * .9f), r * .34f, lug * 1.3f, .2f); b.Beam(Surf.Dark, V(r * .1f, c + lug * .5f, -h * .55f), V(-r * .1f, c + lug * .5f, h * .55f), r * .16f, lug, 0);
                    foreach (float s in new[] { -1f, 1f }) { b.Beam(Surf.Dark, V(0, c * .99f, s * h * .93f), V(0, c * .8f, s * h * 1.03f), r * .28f, lug * .7f, .2f); foreach (float x in new[] { -.08f, .08f }) b.Cylinder(Surf.Metal, V(x * r, c * .89f, s * h), V(x * r, c * .89f, s * h * 1.06f), r * .022f, 6); }
                }); break;
            case "chevrons":
                Round(26, _ => { foreach (float s in new[] { -1f, 1f }) b.Beam(Surf.Rubber, V(-r * .07f, c + lug * .3f, 0), V(r * .1f, c + lug * .3f, s * h * .9f), r * .13f, lug * 1.4f, .1f); }); break;
            case "chains": // summer tyre, winter temper
                Round(20, _ => { foreach (float z in new[] { -.6f, 0, .6f }) b.Beam(Surf.Rubber, V(0, c + lug * .1f, h * (z - .24f)), V(0, c + lug * .1f, h * (z + .24f)), r * .2f, lug, .1f); });
                Round(12, _ => { foreach (float s in new[] { -1f, 1f }) { b.Beam(Surf.Metal, V(-r * .26f, c + lug * .7f, -s * h * .8f), V(0, c + lug * .85f, 0), r * .045f, r * .04f); b.Beam(Surf.Metal, V(-r * .26f, c + lug * .6f, -s * h * .8f), V(-r * .26f, c * .84f, -s * h * 1.03f), r * .04f, r * .04f); } });
                foreach (float s in new[] { -1f, 1f }) b.At(V(0, 0, s * h * 1.02f), () => b.ArcBand(Surf.Metal, c * .84f, r * .035f, r * .035f, 0, 360, 28)); break;
            default: // ripples
                Round(40, _ => b.Beam(Surf.Rubber, V(-r * .1f, c, -h * .8f), V(r * .1f, c, h * .8f), r * .05f, lug * 2, .2f)); break;
        }
    rims:
        // A disc some way in, and something on it
        float face = h * .3f; void Disc(Surf s, float to, float z, float bulge = 0) => b.Lathe(s, [new(to, z), new(to * .4f, z + bulge), new(0, z + bulge)], 32); void Back() => b.Lathe(Surf.Dark, [new(0, -h * .2f), new(rim * .92f, -h * .2f)], 24);
        void Bolts(int n, float at, float z, float size = .03f) => Round(n, _ => b.Cylinder(Surf.Metal, V(0, at, z), V(0, at, z + r * .035f), r * size, 6)); void Cap(Surf s, float to, float z, float l) => b.Cylinder(s, V(0, 0, z), V(0, 0, z + l), to, 18, .2f);
        switch (look.Rim)
        {
            case "steel": Back(); Disc(look.Paint, rim * .92f, face, h * .22f); Round(8, _ => b.Cylinder(Surf.Dark, V(0, rim * .66f, face - .02f), V(0, rim * .66f, face + h * .13f), rim * .13f, 12), .5f); Bolts(8, rim * .3f, face + h * .22f, .024f); Cap(Surf.Dark, rim * .2f, face + h * .2f, h * .24f); break;
            case "spokes": Back(); Disc(Surf.Dark, rim * .92f, h * .02f); Round(6, _ => { b.Beam(look.Paint, V(0, rim * .16f, face), V(0, rim * .93f, h * .56f), rim * .2f, h * .22f, .25f); b.Beam(Surf.Dark, V(0, rim * .35f, face + h * .16f), V(0, rim * .8f, h * .62f), rim * .06f, h * .06f); }); Cap(Surf.Metal, rim * .26f, h * .1f, h * .5f); Bolts(12, rim * .97f, h * .78f, .018f); break;
            case "turbine": Back(); Disc(Surf.Dark, rim * .92f, 0); Round(11, _ => b.Beam(look.Paint, V(-rim * .02f, rim * .16f, h * .24f), V(rim * .26f, rim * .88f, h * .46f), rim * .12f, h * .3f, .3f)); Cap(Surf.Accent, rim * .22f, h * .1f, h * .42f); break;
            case "armour": Back(); Disc(look.Paint, rim * .95f, h * .74f, h * .1f); Round(6, _ => { b.Beam(Surf.Dark, V(0, rim * .42f, h * .8f), V(0, rim * .8f, h * .78f), rim * .16f, h * .09f, .1f); }); Bolts(16, rim * .9f, h * .73f, .024f); Cap(Surf.Accent, rim * .24f, h * .76f, h * .2f); Cap(Surf.Metal, rim * .12f, h * .9f, h * .14f); break;
            default: // halo: a ring with a light in it and hardly any middle
                b.At(V(0, 0, h * .1f), () => { b.ArcBand(Surf.Glow, rim * .82f, rim * .05f, h * .3f, 0, 360, 36); b.ArcBand(look.Paint, rim * .72f, rim * .08f, h * .7f, 0, 360, 36); });
                Round(5, _ => b.Blade(Surf.Accent, Vector3.UnitZ, (V(rim * .14f, 0, h * .1f), V(-rim * .12f, 0, h * .1f), h * .3f), (V(rim * .36f, rim * .4f, h * .2f), V(rim * .16f, rim * .4f, h * .2f), h * .22f), (V(rim * .3f, rim * .72f, h * .1f), V(rim * .2f, rim * .72f, h * .1f), h * .14f))); b.At(V(0, 0, h * .12f), () => b.Lathe(i => i > 3 ? Surf.GlowSoft : look.Paint, Enumerable.Range(0, 9).Select(i => new Vector2(rim * .24f * MathF.Sin(MathF.PI * i / 8), -rim * .24f * MathF.Cos(MathF.PI * i / 8))).ToArray(), 18)); break;
        }
    }
}
