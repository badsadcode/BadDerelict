using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

public abstract partial class Family
{
    /// <summary>
    /// What all dropships share: the cabin from <see cref="Planner.Dropship"/>, the box they have to stay inside (<see cref="DropshipPlan.Size"/>,
    /// which fits every mothership's hangar) and the windscreen. A yard derives from this and draws its own outside in <see cref="Shape"/>.
    /// The skin has to enclose the rooms, stand clear of the ramp behind the tail, and slope evenly where the windscreen goes (all tested).
    /// </summary>
    private protected abstract class DropshipYard(ShipRecipe recipe, Palette paint, string[] names) : PartsYard(recipe, "dropship", paint, names, 3, [0, .4f, .8f, 1.2f])
    {
        /// <summary>Tail end of the hull, and the box in x, y and z that nothing may leave.</summary>
        protected const float Tail = DropshipPlan.Tail, MaxX = 4.65f, MaxY = 4.36f, MaxZ = 6.45f;

        public ShipModel Build() { Shape(); ship.BuildInterior(); return ship; } // without its cabin it would have no windscreen and no way in

        /// <summary>Draws the ship: Choose every part, then Plan, then the hull, then Rooms.</summary>
        protected abstract void Shape();

        /// <summary>Where the slope of the nose runs. Call after the last Choose: whatever is still pinned then is an error.</summary>
        protected DropshipPlan Plan(Rng r, float roof)
        {
            if (Pins.Count > 0) throw new ArgumentException($"Unknown part slot '{Pins.Keys.First()}'. Available: {string.Join(", ", ship.Parts.Keys)}");
            return new(new(r.Range(4.1f, 4.2f), roof), new(r.Range(5.1f, 5.45f), r.Range(1.66f, 1.8f)));
        }

        protected void Rooms(DropshipPlan p, Hull body, Vector3 lamp) => ship.InteriorPlan = () => { var m = new Planner(ship, new Rng(ship.Recipe.Seed).Fork("plan"), [body], .3f, .3f).Dropship(p, body); m.LampColor = lamp; return m; };

        /// <summary>A style reduced to what is still visible at this level of detail.</summary>
        protected Style Simple(Style s) => Detail switch { 0 => s, 1 => s with { Panel = 5, Bay = 0, Vent = 0, Hatch = 0, Split = 0 }, _ => s with { Panel = 99, Plate = 0, Bay = 0, Vent = 0, Hatch = 0, Split = 0, TintSpread = 0 } };
        protected int Sides(int fine) => Detail switch { 0 => fine, 1 => fine / 2, _ => 6 };

        /// <summary>Frame lying on the slope around the windscreen.</summary>
        protected void GlassFrame(DropshipPlan p, Surf s, float w = .14f, float t = .1f)
        {
            float lo = DropshipPlan.Floor + DropshipPlan.GlassLow, hi = DropshipPlan.Floor + DropshipPlan.GlassHigh, h = DropshipPlan.GlassHalf; Vector3 P(float x, float y) => V(x, y, p.GlassAt(y));
            foreach (float e in new[] { -1f, 1f }) b.Beam(s, P(e * (h + w / 2), lo - w * .5f), P(e * (h + w / 2), hi + w * .5f), w, t);
            b.Beam(s, P(-h - w, hi + w * .45f), P(h + w, hi + w * .45f), w * .8f, t); b.Beam(s, P(-h - w, lo - w * .45f), P(h + w, lo - w * .45f), w * .8f, t);
        }

        /// <summary>Panels and lights on the tail, on both sides of the ramp.</summary>
        protected void TailSides(float half, float y, float h, Surf lamp = Surf.LightRed)
        {
            float x = (DropshipPlan.RampWide / 2 + .12f + half) / 2, w = half - DropshipPlan.RampWide / 2 - .25f; if (w < .2f) return; var r = rng.Fork("tailsides"); ulong side = r.NextU64();
            b.Both(() => { b.With(Shapes.Frame(V(x, y, Tail - .02f), V(0, 1, 0), V(0, 0, -1), V(-1, 0, 0)), () => { if (Fine) Greebles.Patch(b, new Rng(side), h, w, .16f, 1, 3); else b.Block(Surf.Mech, Vector3.Zero, h, .12f, w); }); b.Beam(lamp, V(x, y + h / 2 + .14f, Tail), V(x, y + h / 2 + .14f, Tail - .12f), w, .1f, 0); });
        }

        /// <summary>Upright ring with a rotor in it, blowing down.</summary>
        protected void Fan(Vector3 c, float r, float h, Surf ring, float tilt = 0)
        {
            b.With(Shapes.Frame(Vector3.Zero, Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY) * Matrix4x4.CreateRotationZ(tilt) * Matrix4x4.CreateTranslation(c), () =>
            {
                b.SmoothDegrees = 40; b.Lathe(i => i is 0 or 1 ? ring : i == 2 ? Surf.Metal : Surf.Dark, [new(r * .94f, -h / 2), new(r, -h * .1f), new(r * .96f, h * .42f), new(r * .86f, h / 2), new(r * .82f, h * .3f), new(r * .84f, -h / 2), new(r * .94f, -h / 2)], Sides(32)); b.SmoothDegrees = 28;
                b.Cylinder(Surf.Dark, V(0, 0, -h * .4f), V(0, 0, h * .34f), r * .2f, Sides(14)); b.Cylinder(Surf.GlowSoft, V(0, 0, -h * .46f), V(0, 0, -h * .4f), r * .15f, Sides(14));
                for (int i = 0; i < 7; i++) b.With(Matrix4x4.CreateRotationZ(MathF.Tau * i / 7), () => b.With(Matrix4x4.CreateRotationY(.45f) * Matrix4x4.CreateTranslation(0, 0, h * .12f), () => b.Beam(Surf.Metal, V(0, r * .16f, 0), V(0, r * .82f, 0), r * .24f, .025f, 0)));
                foreach (float a in new[] { .4f, .4f + MathF.PI / 2 }) b.With(Matrix4x4.CreateRotationZ(a), () => b.Beam(Surf.Dark, V(0, -r * .85f, -h * .3f), V(0, r * .85f, -h * .3f), .07f, .1f, 0));
            });
            ship.Socket("lift_fan", c, -Vector3.UnitY, r);
        }

        /// <summary>Nozzle pointing astern, with something solid to come out of.</summary>
        protected void Nozzle(Vector3 c, float r, float l) { if (Detail < 2) b.At(c, () => ShipParts.Bell(b, r, l, Sides(24))); else b.Cylinder(Surf.Dark, c - V(0, 0, l), c, r, 8); ship.Socket("engine", c - V(0, 0, l), -Vector3.UnitZ, r); }
        /// <summary>Round strut standing on a foot at ground level.</summary>
        protected void Leg(Vector3 hip, Vector3 foot, float r, Surf s, Action<Vector3> pad) { b.Cylinder(s, hip, Vector3.Lerp(hip, foot, .6f), r * 1.35f, 12); b.Cylinder(Surf.Metal, Vector3.Lerp(hip, foot, .5f), foot + V(0, .06f, 0), r, 10); pad(foot); }
        /// <summary>Flat foot on the ground, with an underside.</summary>
        protected void Pad(Surf s, Vector3 p, float w, float h, float l) => b.Beam(s, p + V(0, h / 2, -l / 2), p + V(0, h / 2, l / 2), w, h, .1f);
        protected void Wheel(Vector3 c, float r, float w) { b.Cylinder(Surf.Dark, c - V(w / 2, 0, 0), c + V(w / 2, 0, 0), r, 18, .2f); b.Cylinder(Surf.Metal, c - V(w / 2 + .02f, 0, 0), c + V(w / 2 + .02f, 0, 0), r * .5f, 12); }
        protected void Lamp(Vector3 p, float r, Vector3? to = null) { var d = to ?? Vector3.UnitZ; b.Cylinder(Surf.Dark, p - d * .12f, p + d * .06f, r * 1.25f, 14); b.Cylinder(Surf.LightWhite, p + d * .05f, p + d * .08f, r, 14); }
        /// <summary>Slim gun on a small mount, firing ahead.</summary>
        protected void Gun(Vector3 p, float l, float r = .06f) { b.Beam(Surf.Mech, p - V(0, 0, l * .45f), p, r * 4, r * 4.5f); foreach (float x in new[] { -r, r }) b.Cylinder(Surf.Dark, p + V(x, 0, -.05f), p + V(x, 0, l * .55f), r * .7f, 8); ship.Socket("weapon", p + V(0, 0, l * .55f), Vector3.UnitZ, r * 2); }
    }
}
