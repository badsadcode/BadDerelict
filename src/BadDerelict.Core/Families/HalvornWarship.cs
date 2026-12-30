using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

public sealed partial class Halvorn
{
    /// <summary>
    /// The armed mothership: the bunker with its guns run out. The passage disappears inside an armoured keep, plates get thicker and
    /// the ship ends in something that hits. Rooms are those of the <see cref="Bastion"/>.
    /// </summary>
    private sealed class Rampart(ShipRecipe recipe) : Bastion(recipe, Commissioned)
    {
        private static readonly string[] Commissioned =
        [
            "Closing Argument", "Immovable Feast", "Firm Handshake", "Line in the Sand", "Last Word", "Proof of Residence", "Point of Order", "Diplomatic Weight", "Heavy Agenda", "No Further Questions", "Burden of Proof", "Unanimous Verdict",
            "Conversation Stopper", "Bearing Grudges", "Blunt Assessment", "Hard Landing",
        ];

        protected override void Shape()
        {
            string gate = Choose("hangar", "bow", "port", "starboard"), nose = gate == "bow" ? Choose("nose", "anvils", "portcullis", "outworks") : Choose("nose", "rails", "bulldog", "bastion"), hull = Choose("hull", "keep", "flankers", "terraces"), stern = Choose("stern", "bank", "cross", "keep", "cans"), guns = Choose("guns", "line", "casemates", "launchers", "railgun");
            var r = rng.Fork("proportions"); var p = Plan(r, gate, r.Range(26, 36));

            float w = p.House + r.Range(1.9f, 2.4f), roof = Low + r.Range(6.9f, 7.2f), keel = Low - r.Range(3, 4.2f), h0 = MothershipPlan.Aft - 1.6f, end = p.HangarLen + 1.5f, front = p.ToBow ? 1 : end;
            float[] Core(float z, float k) => [z, w * .7f * k, roof - .5f, w * .95f * k, roof - .9f, w * k, roof - 1.7f, w * k, -.15f, w * .945f * k, -.5f, w * .94f * k, Low - .9f, w * .66f * k, keel];
            var house = Hull.FromStations(Core(h0 - 2, .9f), Core(h0, 1), Core(front, 1)); Bare(house, "house", [4, 5, Hull.Top, Hull.Bottom]); Ends(house); if (!p.ToBow) Machinery("housefront", V(0, -.5f, end), w * 1.5f, 6.5f, .8f, true);
            float skin;
            if (p.ToBow)
            {
                float g = p.HangarHalf + r.Range(1.5f, 1.9f), t = Low + p.HangarTall + 1.2f; skin = end + .4f;
                var shed = Hull.FromStations([-2, g * .8f, t, g, t - 1, g, Low + 1, g * .97f, Low - .8f, g * .7f, Low - 1.8f], [end, g * .8f, t, g, t - 1, g, Low + 1, g * .97f, Low - .8f, g * .7f, Low - 1.8f]); Bare(shed, "shed", [2, Hull.Bottom]); shed.Cap(b, true, Surf.Hull, Surf.Dark, (.03f, .2f));
                AtGate(p, skin, () => Portal(p, skin)); Gatehouse(nose, r, p, g, end);
            }
            else { skin = Flank(house, p, 5); AtGate(p, skin, () => Portal(p, skin)); Ram(nose, r, w, roof, keel, end); }

            var tower = Tower(r, p); float e1 = p.EngineFront, e0 = e1 - MothershipPlan.EngineLen;
            Skirts(p, w, keel, h0, front); var (deck, side, x) = Armoured(hull, r, w, h0, e1); Stern(stern, r, e0, e1); Guns(guns, r, p, deck, side, x, h0, e1);
            // Sole: a second keel under the first, with guns that look down
            float d = r.Range(2.6f, 4.4f); var sole = Slab("sole", .3f, Surf.Hull, [h0 - 6, w * .45f, keel + .6f, w * .55f, keel - .4f, w * .34f, keel - d], [h0 + 2, w * .55f, keel + .6f, w * .66f, keel - .5f, w * .42f, keel - d - .8f], [front - 6, w * .55f, keel + .6f, w * .64f, keel - .5f, w * .4f, keel - d - .6f], [front - 1, w * .4f, keel + .6f, w * .46f, keel - .3f, w * .28f, keel - d * .6f]); foreach (float z in new[] { -18f, -7f }) b.With(sole.FrameAt(Hull.Bottom, .5f, z, .1f), () => Turret(3, 2, Surf.Hull, .05f, "point_defence"));
            if (Detail < 2) FlankMarking(b, house, $"H-{Number}", -16.4f, -3.2f, 1.3f, .5f); ship.NavLights(V(w + .15f, .3f, h0 + 2.6f), .45f);
            Rooms(p, house, tower, skin, V(.86f, .92f, 1));
        }

        /// <summary>Thick plates hanging along the flanks below the windows, with gaps where one was lost.</summary>
        private void Skirts(MothershipPlan p, float w, float keel, float h0, float front)
        {
            var c = rng.Fork("skirts"); void Run(float a, float e) { for (float z = a; z < e - 2.5f;) { float l = MathF.Min(c.Range(4.5f, 7.5f), e - z), q = z; bool gone = c.Chance(.12f); var s = c.Chance(.14f) ? Surf.Accent : Surf.Hull; b.Tint = c.Range(.86f, 1.1f); if (!gone) b.Both(() => Slab("skirt", .06f, s, [q, w * .94f, .1f, w + 1, -.5f, w + 1.2f, Low + .4f, w * .9f, Low - 1.5f], [q + l - .5f, w * .94f, .1f, w + 1, -.5f, w + 1.2f, Low + .4f, w * .9f, Low - 1.5f])); b.Tint = 1; z += l; } }
            Run(h0 + .3f, -6.7f); if (p.ToBow) Run(-2.2f, front);
        }

        /// <summary>Around a hangar that opens forward. Everything stays outside the doors and the way out.</summary>
        private void Gatehouse(string kind, Rng r, MothershipPlan p, float g, float end)
        {
            float x = MathF.Max(g, p.GateWide / 2 + 1.7f), top = Low + p.HangarTall + 1.9f, len = r.Range(14, 23);
            switch (kind)
            {
                case "anvils": // a solid block on each side, stepped down towards the front
                {
                    float w = r.Range(3, 4.2f); b.Both(() => b.At(V(x + w + .3f, Low + 1.6f, 0), () =>
                    {
                        Block("anvil", w, 4.4f, -5.4f, 1.4f, end * .8f, .97f, .3f); Block("step", w * .93f, 3.6f, -4.8f, end * .8f + .8f, end + len * .55f, .95f, .15f); Block("face", w * .84f, 2.8f, -4, end + len * .55f + .8f, end + len, .72f, .05f, Surf.Accent); b.Beam(Surf.Mech, V(0, -.4f, end * .6f), V(0, -.4f, end + len * .8f), w * 1.2f, 4, .2f);
                        foreach (float y in new[] { .9f, -2 }) b.At(V(0, y, end + len - 2), () => Cannon(.6f, 6, Surf.Dark)); TurretAt(V(0, 4.3f, end * .45f), 0, 4, 2, Surf.Hull); TurretAt(V(0, 3.5f, end + len * .25f), 0, 3.4f, 2, Surf.Hull); foreach (float z in new[] { 5f, end - 3 }) b.Beam(Surf.Dark, V(-w - 2.5f, 0, z), V(-w * .8f, 0, z), 3, 3, .2f);
                    })); break;
                }
                case "portcullis": // a brow over the doors that carries the guns, and a sill to match
                {
                    float y = top + .3f; Slab("brow", .12f, Surf.Hull, [end - 13, x * .7f, y + 2, x + 1.4f, y + 1, x + 1.6f, y - .1f, x * .8f, y - .2f], [end + 1, x * .72f, y + 2.6f, x + 1.8f, y + 1.3f, x + 2, y - .1f, x * .8f, y - .2f], [end + len * .5f, x * .5f, y + 1.6f, x * .9f, y + .9f, x * .95f, y + .1f, x * .6f, y]);
                    Slab("sill", .2f, Surf.Accent, [end - 14, x * .8f, Low - 2, x + 1, Low - 2.6f, x + .8f, Low - 5, x * .5f, Low - 6], [end + 1, x * .8f, Low - 3.4f, x + 1.2f, Low - 3.9f, x + 1, Low - 6, x * .5f, Low - 7], [end + len * .7f, x * .5f, Low - 4.4f, x * .7f, Low - 4.8f, x * .62f, Low - 5.8f, x * .3f, Low - 6.4f]);
                    b.Both(() => { TurretAt(V(x * .55f, y + 2.2f, end - 3), 0, 4.4f, 3, Surf.Hull); b.At(V(x + 1.6f, Low - 4.6f, end - 5), () => Cannon(.9f, len + 3, Surf.Hull)); b.Beam(Surf.Hull, V(x + .8f, Low + 1, end - 9), V(x + .8f, Low + 1, end - .4f), 1.5f, p.HangarTall * .9f, .2f); }); break;
                }
                default: // gun houses standing off on struts
                {
                    float o = x + r.Range(4.5f, 7.5f), y = Low + r.Range(.5f, 3); b.Both(() => { b.At(V(o, y, 0), () => { Block("outwork", 3, 3.2f, -3.6f, end - 13, end + 3, .9f, .3f); Block("mantlet", 2.4f, 2.2f, -2.6f, end + 3.8f, end + 8, .8f, .05f, Surf.Accent); foreach (float q in new[] { -.95f, .95f }) b.At(V(q, -.2f, end + 5), () => Cannon(.7f, len * .8f, Surf.Dark)); TurretAt(V(0, 3.1f, end - 7), 0, 4, 2, Surf.Hull); }); foreach (float z in new[] { end - 11, end - 4 }) { b.Beam(Surf.Dark, V(g - 1, Low + 1.6f, z), V(o - 2, y, z), 2.6f, 2.2f, .2f); b.Beam(Surf.Metal, V(g - 1, Low + 4, z + 1), V(o - 2, y + 1.6f, z + 1), .7f, .7f); } }); break;
                }
            }
        }

        /// <summary>Ahead of a hangar that opens to the side.</summary>
        private void Ram(string kind, Rng r, float w, float roof, float keel, float end)
        {
            float len = r.Range(17, 27), m = (roof + keel) / 2, h = roof - keel;
            switch (kind)
            {
                case "rails": // two halves of hull that are also the gun
                {
                    float gap = r.Range(1.5f, 2.2f); b.Beam(Surf.Mech, V(0, m, end - .5f), V(0, m, end + len * .3f), w * 1.1f, h * .6f, .15f);
                    foreach (float s in new[] { 1f, -1f }) { float a = m + s * gap, e = s > 0 ? roof + .3f : keel - .2f; float[] S(float z, float k, float q) { float far = a + (e - a) * q; return s > 0 ? [z, w * .5f * k, far, w * .86f * k, far - (far - a) * .3f, w * .9f * k, a + .2f, w * .6f * k, a] : [z, w * .6f * k, a, w * .9f * k, a - .2f, w * .86f * k, far + (a - far) * .3f, w * .5f * k, far]; } Slab("rail" + s, .14f, Surf.Hull, S(end + .8f, 1, 1), S(end + len * .5f, .82f, .85f)); Slab("tip" + s, .06f, Surf.Accent, S(end + len * .5f + .8f, .78f, .8f), S(end + len * (s > 0 ? 1 : .9f), .42f, .4f)); }
                    b.At(V(0, m, end), () => Cannon(1, len * .96f, Surf.Dark)); for (int i = 0; i < 5; i++) b.Both(() => b.Beam(Surf.GlowSoft, V(1.7f, m, end + len * (.14f + i * .15f)), V(1.7f, m, end + len * (.14f + i * .15f) + 1.1f), .5f, gap * 1.1f, .1f)); foreach (float s in new[] { -1f, 1f }) TurretAt(V(s * w * .42f, roof - .3f, end + len * .2f), 0, 3.6f, 2, Surf.Hull); break;
                }
                case "bulldog": // short, wide, and four barrels
                {
                    len *= .62f; b.Beam(Surf.Mech, V(0, m, end - .5f), V(0, m, end + len * .9f), w * 1.3f, h * .6f, .2f);
                    Slab("skull", .12f, Surf.Hull, [end + .9f, w * .8f, roof + .8f, w * 1.12f, roof - .5f, w * 1.16f, m + .5f, w * .9f, m + .3f], [end + len * .7f, w * .74f, roof + .2f, w * 1.06f, roof - 1, w * 1.1f, m + .5f, w * .86f, m + .3f], [end + len, w * .55f, roof - 1.6f, w * .84f, roof - 2.4f, w * .88f, m + .7f, w * .7f, m + .5f]);
                    Slab("jaw", .16f, Surf.Accent, [end + .9f, w * .94f, m - 1.4f, w * 1.2f, m - 1.6f, w * 1.16f, keel + .4f, w * .7f, keel - .8f], [end + len * .85f, w * .94f, m - 1.6f, w * 1.24f, m - 1.8f, w * 1.2f, keel + .2f, w * .7f, keel - 1], [end + len * 1.25f, w * .7f, m - 2.4f, w * .92f, m - 2.7f, w * .86f, keel + .8f, w * .5f, keel]);
                    b.Both(() => { foreach (float x in new[] { .2f, .56f }) b.At(V(w * x, m - .5f, end + len * .5f), () => Cannon(.75f, len * 1.15f, Surf.Dark)); }); TurretAt(V(0, roof + .3f, end + len * .4f), 0, 5, 3, Surf.Hull); break;
                }
                default: // a block with angled corners, turrets on each
                {
                    float o = w + r.Range(2, 5); float[] S(float z, float k, float q) => [z, o * .7f * k, m + (roof - m + .2f) * q, o * .95f * k, m + (roof - m - 1) * q, o * k, m, o * .95f * k, m - (m - keel - 1) * q, o * .66f * k, m - (m - keel + .2f) * q]; b.Beam(Surf.Mech, V(0, m, end - .5f), V(0, m, end + 2), w * 1.4f, h * .7f, .2f);
                    Slab("bastion", .12f, Surf.Hull, S(end + 1, w / o, 1), S(end + len * .3f, 1, 1), S(end + len * .55f, 1, .95f), S(end + len * .8f, .5f, .7f)); Slab("beak", .05f, Surf.Accent, S(end + len * .8f + .8f, .46f, .64f), S(end + len, .14f, .3f)); float t = roof - .2f;
                    b.Both(() => { TurretAt(V(o * .55f, t, end + len * .42f), 0, 4.4f, 2, Surf.Hull); b.At(V(o * .5f, m, end + len * .55f), () => Cannon(.8f, len * .55f, Surf.Dark)); }); break;
                }
            }
        }

        /// <summary>Armour around the passage. Returns what guns can stand on: a deck, a pair of flanks and how far out those are.</summary>
        private (Hull Deck, Hull Side, float X) Armoured(string kind, Rng r, float w, float h0, float e1)
        {
            float a = e1 - 1, e = h0 - 1, l = e - a; float[] S(float z, float x, float t, float u) => [z, x * .7f, t, x * .95f, t - 1, x, (t + u) / 2 + .6f, x * .98f, (t + u) / 2 - .6f, x * .94f, u + 1.4f, x * .62f, u];
            switch (kind)
            {
                case "keep": // tall block that the engine hides behind
                {
                    float x = r.Range(7, 8.6f), t = r.Range(5.4f, 8.6f), u = Low - r.Range(4, 6); var h = Hull.FromStations(S(a, x, t - .5f, u + .5f), S(e, x, t - 1.5f, u)); Bare(h, "keep", [2]); Ends(h); Slab("mantle", .12f, Surf.Hull, [a + 1, x + .2f, t - 1.4f, x + 1.4f, t - 2.2f, x + 1.4f, 1, x + .2f, .4f], [e - 1, x + .2f, t - 2.4f, x + 1.4f, t - 3.2f, x + 1.4f, 1, x + .2f, .4f]);
                    b.Both(() => { for (int i = 0; i < 3; i++) { float z = a + l * (i + .5f) / 3; b.Beam(i == 1 ? Surf.Accent : Surf.Hull, V(x + .5f, -4.4f, z - l * .13f), V(x + .5f, -4.4f, z + l * .13f), 1.8f, 5, .25f); } }); return (h, h, 0);
                }
                case "flankers": // side hulls of their own
                {
                    var h = Hull.FromStations(S(a, 5.6f, 2.6f, -7.4f), S(e + 1, 5.6f, 2.6f, -7.4f)); Bare(h, "core", [1, 2, 3, Hull.Bottom]); Ends(h); float x = r.Range(12, 15.5f), t = r.Range(2.6f, 3.6f), z0 = a - r.Range(6, 11), z1 = h0 - 1; var s = Hull.FromStations([z0, 2.2f, t * .8f, 2.9f, t * .4f, 2.9f, -t * .5f, 2, -t * .9f], [z0 + 4, 2.4f, t, 3.3f, t * .6f, 3.3f, -t * .6f, 2.3f, -t * 1.1f], [z1 - 6, 2.4f, t, 3.3f, t * .6f, 3.3f, -t * .6f, 2.3f, -t * 1.1f], [z1, 1.6f, t * .5f, 2.3f, t * .2f, 2.3f, -t * .4f, 1.5f, -t * .8f]);
                    b.Both(() => { b.At(V(x, Low + .8f, 0), () => { Bare(s, "flanker", [2]); Ends(s); foreach (float q in new[] { .3f, .7f }) b.Beam(Surf.Accent, V(0, t * .5f - .4f, z0 + (z1 - z0) * q - 1.2f), V(0, t * .5f - .4f, z0 + (z1 - z0) * q + 1.2f), 7.2f, t + .6f, .2f); }); for (int i = 0; i < 3; i++) { float z = a + l * (i + .5f) / 3; b.Beam(Surf.Dark, V(4.8f, Low + 1, z), V(x - 2, Low + .8f, z), 3, 2.2f, .2f); } }); return (h, s, x);
                }
                default: // steps of armour, each shorter than the one below
                {
                    Hull top = null!, low = null!; for (int i = 0; i < 4; i++) { float x = 9.6f - i * 1.7f, t = -1.2f + i * 2.3f, d = i * l * .06f; var h = Slab("terrace" + i, .16f, i == 2 ? Surf.Dark : Surf.Hull, [a + d * .4f, x * .86f, t + .6f, x, t - .2f, x * 1.02f, t - 1.6f, x * .9f, i == 0 ? Low - 3.6f : t - 2.2f], [e - d, x * .86f, t + .6f, x, t - .2f, x * 1.02f, t - 1.6f, x * .9f, i == 0 ? Low - 3.6f : t - 2.2f]); if (i == 0) low = h; top = h; } return (top, low, 0);
                }
            }
        }

        private void Guns(string kind, Rng r, MothershipPlan p, Hull deck, Hull side, float x, float h0, float e1)
        {
            float a = e1 + 3, e = MathF.Min(h0 - 6, deck.Z1 - 2), l = e - a; float Top(float z) => deck.Section(z)[0].Y;
            switch (kind)
            {
                case "line":
                {
                    int n = r.Int(2, 3); float s = MathF.Min(r.Range(5, 6.2f), l / n * .72f); for (int i = 0; i < n; i++) { float z = a + s * .8f + (l - s * 1.2f) * i / (n - 1), y = Top(z) + i * s * .4f; b.Cylinder(Surf.Dark, V(0, Top(z) - 1, z), V(0, y, z), s * .82f, 20); b.At(V(0, 0, z), () => { if (i > 0) Block("glacis" + i, s * .74f, y - .3f, Top(z) - .6f, -s * .8f, s * .8f, .9f, .05f); }); TurretAt(V(0, y, z), MathF.PI, s, 3, Surf.Hull, .14f); }
                    break;
                }
                case "casemates": // guns in the walls instead of on top
                {
                    int n = r.Int(3, 4); b.Both(() => b.At(V(x, 0, 0), () => { for (int i = 0; i < n; i++) { float z = a + l * (i + .4f) / n, y = Top(z); float w = side.HalfWidthAt(z, x > 0 ? 0 : -1); b.At(V(w + .4f, x > 0 ? Low + 1 : -1, z), () => { Block("casemate", 1.9f, 1.7f, -1.7f, -2.4f, 2, .8f, 0, i % 2 == 1 ? Surf.Accent : Surf.Hull); foreach (float q in new[] { -.5f, .6f }) b.With(Matrix4x4.CreateRotationY(.7f) * Matrix4x4.CreateTranslation(.7f, q, 1), () => Cannon(.32f, 5.4f, Surf.Dark)); }); } })); TurretAt(V(0, Top(a + 4) - .1f, a + 4), MathF.PI, 4.4f, 2, Surf.Hull); break;
                }
                case "launchers":
                {
                    int n = r.Int(2, 3); float w = deck.Section(a + l / 2)[0].X, step = l / n; if (w < 1) w = 4; for (int i = 0; i < n; i++) { float z = a + step * (i + .5f); b.At(V(0, Top(z), z), () => Cells(4, Math.Max(2, (int)((step - 1.6f) / 1.9f)), 1.9f, i % 2 == 0 ? Surf.Accent : Surf.Hull)); }
                    b.Both(() => b.At(V(w * .75f + 2.4f, Top(a + l * .5f) - .4f, a + l * .5f), () => { b.Beam(Surf.Dark, V(-2, -.4f, 0), V(0, .8f, 0), 1.6f, 1.6f, .2f); b.With(Matrix4x4.CreateRotationX(-.35f) * Matrix4x4.CreateTranslation(0, 1.8f, 0), () => { Block("box", 1.5f, 1.4f, -1.4f, -3.4f, 3.4f, .97f, 0); foreach (float q in new[] { -.65f, .65f }) foreach (float v in new[] { -.6f, .6f }) b.Cylinder(Surf.Dark, V(q, v, 3.2f), V(q, v, 3.6f), .48f, 12); ship.Socket("weapon", V(0, 0, 3.6f), Vector3.UnitZ, 1.4f); }); })); break;
                }
                default: // longer than the deck it stands on
                {
                    float z = a + l * .45f, y = Top(z), len = r.Range(30, 38), s = -p.Side; b.At(V(0, y, z), () => { Block("carriage", 3.6f, 2.6f, -1, -7, 6, .9f, .3f); b.With(Matrix4x4.CreateRotationX(-r.Range(.17f, .25f)) * Matrix4x4.CreateRotationY(-s * .05f) * Matrix4x4.CreateTranslation(0, 5, -2), () => { Block("breech", 2.2f, 2, -1.9f, -7, 4, .9f, .3f, Surf.Accent); foreach (float q in new[] { -.85f, .85f }) b.Beam(Surf.Hull, V(q, 0, 3), V(q, 0, len), .7f, 2, .2f); for (int i = 0; i < 6; i++) b.Beam(i % 2 == 0 ? Surf.Dark : Surf.Metal, V(0, 0, 6 + i * (len - 8) / 6), V(0, 0, 7.2f + i * (len - 8) / 6), 3.1f, 2.7f, .15f); b.Beam(Surf.GlowSoft, V(0, 0, 3), V(0, 0, len - .5f), .7f, .5f, 0); ship.Socket("weapon", V(0, 0, len), Vector3.UnitZ, 1); }); }); break;
                }
            }
        }
    }
}
