using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;
using BadDerelict.Core.Vehicles;

namespace BadDerelict.Core.Families;

public abstract partial class Family
{
    public const string Scout = "scout", Rover = "rover", HeavyHauler = "hauler";
    /// <summary>What every yard builds on wheels.</summary>
    protected static readonly string[] Vehicles = [Scout, Rover, HeavyHauler];

    /// <summary>
    /// What all vehicles share: the running gear, a cabin inside the bodywork, and a shelf of bolt-on parts. A yard derives from this and draws
    /// its own three bodies. The ground is y = 0 and the origin lies below the middle, so a vehicle can be parked on a mothership's dock marker.
    /// Wheels must keep clear of the bodywork at full lock and full travel, and doors of the wheels (all tested).
    /// </summary>
    private protected abstract class VehicleYard(ShipRecipe recipe, Palette paint, string[] names) : PartsYard(recipe, "vehicle" + recipe.Design, paint, names, 2.2f, [0, .14f, .4f, .6f])
    {
        /// <summary>Nothing may leave this box, which every mothership's hangar takes.</summary>
        public static readonly Vector3 Size = MothershipPlan.DefaultCraft;
        protected readonly InteriorModel m = new() { Body = Interiors.Body.Person };
        protected Hull Body = null!; protected BodyShell Shell = null!; private RunningGear gear = null!;

        public ShipModel Build()
        {
            switch (ship.Recipe.Design) { case Scout: BuildScout(); break; case Rover: BuildRover(); break; default: BuildHauler(); break; }
            gear.Build();             ship.InteriorPlan = () => m; ship.BuildInterior(); return ship;
        }
        protected abstract void BuildScout(); protected abstract void BuildRover(); protected abstract void BuildHauler();

        /// <summary>Call after the last Choose: whatever is still pinned then is an error.</summary>
        protected Rng Chosen() => Pins.Count == 0 ? rng.Fork("proportions") : throw new ArgumentException($"Unknown part slot '{Pins.Keys.First()}'. Available: {string.Join(", ", ship.Parts.Keys)}");
        protected string Hinges(params string[] options) => Choose("doors", options);
        protected static Hinge HingeOf(string kind) => kind switch { "suicide" => Hinge.Rear, "gull" => Hinge.Gull, "scissor" => Hinge.Scissor, _ => Hinge.Front };
        protected static float SwingOf(string kind) => kind switch { "gull" => 82, "scissor" => 72, _ => 66 };

        // ------------------------------------------------------------------ body and wheels

        /// <summary>Half section: roof edge, belt line, widest point, sill, edge of the floor. The bands between them are 0 to 3; windows go into band 0.</summary>
        protected static float[] S(float z, float roofX, float roofY, float beltX, float beltY, float wideX, float wideY, float sillX, float sillY, float floorX, float floorY) => [z, roofX, roofY, beltX, beltY, wideX, wideY, sillX, sillY, floorX, floorY];
        protected Style Simple(Style s) => Detail switch { 0 => s, 1 => s with { Panel = 2.5f, Bay = 0, Vent = 0, Hatch = 0, Split = 0 }, _ => s with { Panel = 99, Plate = 0, Bay = 0, Vent = 0, Hatch = 0, Split = 0, TintSpread = 0 } };
        protected int Sides(int fine) => Detail switch { 0 => fine, 1 => fine / 2, _ => 6 };

        /// <summary>Starts the bodywork: a hull with a cabin between two points along it.</summary>
        protected BodyShell Coach(Hull h, Style st, float z0, float z1, float wall = .05f)
        {
            Body = h; var lo = new Vector3(99); var hi = -lo; foreach (float z in h.Breaks.Where(z => z > z0 && z < z1).Append(z0).Append(z1)) foreach (var p in h.Section(z)) { lo = Vector3.Min(lo, V(-p.X, p.Y, z)); hi = Vector3.Max(hi, V(p.X, p.Y, z)); }
            m.Rooms.Add(new(0, "cabin", new(lo + V(wall, wall, 0), hi - V(wall, wall, 0))) { Name = "cabin" });
            float last = h.Z0; foreach (float z in h.Breaks.Skip(1)) { Vector2[] a = h.Section(last + .001f), c = h.Section(z - .001f); float x = MathF.Max(a.Max(p => p.X), c.Max(p => p.X)); if (z - last > .02f) m.Solids.Add(new(V(-x, MathF.Min(a.Min(p => p.Y), c.Min(p => p.Y)), last), V(x, MathF.Max(a.Max(p => p.Y), c.Max(p => p.Y)), z))); last = z; }
            return Shell = new(b, m, rng.Fork("panels"), h, Simple(st), z0, z1, wall);
        }

        protected void Gear(GearLook look) => gear = new(ship, m, look);
        /// <summary>Track that keeps a wheel off the body between two heights at full lock.</summary>
        protected float Track(float z, float r, float w, float steer, float travel, float room = .07f)
        {
            float x = 0; for (float t = -1.12f; t <= 1.13f; t += .08f) for (float y = 0; y <= r * 2 + travel + .05f; y += r * .1f) if (z + t * r > Body.Z0 && z + t * r < Body.Z1) x = MathF.Max(x, Body.HalfWidthAt(z + t * r, y)); float a = MathF.Abs(steer) * MathF.PI / 180;
            return x + room + r * MathF.Sin(a) + w / 2 * (1 + (1 - MathF.Cos(a)));
        }

        /// <summary>One axle placed as close to the body as steering allows. Returns its track.</summary>
        protected float Pair(float z, float r, float w, float steer, float travel, float room = .07f, float arm = 0, float perch = .5f, float min = 0)
        {
            float x = Track(z, r, w, steer, travel, room); var foot = Body.Section(Math.Clamp(z, Body.Z0 + .01f, Body.Z1 - .01f))[^1]; float mount = foot.X * .9f;
            // Wishbones pull the wheel in as it rises
            if (arm == 0) { float l = MathF.Max(travel * 1.45f, x - w * .38f - mount); x = MathF.Max(x + l - MathF.Sqrt(l * l - travel * travel), mount + w * .38f + travel * 1.45f); }
            x = MathF.Max(min, x); // Where the damper stands under the cabin it must not come through the floor
            float at = z + arm * .75f; bool below = at > Shell.Z0 - .3f && at < Shell.Z1 + .3f; gear.Axle(x, z, r, w, mount, steer, travel, arm, perch, below ? Body.Section(at)[^1].Y : 99); return x;
        }

        /// <summary>Rails under the body that the suspension hangs on.</summary>
        protected void Rails(float x, float y, float z0, float z1, float w, float h, int ties, Surf s = Surf.Dark)
        {
            b.Both(() => { b.Beam(s, V(x, y, z0), V(x, y, z1), w, h, .12f); if (Fine) for (float z = z0 + .3f; z < z1 - .2f; z += .55f) b.Cylinder(Surf.Dark, V(x + w * .4f, y, z), V(x + w * .56f, y, z), h * .22f, 10); });
            for (int i = 0; i < ties; i++) { float z = float.Lerp(z0 + .1f, z1 - .1f, i / (ties - 1f)); b.Beam(s, V(-x, y, z), V(x, y, z), w * 1.1f, h * .8f, .15f); }
            if (Fine) b.Pipe(Surf.Metal, [V(x * .4f, y, z0 + .3f), V(x * .4f, y - h * .2f, (z0 + z1) / 2), V(x * .4f, y, z1 - .3f)], h * .16f, 8);
        }

        // ------------------------------------------------------------------ cabin

        private MeshBuilder Room => m.Rooms[0].Mesh;
        protected float FloorAt(float z) => Shell.Inner.Section(z)[^1].Y;

        protected void Mark(string kind, Vector3 p, Vector3 forward) => m.Slots.Add(new(0, kind, p, forward) { Name = $"cabin_{kind}_{m.Slots.Count(s => s.Kind == kind) + 1}" });

        /// <summary>A seat with somebody in mind. The first one is the driver's and gets the controls.</summary>
        /// <param name="facing">1 ahead, -1 astern; 0 sideways, looking inboard.</param>
        protected void Seat(float x, float z, float facing = 1, float size = 1)
        {
            bool driver = m.Crew == 0; float y = FloorAt(z); var q = Room; q.MinSize = b.MinSize; var ahead = facing == 0 ? V(-MathF.Sign(x), 0, 0) : V(0, 0, facing);
            q.With(Shapes.Frame(V(x, y, z), Vector3.Cross(Vector3.UnitY, ahead), Vector3.UnitY, ahead), () =>
            {
                float w = .5f * size, h = .3f;
                foreach (float e in new[] { -.36f, .36f }) q.Beam(Surf.Trim, V(e * w, .03f, -.24f), V(e * w, .03f, .22f), .04f, .06f); q.Beam(Surf.Dark, V(0, .15f, -.2f), V(0, .15f, .16f), w * .7f, .2f, .15f);
                q.Beam(Surf.Fabric, V(0, h, -.24f), V(0, h + .05f, .27f), w * .86f, .13f, .3f); q.Beam(Surf.Fabric, V(0, h + .06f, -.2f), V(0, h + .66f, -.33f), w * .84f, .13f, .3f); q.Beam(Surf.Fabric, V(0, h + .7f, -.32f), V(0, h + .9f, -.33f), w * .5f, .1f, .3f);
                foreach (float e in new[] { -.47f, .47f }) { q.Beam(Surf.Dark, V(e * w, h + .04f, -.2f), V(e * w, h + .1f, .22f), .055f, .13f, .3f); q.Beam(Surf.Dark, V(e * w, h + .12f, -.18f), V(e * w, h + .56f, -.29f), .055f, .13f, .3f); q.Beam(Surf.Accent, V(e * w * .45f, h + .64f, -.25f), V(e * w * .3f, h + .14f, -.1f), .045f, .012f, 0); }
            });
            m.Crew++; Mark(driver ? "driver_seat" : "passenger_seat", V(x, y + .37f, z), ahead);
        }

        /// <summary>Instrument panel across the body, with the driver's controls. Wheel or sticks.</summary>
        protected void Dash(float z, float y, float driver, float reach, bool sticks, float deep = .3f)
        {
            var q = Room; q.MinSize = b.MinSize; float half = MathF.Min(Shell.Inner.HalfWidthAt(z, y - .02f), Shell.Inner.HalfWidthAt(z - deep, y - .02f)) - .015f, floor = FloorAt(z); var r = rng.Fork("dash");
            q.Beam(Surf.Dark, V(0, y - .1f, z - deep), V(0, y - .1f, z), half * 2, .2f, .25f); q.Beam(Surf.Trim, V(0, y - .24f, z - deep * .7f), V(0, y - .24f, z), half * 1.7f, .1f, .2f); q.Beam(Surf.Dark, V(0, (y - .2f + floor) / 2, z - deep * .8f), V(0, (y - .2f + floor) / 2, z - .02f), .22f, y - .2f - floor, .1f);
            void Panel(float x, float w, float h, float up) => q.With(Matrix4x4.CreateRotationX(.32f) * Matrix4x4.CreateTranslation(x, y + up, z - deep - .005f), () =>
            {
                q.Beam(Surf.Dark, V(0, 0, 0), V(0, 0, .04f), w, h, .1f); float a = w / 2 - .02f, c = h / 2 - .02f; q.Quad(Surf.Screen, V(-a, c, -.003f), V(a, c, -.003f), V(a, -c, -.003f), V(-a, -c, -.003f));
                for (int i = 0; i < 3; i++) { float l = a * r.Range(.5f, 1.5f), v = c * (.6f - i * .55f); q.Beam(Surf.Dark, V(-a + l / 2 + .01f, v, -.007f), V(-a + l / 2 + .01f, v, -.002f), l, c * .16f, 0); }
            });
            Panel(driver, .3f, .15f, -.02f); if (half > .5f) Panel(driver > 0 ? -half * .1f : half * .1f, .24f, .17f, 0); if (half > .8f) Panel(-driver, .26f, .15f, -.02f);
            for (int i = 0; i < 14; i++) { float x = (i - 6.5f) / 7 * half * .9f; if (MathF.Abs(x - driver) > .18f) q.Beam(r.Pick(Surf.Accent, Surf.Trim, Surf.LightRed, Surf.LightGreen, Surf.Decal), V(x, y - .14f, z - deep - .012f), V(x, y - .14f, z - deep), .03f, .022f, 0); }
            var hub = V(driver, y - .1f, z - deep - reach); q.Beam(Surf.Dark, V(driver, y - .17f, z - deep + .02f), hub, .05f, .05f, .2f);
            if (sticks) foreach (float e in new[] { -.13f, .13f }) { q.Beam(Surf.Dark, hub, hub + V(e, .02f, 0), .035f, .035f); q.Cylinder(Surf.Accent, hub + V(e, -.02f, 0), hub + V(e, .12f, -.03f), .02f, 10); }
            else q.With(Shapes.Look(hub, hub + V(0, .55f, -1)), () => { q.ArcBand(Surf.Dark, .17f, .028f, .028f, 0, 360, 24); q.Cylinder(Surf.Dark, V(0, 0, -.02f), V(0, 0, .02f), .05f, 12); foreach (float a in new[] { 0f, 2.1f, 4.2f }) q.With(Matrix4x4.CreateRotationZ(a + .5f), () => q.Beam(Surf.Trim, V(0, .03f, 0), V(0, .17f, 0), .03f, .014f, 0)); });
            foreach (float e in new[] { -.1f, .1f }) q.Beam(Surf.Metal, V(driver + e, floor + .1f, z - deep * .9f), V(driver + e, floor + .16f, z - deep * .75f), .07f, .1f, 0);
        }

        /// <summary>Box between the seats with levers.</summary>
        protected void Console(float x, float z0, float z1, float w, float h)
        {
            var q = Room; float y = FloorAt((z0 + z1) / 2); q.Beam(Surf.Dark, V(x, y + h / 2, z0), V(x, y + h / 2, z1), w, h, .12f); q.Beam(Surf.Trim, V(x, y + h + .005f, z0 + .06f), V(x, y + h + .005f, z1 - .06f), w * .7f, .02f, 0);
            foreach (float t in new[] { .55f, .72f, .86f }) { float z = float.Lerp(z0, z1, t); q.Cylinder(Surf.Metal, V(x, y + h, z), V(x, y + h + .13f, z + .03f), .01f, 6); q.Cylinder(t > .8f ? Surf.LightCase : Surf.Accent, V(x, y + h + .11f, z + .025f), V(x, y + h + .16f, z + .037f), .02f, 10); }
        }

        /// <summary>Cupboards along a side wall of a roomy cabin.</summary>
        protected void Lockers(float side, float z0, float z1, float top, int n)
        {
            var q = Room; float y = FloorAt((z0 + z1) / 2), x = MathF.Min(Shell.Inner.HalfWidthAt((z0 + z1) / 2, y + .16f), Shell.Inner.HalfWidthAt((z0 + z1) / 2, y + top)) - .02f; var r = rng.Fork("lockers" + side); float l = (z1 - z0) / n;
            for (int i = 0; i < n; i++)
            {
                float z = z0 + l * (i + .5f); q.Beam(Surf.Trim, V(side * (x - .17f), y + .06f + top / 2, z - l * .48f), V(side * (x - .17f), y + .06f + top / 2, z + l * .48f), .34f, top, .06f); float f = side * (x - .345f);
                int k = r.Int(1, 3); for (int j = 0; j < k; j++) { float h = (top - .06f) / k, c = y + .09f + h * (j + .5f); q.Beam(r.Chance(.3f) ? Surf.Accent : Surf.Wall, V(f, c, z - l * .42f), V(f, c, z + l * .42f), .014f, h - .04f, 0); q.Beam(Surf.Metal, V(f - side * .012f, c, z - .05f), V(f - side * .012f, c, z + .05f), .016f, .02f, 0); }
            }
            Mark("locker", V(side * (x - .3f), y + top * .6f, (z0 + z1) / 2), V(-side, 0, 0));
        }

        /// <summary>Lamp in the headliner.</summary>
        protected void Lamp(float z, Vector3 color, float power = 2.2f, float l = .4f)
        {
            float y = Shell.Inner.Section(z)[0].Y - .02f; Room.Beam(Surf.Lamp, V(0, y, z - l / 2), V(0, y, z + l / 2), .1f, .025f, 0); m.LampColor = color; m.Lights.Add(new(0, V(0, y - .08f, z), color, power, 4, false));
        }

        /// <summary>Two side doors with a place to stand in front of each.</summary>
        protected void SideDoors(string kind, int from, int to, float z0, float z1, string name = "door")
        {
            foreach (float s in new[] { 1f, -1f }) Shell.Door($"{name}_{(s > 0 ? "left" : "right")}", from, to, z0, z1, HingeOf(kind), SwingOf(kind), s);
            foreach (float s in new[] { 1f, -1f }) Entry(V(s * (Body.Section((z0 + z1) / 2).Max(p => p.X) + 1.15f), 0, (z0 + z1) / 2), V(-s, 0, 0), $"{name}_{(s > 0 ? "left" : "right")}");
        }
        protected void Entry(Vector3 p, Vector3 forward, string door) => m.Slots.Add(new(0, "entry", p, forward) { Name = "entry_" + door });

        // ------------------------------------------------------------------ bolt-on parts

        /// <summary>Height of the bodywork at a distance from the centreline.</summary>
        protected float Roof(float x, float z) { var p = Body.Section(z); if (x <= p[0].X) return p[0].Y; for (int i = 1; i < p.Length; i++) if (x <= p[i].X) return float.Lerp(p[i - 1].Y, p[i].Y, (x - p[i - 1].X) / (p[i].X - p[i - 1].X)); return p.MaxBy(q => q.X).Y; }
        /// <summary>Where a bracket at some height starts: just inside the skin, or at a frame further in where the body is lower than that.</summary>
        protected float Flank(float frame, float y, float z) => MathF.Max(frame, Body.HalfWidthAt(Math.Clamp(z, Body.Z0 + .01f, Body.Z1 - .01f), y) - .03f);
        protected Vector3 Off(int band, float s, float z, float lift = 0) => Body.P(band, s, z) + Body.Normal(band, s, z) * lift;

        /// <summary>Fender made of flat plates: over the top and down both sides.</summary>
        protected void Slabs(Surf s, float x, float z, float top, float r, float w, float thick, float drop, float body = 0)
        {
            b.Both(() => b.At(V(x, 0, z), () =>
            {
                b.Beam(s, V(0, top, -r * .62f), V(0, top, r * .62f), w, thick, .3f); foreach (float e in new[] { -1f, 1f }) { b.Beam(s, V(0, top - .01f, e * r * .62f), V(0, top - drop, e * r * 1.24f), w, thick, .3f); b.Beam(Surf.Dark, V(w * .42f, top - thick * .6f, e * r * .5f), V(w * .42f, top - drop - .02f, e * r * 1.17f), w * .08f, thick * 1.2f, 0); }
                if (body > 0) foreach (float e in new[] { -.4f, .4f }) b.Beam(Surf.Dark, V(Flank(body, top - thick, z + e * r) - x, top - thick, e * r), V(0, top - thick, e * r), .09f, .06f);
            }));
        }

        protected void Headlight(Vector3 p, float r, bool square = false, float wide = 1)
        {
            if (square) { b.Beam(Surf.Dark, p - V(0, 0, .1f), p, r * 2.3f * wide, r * 1.7f, .15f); b.Beam(Surf.LightWhite, p - V(0, 0, .01f), p + V(0, 0, .012f), r * 1.9f * wide, r * 1.2f, .1f); }
            else { b.Cylinder(Surf.Dark, p - V(0, 0, .12f), p, r * 1.2f, 18); b.Cylinder(Surf.LightWhite, p - V(0, 0, .01f), p + V(0, 0, .012f), r * .95f, 18); }
            ship.Socket("headlight", p, Vector3.UnitZ, r);
        }
        protected void TailLight(Vector3 p, float w, float h) { b.Beam(Surf.Dark, p, p + V(0, 0, .06f), w * 1.2f, h * 1.4f, .1f); b.Beam(Surf.LightRed, p - V(0, 0, .012f), p, w, h, 0); ship.Socket("tail_light", p, -Vector3.UnitZ, w); }

        /// <summary>Row of lamps on a bar.</summary>
        protected void LightBar(float y, float z, float half, int n, float r = .07f, bool square = false)
        {
            b.Cylinder(Surf.Dark, V(-half, y - r * 1.2f, z - .05f), V(half, y - r * 1.2f, z - .05f), .025f, 8); foreach (float s in new[] { -1f, 1f }) b.Beam(Surf.Dark, V(s * half * .8f, y - r * 1.2f - .1f, z - .07f), V(s * half * .8f, y - r, z - .05f), .04f, .04f);
            for (int i = 0; i < n; i++) Headlight(V(half * .86f * (n == 1 ? 0 : 2f * i / (n - 1) - 1), y, z), r, square);
        }

        protected void Tube(Surf s, float r, params Vector3[] path) => b.Pipe(s, path, r, Fine ? 10 : 6);

        /// <summary>Bent tubes in front of the nose.</summary>
        protected void BullBar(float half, float low, float high, float z, float back, Surf s = Surf.Dark, float r = .035f)
        {
            float m0 = (low + high) / 2; Tube(s, r, V(-half * .8f, low, z - back), V(-half, low + .04f, z), V(-half * .92f, high, z - .06f), V(half * .92f, high, z - .06f), V(half, low + .04f, z), V(half * .8f, low, z - back)); Tube(s, r * .85f, V(-half, low + .06f, z - .01f), V(half, low + .06f, z - .01f)); Tube(s, r * .8f, V(-half * .96f, m0, z - .03f), V(half * .96f, m0, z - .03f));
            foreach (float x in new[] { -.36f, .36f }) Tube(s, r * .8f, V(x * half, low + .05f, z - .01f), V(x * half, high, z - .06f)); b.Both(() => Tube(s, r * .8f, V(half * .9f, high, z - .06f), V(half * .8f, high - .06f, z - back)));
        }
        protected void Winch(Vector3 p, float w) { b.Beam(Surf.Dark, p - V(w * .5f, 0, 0), p + V(w * .5f, 0, 0), .16f, .16f, .2f); b.Cylinder(Surf.Metal, p + V(-w * .3f, 0, .05f), p + V(w * .3f, 0, .05f), .075f, 14); b.Beam(Surf.Accent, p + V(0, -.03f, .1f), p + V(0, -.05f, .19f), .07f, .05f); ship.Socket("winch", p + V(0, 0, .15f), Vector3.UnitZ, .1f); }

        /// <summary>Railing with a floor, on a roof or a deck.</summary>
        protected void Rack(float z0, float z1, float half, float y, float h, Surf s = Surf.Dark, bool open = false)
        {
            Vector3 P(float x, float up, float z) => V(x, y + up, z); foreach (float up in new[] { .05f, h }) { Tube(s, .02f, P(-half, up, z1), P(half, up, z1)); b.Both(() => Tube(s, .02f, P(half, up, z0), P(half, up, z1))); if (!open) Tube(s, .02f, P(-half, up, z0), P(half, up, z0)); }
            int n = Math.Max(2, (int)((z1 - z0) / .5f)); for (int i = 0; i <= n; i++) { float z = float.Lerp(z0, z1, (float)i / n); b.Both(() => { Tube(s, .017f, P(half, -.05f, z), P(half, h, z)); }); b.Beam(s, P(-half, .05f, z), P(half, .05f, z), .035f, .02f, 0); }
        }

        /// <summary>Luggage. Never quite symmetrical.</summary>
        protected void Cargo(string id, float z0, float z1, float half, float y, float high, float fill = .85f)
        {
            var r = rng.Fork(id); for (float z = z0; z < z1 - .15f;)
            {
                float l = MathF.Min(r.Range(.3f, .6f), z1 - z), x = -half; while (x < half - .15f)
                {
                    float w = MathF.Min(r.Range(.25f, .6f), half - x), h = high * r.Range(.45f, 1); b.Tint = r.Range(.85f, 1.1f); int kind = r.Int(0, 5); var c = V(x + w / 2, y, z + l / 2);
                    if (r.Chance(fill)) { if (kind == 0) b.With(Shapes.Frame(c + V(0, h * .32f, -l * .42f), Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ), () => b.Tank(Surf.Fabric, Vector3.Zero, V(0, 0, l * .84f), MathF.Min(w, h) * .32f, 12)); else { var s = r.Pick(Surf.Dark, Surf.Metal, Surf.Accent, Surf.Hull); b.Block(s, c, w * .92f, h, l * .92f, .02f); b.Beam(Surf.Dark, c + V(-w * .25f, h * .5f, -l * .47f), c + V(-w * .25f, h * .5f, l * .47f), .03f, h * 1.02f, 0); } }
                    x += w;
                }
                z += l;
            }
            b.Tint = 1;
        }

        protected void Whip(Vector3 p, float h, float lean = -.12f) { b.Cylinder(Surf.Dark, p, p + V(0, .08f, 0), .03f, 8); Tube(Surf.Metal, .009f, p + V(0, .06f, 0), p + V(0, h * .5f, h * lean * .35f), p + V(0, h, h * lean)); }
        protected void Stack(Vector3 p, float h, float r) { b.Cylinder(Surf.Dark, p, p + V(0, h * .7f, 0), r * 1.25f, 16); b.Cylinder(Surf.Metal, p + V(0, h * .6f, 0), p + V(0, h, 0), r, 14); Tube(Surf.Metal, r * .95f, p + V(0, h * .92f, 0), p + V(0, h + r, -r * .5f), p + V(0, h + r * 1.8f, -r * 2.2f)); ship.Socket("exhaust", p + V(0, h + r * 1.8f, -r * 2.2f), Vector3.Normalize(V(0, .4f, -1)), r); }
        protected void Pipe(Vector3 p, float r, float l) { b.Cylinder(Surf.Dark, p + V(0, 0, l), p + V(0, 0, l * .25f), r * 1.5f, 16); b.Lathe2(p, r, l); ship.Socket("exhaust", p, -Vector3.UnitZ, r); }
        protected void Mirror(Vector3 at, float reach, float h = .2f) { at.X = Flank(0, at.Y, at.Z) + .02f; Tube(Surf.Dark, .013f, at, at + V(reach, .05f, .02f)); b.Beam(Surf.Dark, at + V(reach, .05f, .06f), at + V(reach, .05f, 0), .13f, h, .2f); b.Beam(Surf.Glass, at + V(reach, .05f, 0), at + V(reach, .05f, -.006f), .11f, h - .03f, .1f); }

        /// <summary>Spare tyre lying or hanging somewhere.</summary>
        protected void Spare(Vector3 p, Vector3 axis, float r, float w) => b.With(Shapes.Look(p, p + axis), () => { b.SmoothDegrees = 40; b.Lathe(i => i is 0 or 1 or 6 or 7 ? Surf.Dark : Surf.Rubber, [new(0, -w * .3f), new(r * .55f, -w * .3f), new(r * .6f, -w / 2), new(r * .92f, -w / 2), new(r, -w * .3f), new(r, w * .3f), new(r * .92f, w / 2), new(r * .55f, w / 2), new(r * .5f, w * .25f), new(0, w * .3f)], Sides(28)); b.SmoothDegrees = 28; if (Fine) for (int i = 0; i < 18; i++) b.With(Matrix4x4.CreateRotationZ(MathF.Tau * i / 18), () => b.Beam(Surf.Rubber, V(0, r, -w * .4f), V(0, r, w * .4f), r * .16f, r * .07f, 0)); });

        /// <summary>Gun on a ring, crewed by nobody. Aims ahead.</summary>
        protected void Gun(Vector3 p, float s, int barrels, Surf skin) { b.At(p, () => ShipParts.Turret(b, s, barrels, skin, .03f)); ship.Socket("turret", p, Vector3.UnitY, s); }
        protected void Dish(Vector3 p, float r) { b.At(p, () => ShipParts.Dish(b, r)); ship.Socket("dish", p + V(0, r * .8f, 0), Vector3.Normalize(V(0, .64f, .76f)), r); }

        /// <summary>Rungs up to a door that is out of reach.</summary>
        protected void Steps(float x, float z, float low, float high, float w, float lean = .18f)
        {
            int n = Math.Max(1, (int)MathF.Round((high - low) / .32f)); b.Both(() => { foreach (float e in new[] { -w / 2, w / 2 }) b.Beam(Surf.Dark, V(x + lean, low, z + e), V(x, high, z + e), .05f, .035f); for (int i = 0; i < n; i++) { float t = (i + .15f) / n; b.Beam(Surf.Metal, V(x + lean * (1 - t), low + (high - low) * t, z - w / 2), V(x + lean * (1 - t), low + (high - low) * t, z + w / 2), .13f, .03f, 0); } });
        }

        /// <summary>Hoses and cables that hug the body along a band.</summary>
        protected void Hoses(int band, float z0, float z1, int n, float s0, float ds, float r = .018f)
        {
            if (!Fine) return; var g = rng.Fork($"hoses{band}{z0}"); b.Both(() => { for (int i = 0; i < n; i++) { float s = s0 + i * ds; Tube(i % 3 == 1 ? Surf.Metal : Surf.Dark, r, [Off(band, s, z0, -.02f), Off(band, s, z0 + .05f, r * 1.6f), .. Enumerable.Range(1, 5).Select(k => Off(band, s + (k % 2 == 0 ? ds * .3f : 0), float.Lerp(z0 + .05f, z1 - .05f, k / 6f), r * 1.8f)), Off(band, s, z1 - .05f, r * 1.6f), Off(band, s, z1, -.02f)]); } });
        }

        protected void Number_(int band, float s, float z, float size, string letter) { if (Detail < 2) b.Both(() => b.With(Body.FrameAt(band, s, z, .02f), () => ShipParts.Marking(b, $"{letter}-{Number}", size))); }

        /// <summary>Machinery on a patch that would look empty. Mirrored.</summary>
        protected void Works(string id, Vector3 p, Vector3 normal, Vector3 along, float w, float l, float depth)
        {
            ulong side = rng.Fork(id).NextU64(); var x = Vector3.Cross(normal, along); void One() => b.With(Shapes.Frame(p, x, normal, along), () => { if (Fine) Greebles.Patch(b, new Rng(side), w, l, depth, 1, 3); else b.Block(Surf.Mech, Vector3.Zero, w, depth * .7f, l); }); if (MathF.Abs(p.X) < .01f) One(); else b.Both(One);
        }
    }
}

file static class PipeEnd
{
    /// <summary>Open end of an exhaust.</summary>
    public static void Lathe2(this MeshBuilder b, Vector3 p, float r, float l) => b.At(p, () => b.Lathe(Surf.Metal, [new(0, l * .1f), new(r * .85f, l * .1f), new(r * .85f, 0), new(r, 0), new(r, l * .3f), new(0, l * .3f)], 16));

}
