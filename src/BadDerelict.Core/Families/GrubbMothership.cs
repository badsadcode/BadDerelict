using System.Globalization;
using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

/// <summary>
/// Home and place of work for a crew of eight: a house with a hangar on the front, an engine at the far end of a corridor, and whatever
/// was cheap in between. The rooms come from <see cref="Planner.Mothership"/> and are always all there. The seed decides which way the
/// hangar opens and what the nose, middle, stern and roof look like. Add variety by adding an option to a menu and a case where it is built.
/// </summary>
public sealed partial class Grubb
{
    private const string Hauling = "hauler", Mothership = "mothership";
    public override IReadOnlyList<string> Designs(ShipClass c) => c == ShipClass.Freighter ? [Hauling, Mothership] : [];
    /// <summary>A plain seed still gives a hauler. The mothership has to be asked for.</summary>
    public override IReadOnlyList<string> SeedDesigns(ShipClass c) => c == ShipClass.Freighter ? [Hauling] : [];
    protected override ShipModel BuildDesign(ShipRecipe r) => r.Design == Mothership ? new Tender(r).Build() : base.BuildDesign(r);

    private sealed class Tender(ShipRecipe recipe)
    {
        private static readonly string[] Christened =
        [
            "Zero Hours", "Night Shift", "Double Booked", "Time and a Half", "Lunch Is Cancelled", "On Call", "Unpaid Leave", "Notice Period", "Expenses Pending", "Company Car", "Casual Friday", "Mandatory Fun",
            "Team Player", "Performance Review", "Working Weekend", "Out to Lunch", "Travel Not Included", "Cash in Hand",
        ];
        private readonly Rng rng = new Rng(recipe.Seed).Fork("grubb" + Mothership);
        private readonly Dictionary<string, string> _pins = ShipRecipe.ParseParts(recipe.Parts);
        private ShipModel ship = null!; private MeshBuilder b = null!; private Style st = null!;
        private const float Low = MothershipPlan.Low;
        private bool Fine => recipe.Detail == 0;

        private string Choose(string slot, params string[] options)
        {
            string pick = rng.Fork("choose " + slot).Pick(options);
            if (_pins.Remove(slot, out var pin)) pick = options.Contains(pin) ? pin : throw new ArgumentException($"'{pin}' is not a {slot} that fits here. Available: {string.Join(", ", options)}");
            ship.Parts[slot] = pick; return pick;
        }

        /// <summary>Room for the visiting craft, as length x width x height in metres.</summary>
        private Vector3 CraftSize()
        {
            var d = MothershipPlan.DefaultCraft; if (!_pins.Remove("craft", out var t)) return d;
            var p = t.Split('x').Select(q => float.TryParse(q, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0).ToArray();
            if (p.Length != 3 || p[0] is < 5 or > 18 || p[1] is < 3 or > 14 || p[2] is < 1.5f or > 4.5f) throw new ArgumentException("craft is length x width x height in metres, such as craft=13x9.4x4.4. Limits: 5-18, 3-14, 1.5-4.5");
            ship.Parts["craft"] = t; return V(p[1], p[2], p[0]);
        }

        public ShipModel Build()
        {
            var paint = Paint(new Rng(recipe.Seed).Fork("grubbpaint")).WithWalls(0xB3A27C, 0x4A4238, 0x6A3420);
            ship = new ShipModel(recipe, rng.Fork("name").Pick(Christened), paint, 14); b = ship.Mesh; b.MinSize = recipe.Detail switch { 0 => 0, 1 => 1.1f, 2 => 2.6f, _ => 4 }; st = Rugged with { Panel = 4.2f, BayDepth = .5f };
            string gate = Choose("hangar", "bow", "port", "starboard"), nose = gate == "bow" ? Choose("nose", "tusks", "hood", "bumper") : Choose("nose", "snout", "plough", "cage", "twin"), waist = Choose("middle", "rack", "tanks", "hull", "booms"), stern = Choose("stern", "block", "slab", "stack", "pods"), gear = Choose("gear", "sails", "wings", "crane", "keel", "arrays");
            var r = rng.Fork("proportions"); float tube = waist == "hull" ? r.Range(30, 40) : r.Range(34, 46);
            var p = new MothershipPlan(CraftSize(), gate switch { "bow" => V(0, 0, 1), "port" => V(1, 0, 0), _ => V(-1, 0, 0) }, r.Chance(.5f) ? 1 : -1, r.Range(6.2f, 7.4f), r.Range(10.5f, 13), tube);
            if (_pins.Count > 0) throw new ArgumentException($"Unknown part slot '{_pins.Keys.First()}'. Available: hangar, nose, middle, stern, gear, craft");

            // House and hangar: one long box when the gate is in the flank, a narrower snout ahead of the house when it is in the bow
            float hw = p.House + r.Range(1.3f, 2.2f), roof = Low + r.Range(7.3f, 8.2f), keel = Low - r.Range(1.9f, 3.6f), end = p.HangarLen + 1.4f, h0 = MothershipPlan.Aft - 1.5f;
            var house = Box(hw, roof, keel, (h0 - 2, .84f), (h0, 1), (p.ToBow ? 1 : end, 1)); Plated(house, "house", 1.3f); house.Cap(b, false, Surf.Dark, Surf.Mech, (.08f, .3f), (.14f, -.4f)); house.Cap(b, true, Surf.Hull, Surf.Dark, (.03f, .15f));
            if (!p.ToBow) Bulkhead(hw, roof, keel, end + .15f);
            Machinery("houseback", V(0, (roof + keel) / 2, h0 - 2), hw * 1.2f, (roof - keel) * .6f, .9f);
            float skin;
            if (p.ToBow)
            {
                float gw = p.HangarHalf + r.Range(1.5f, 2.1f); var shed = Box(gw, Low + p.HangarTall + 1.5f, Low - 1.7f, (-1, 1), (end, 1)); Plated(shed, "shed", 1.1f); shed.Cap(b, true, Surf.Hull, Surf.Dark, (.02f, .1f)); skin = end + .3f;
                Portal(p, V(0, 0, skin)); Bow(nose, r, p, gw, end);
            }
            else
            {
                skin = 0; for (int i = 0; i <= 8; i++) skin = MathF.Max(skin, house.HalfWidthAt(5, Low + p.GateTall * i / 8)); skin += .1f; float zc = .1f + p.HangarLen / 2;
                b.With(Matrix4x4.CreateRotationY(MathF.Sign(p.Gate.X) * MathF.PI / 2) * Matrix4x4.CreateTranslation(0, 0, zc), () => Portal(p, V(0, 0, skin))); Snout(nose, r, hw, roof, keel, end);
            }
            var tower = Tower(r, p);
            float e1 = p.EngineFront, e0 = e1 - MothershipPlan.EngineLen; Middle(waist, r, h0 - 1.5f, e1 + 1.2f); float back = Stern(stern, r, e0, e1); Gear(gear, r, p, roof, h0, e0, e1, hw);
            Trim(p, house, hw, roof);
            ship.InteriorPlan = () => new Planner(ship, new Rng(recipe.Seed).Fork("plan"), [house, tower], .8f, .75f).Mothership(p, house, tower, skin);
            ship.BuildInterior(); return ship; // without its rooms this ship would have neither windows nor a hangar
        }

        /// <summary>The yard's usual cross-section, scaled at each (z, scale).</summary>
        private static Hull Box(float w, float top, float bot, params (float z, float k)[] at) => Hull.FromStations(at.Select(q =>
        {
            float m = (top + bot) / 2, t = m + (top - m) * q.k, u = m - (m - bot) * q.k, x = w * q.k, c = MathF.Min(1.1f, (t - u) * .16f); return new[] { q.z, x * .78f, t, x * .975f, t - c, x, m, x * .975f, u + c, x * .7f, u };
        }).ToArray());

        /// <summary>Panels a hull according to the level of detail.</summary>
        private void Plated(Hull h, string id, float busy = 1, Surf main = Surf.Hull)
        {
            var s = st with { Main = main }; s = recipe.Detail switch { 0 => s, 1 => s with { Panel = 9, Bay = 0, Vent = 0, Hatch = 0, Split = 0 }, _ => s with { Panel = 999, Plate = 0, Bay = 0, Vent = 0, Hatch = 0, Split = 0, TintSpread = 0 } };
            DressAll(b, h, rng.Fork(id), s, h.Z0, h.Z1, Fine ? new() { [Hull.Top] = s with { Bay = busy }, [Hull.Bottom] = s with { Bay = busy }, [1] = s with { Bay = .12f, Vent = .1f } } : null);
        }
        private void Ends(Hull h, bool bow = true, bool stern = true) { if (stern) h.Cap(b, false, Surf.Dark, Surf.Mech, (.08f, .3f), (.14f, -.4f)); if (bow) h.Cap(b, true, Surf.Hull, Surf.Mech, (.1f, .4f), (.2f, .4f), (.24f, -.5f)); }
        private void Machinery(string id, Vector3 p, float w, float h, float depth, bool bow = false) { if (Fine) EndDetail(b, rng.Fork(id), p, w, h, depth, bow); }
        private void Engine(float x, float y, float z, float r) { b.Cylinder(Surf.Mech, V(x, y, z - .4f), V(x, y, z + 1.6f), r * .85f, 20); if (recipe.Detail < 2) b.At(V(x, y, z), () => ShipParts.Bell(b, r, r * 1.7f, Fine ? 28 : 12)); else b.Cylinder(Surf.Dark, V(x, y, z - r * 1.6f), V(x, y, z), r, 12); ship.Socket("engine", V(x, y, z - r * 1.7f), -Vector3.UnitZ, r); }

        /// <summary>Heavy frame around the hangar opening, with work lights. Drawn as if the gate faced the bow.</summary>
        private void Portal(MothershipPlan p, Vector3 at)
        {
            float w = p.GateWide, h = p.GateTall, z0 = at.Z - 1.2f, z1 = at.Z;
            b.Both(() => { b.Beam(Surf.Accent, V(w / 2 + .55f, Low + h / 2, z0), V(w / 2 + .55f, Low + h / 2, z1), 1, h + 2, .12f); for (int i = 0; i < 4; i++) b.Beam(Surf.Dark, V(w / 2 + .55f, Low + h * (i + .5f) / 4, z1), V(w / 2 + .55f, Low + h * (i + .5f) / 4, z1 + .05f), .7f, h * .09f, 0); });
            b.Beam(Surf.Accent, V(0, Low + h + .5f, z0), V(0, Low + h + .5f, z1 - .01f), w + .1f, .9f, .1f); b.Beam(Surf.Accent, V(0, Low - .5f, z0), V(0, Low - .5f, z1 - .01f), w + .1f, .9f, .1f);
            b.Both(() => { b.At(V(w / 2 + .55f, Low + h + 1.2f, z1 - .5f), () => { b.Block(Surf.Dark, Vector3.Zero, .8f, .7f, .8f, .1f); b.Beam(Surf.LightWhite, V(0, .35f, .4f), V(0, .35f, .46f), .6f, .4f, 0); }); });
            ship.Socket("hangar", V(0, Low + h / 2, z1), Vector3.UnitZ, w);
        }

        /// <summary>Plates, ribs and hatches on the flat front of the house, for noses that do not cover it.</summary>
        private void Bulkhead(float hw, float roof, float keel, float z)
        {
            float h = roof - keel, m = (roof + keel) / 2; var c = rng.Fork("bulkhead");
            b.Both(() =>
            {
                for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) { b.Tint = c.Range(.85f, 1.12f); b.Beam(c.Chance(.2f) ? Surf.Metal : Surf.Hull, V(hw * (.19f + i * .27f), m + h * (j - 1) * .27f, z - .2f), V(hw * (.19f + i * .27f), m + h * (j - 1) * .27f, z + c.Range(.1f, .4f)), hw * .25f, h * .25f, .06f); b.Tint = 1; }
                b.Beam(Surf.Dark, V(hw * .9f, m, z - .2f), V(hw * .9f, m, z + .6f), .5f, h * .6f, .2f);
            });
        }

        /// <summary>What sticks out past a hangar that opens forward. All of it stays clear of the way out.</summary>
        private void Bow(string kind, Rng r, MothershipPlan p, float gw, float end)
        {
            float clear = MathF.Max(gw, p.GateWide / 2 + 1.2f);
            switch (kind)
            {
                case "tusks":
                {
                    float len = r.Range(9, 17), y = Low + r.Range(.5f, 3), x = clear + 1.7f, drop = r.Range(-2, .5f); ulong s = rng.Fork("tusk").NextU64();
                    b.Both(() => b.At(V(x, y, 0), () =>
                    {
                        var h = Hull.FromStations([-3, 1.2f, 2.2f, 1.9f, 1.4f, 2, 0, 1.8f, -1.4f, 1.1f, -2.0f], [2, 1.5f, 2.6f, 2.2f, 1.8f, 2.3f, 0, 2.1f, -1.8f, 1.4f, -2.4f], [end + len * .5f, 1.2f, 2.0f, 1.8f, 1.4f, 1.9f, 0, 1.7f, -1.5f, 1.1f, -2.0f], [end + len, .7f, .8f + drop, 1.1f, .4f + drop, 1.2f, -.4f + drop, 1.1f, -1.2f + drop, .7f, -1.5f + drop]);
                        Plated(h, "tusk", .5f, Surf.Accent); Ends(h); foreach (float z in new[] { 3f, end - 3 }) b.Beam(Surf.Dark, V(-3, 0, z), V(-1.5f, 0, z), 1.6f, 2.2f, .2f);
                    })); break;
                }
                case "hood":
                {
                    // Far enough above the opening for the upper door to swing
                    float len = r.Range(6, 11), y = Low + p.HangarTall + 1.6f; var h = Hull.FromStations([end - 7, gw * .7f, y + .7f, gw * .98f, y + .5f, gw * .98f, y - .2f, gw * .7f, y - .3f], [end + len * .6f, gw * .75f, y + 1.3f, gw * 1.05f, y + .9f, gw * 1.05f, y - .1f, gw * .75f, y - .2f], [end + len, gw * .45f, y + .9f, gw * .75f, y + .7f, gw * .75f, y, gw * .45f, y - .1f]);
                    Plated(h, "hood", .9f); Ends(h, true, true); b.Both(() => { b.Beam(Surf.Dark, V(gw * .95f, Low + 2, end - 1), V(gw * .95f, y, end + len * .5f), .7f, .7f, .2f); for (int i = 0; i < 3; i++) b.Beam(Surf.LightWhite, V(gw * (.2f + i * .25f), y - .25f, end + len * .55f), V(gw * (.2f + i * .25f), y - .25f, end + len * .55f + .9f), .5f, .16f, 0); }); break;
                }
                default:
                {
                    // Below the lower door when it hangs open
                    float len = r.Range(4, 8), y = Low - 1.7f; var h = Hull.FromStations([end - 9, gw * .7f, y + .1f, gw * .95f, y - .2f, gw * .9f, y - 2.2f, gw * .5f, y - 2.8f], [end + 1, gw * .8f, y - .4f, gw * 1.1f, y - .8f, gw * 1.05f, y - 2.8f, gw * .6f, y - 3.4f], [end + len, gw * .7f, y - 1.6f, gw * .95f, y - 1.9f, gw * .9f, y - 3, gw * .6f, y - 3.4f]);
                    Plated(h, "bumper", .4f, Surf.Accent); Ends(h); for (int i = -2; i <= 2; i++) b.Beam(Surf.Dark, V(i * gw * .36f, y - 2.4f, end + len - 1), V(i * gw * .36f, y - 2.4f, end + len + 1.6f), 1.2f, 1.7f, .2f); break;
                }
            }
        }

        /// <summary>The ship ahead of a hangar that opens to the side.</summary>
        private void Snout(string kind, Rng r, float hw, float roof, float keel, float end)
        {
            float len = r.Range(11, 21), m = (roof + keel) / 2, h = roof - keel;
            switch (kind)
            {
                case "snout": { var n = Hull.FromStations([end, hw * .7f, roof - .5f, hw * .92f, roof - 1.5f, hw * .95f, m, hw * .9f, keel + 1.6f, hw * .6f, keel + .5f], [end + len * .45f, hw * .55f, roof - 1.6f, hw * .78f, roof - 2.8f, hw * .82f, m - .6f, hw * .74f, keel + 1.8f, hw * .5f, keel + .7f], [end + len, hw * .25f, m + .2f, hw * .42f, m - .5f, hw * .45f, m - 1.6f, hw * .4f, keel + 2.2f, hw * .25f, keel + 1.4f]); Plated(n, "nose", 1); Ends(n); Machinery("noseface", V(0, m - 1.4f, end + len - .4f), hw * .5f, 2, 1.2f, true); break; }
                case "plough": { var n = Hull.FromStations([end, hw * .7f, roof - .5f, hw * .95f, roof - 1.6f, hw * .97f, m, hw * .95f, keel + 1, hw * .7f, keel], [end + len * .3f, hw * .66f, roof - h * .38f, hw * .95f, roof - h * .5f, hw, keel + h * .35f, hw * .98f, keel + .2f, hw * .75f, keel - 1], [end + len * .75f, hw * .6f, keel + h * .18f, hw * .98f, keel + h * .08f, hw * 1.04f, keel - .4f, hw, keel - 1.6f, hw * .8f, keel - 2]); Plated(n, "nose", .4f, Surf.Accent); Ends(n); for (int i = -3; i <= 3; i++) b.Beam(Surf.Dark, V(i * hw * .3f, keel - .9f, end + len * .75f - .6f), V(i * hw * .3f, keel - 1.2f, end + len * .75f + 1.8f), 1, 1, .2f); break; }
                case "cage":
                {
                    len += 4; ShipParts.Truss(b, V(0, m, end - 1), V(0, m, end + len), 5, .34f); b.Beam(Surf.Dark, V(0, m, end - 1), V(0, m, end + len), 2.2f, 2.2f, .2f); var c = r.Fork("cage"); int n = (int)(len / 6.6f);
                    for (int i = 0; i < n; i++) foreach (float s in new[] { -1f, 1f }) { if (c.Chance(.15f)) continue; b.Tint = c.Range(.8f, 1.15f); b.At(V(s * 5.2f, m, end + 3.6f + i * 6.6f), () => ShipParts.Container(b, c.Pick(Surf.Accent, Surf.Hull, Surf.Metal, Surf.Dark), 4.6f, 4.6f, 6)); b.Tint = 1; }
                    var tip = Box(4.4f, m + 3.2f, m - 3.2f, (end + len - .5f, .9f), (end + len + 1.5f, 1), (end + len + 5, .6f)); Plated(tip, "tip", 1.2f); Ends(tip); b.At(V(0, m + 3, end + len + 1.5f), () => ShipParts.Dish(b, 2.6f)); break;
                }
                default:
                {
                    float x = hw * .62f; b.Both(() => b.At(V(x, 0, 0), () => { var n = Box(hw * .33f, m + h * .3f, m - h * .42f, (end - .5f, 1), (end + len * .6f, .92f), (end + len, .5f)); Plated(n, "prong", .7f); Ends(n); }));
                    b.Beam(Surf.Dark, V(-x, m - .5f, end + len * .55f), V(x, m - .5f, end + len * .55f), 2.2f, 1.6f, .2f); b.At(V(0, m, end), () => { if (Fine) b.With(Matrix4x4.CreateRotationX(MathF.PI / 2), () => Greebles.Patch(b, rng.Fork("between"), hw * .6f, h * .5f, 1.6f)); }); break;
                }
            }
        }

        private Hull Tower(Rng r, MothershipPlan p)
        {
            float t = p.Tower + r.Range(.9f, 1.2f), y = Low + 2 * Planner.Pitch, top = y + r.Range(3.7f, 4.4f), z1 = p.Bridge + 1.5f, rake = r.Range(-.4f, .9f);
            var h = Hull.FromStations([-10.4f, t * .72f, top - .5f, t * .96f, top - 1, t, y + 1.2f, t, y - 1.4f], [-8.9f, t * .78f, top, t * .985f, top - .7f, t + .1f, y + 1.2f, t + .1f, y - 1.4f], [z1 - 2, t * .78f, top, t * .985f, top - .7f, t + .1f, y + 1.2f, t + .1f, y - 1.4f], [z1, t * .76f, top - .1f, t * .97f, top - .7f, t, y + 1.2f, t, y - 1.4f]);
            Plated(h, "tower", 1); h.Cap(b, false, Surf.Hull, Surf.Mech, (.1f, .15f), (.15f, -.25f)); h.Cap(b, true, Surf.Hull, Surf.Hull, (.04f, .12f));
            b.Beam(Surf.Accent, V(0, top + .02f, z1 - 1.2f), V(0, top + .02f, z1 + .6f + rake), t * 1.7f, .5f, .15f); // brow over the viewport
            float side = r.Chance(.5f) ? 1 : -1; b.At(V(side * t * .45f, top - .1f, -5), () => ShipParts.Mast(b, r.Range(5, 11))); b.At(V(-side * t * .4f, top - .1f, -4), () => ShipParts.Dish(b, r.Range(1.3f, 2.4f)));
            b.At(V(0, top - .1f, 1.5f), () => { b.Block(Surf.Mech, Vector3.Zero, t * .9f, .5f, 4.5f, .15f); if (Fine) b.At(V(0, .5f, 0), () => Greebles.Patch(b, rng.Fork("roof"), t * .8f, 4, 1)); });
            return h;
        }

        /// <summary>Whatever hangs around the passage between house and engine.</summary>
        private void Middle(string kind, Rng r, float front, float back)
        {
            float y = Low + 1.4f, len = front - back, zc = (front + back) / 2; var c = rng.Fork("cargo");
            if (kind == "hull")
            {
                float w = r.Range(5.5f, 8), t = r.Range(3.6f, 5), k = r.Range(.62f, .9f); var h = Box(w, y + t, y - t, (back - 1, 1), (back + len * .3f, k), (back + len * .7f, k), (front + 2, 1)); Plated(h, "waist", 1.4f);
                b.Both(() => { foreach (float q in new[] { .25f, .5f, .75f }) b.Beam(Surf.Dark, V(w * k * .6f, y, back + len * q - .6f), V(w * k * .6f, y, back + len * q + .6f), w * k * .95f, t * k * 2.1f, .15f); }); return;
            }
            ShipParts.Truss(b, V(0, y, back - 1), V(0, y, front + 1), 5.2f, .34f); foreach (float x in new[] { -1f, -.3f, .6f }) b.Cylinder(x > 0 ? Surf.Accent : Surf.Metal, V(x, y + 3, back - 2), V(x, y + 3, front + 2), .22f, 8);
            switch (kind)
            {
                case "rack":
                {
                    int n = Math.Max(2, (int)((len - 2) / 9)); float pitch = (len - 1) / n, w = r.Range(5, 6.4f), tall = r.Range(3.4f, 4.4f);
                    for (int i = 0; i < n; i++)
                    {
                        float z = back + .5f + pitch * (i + .5f); foreach (float q in new[] { z - pitch / 2 + .3f, z + pitch / 2 - .3f }) { b.Beam(Surf.Hull, V(-w - 3.4f, y, q), V(-2.6f, y, q), .5f, 1.1f); b.Beam(Surf.Hull, V(2.6f, y, q), V(w + 3.4f, y, q), .5f, 1.1f); b.Both(() => b.Beam(Surf.Hull, V(w + 3.2f, y - tall, q), V(w + 3.2f, y + tall, q), .5f, .5f)); }
                        foreach (float s in new[] { -1f, 1f }) foreach (float v in new[] { -1f, 1f }) { if (c.Chance(.14f)) continue; b.Tint = c.Range(.75f, 1.2f); b.At(V(s * (w / 2 + 2.95f), y + v * (tall / 2 + .1f), z), () => ShipParts.Container(b, c.Pick(Surf.Accent, Surf.Hull, Surf.Hull, Surf.Metal, Surf.Dark), w, tall, pitch - 1.3f)); b.Tint = 1; }
                    }
                    break;
                }
                case "tanks":
                {
                    bool balls = r.Chance(.5f); float rad = r.Range(3.4f, 4.6f); int n = balls ? (int)(len / (rad * 2 + .8f)) : 1; float step = len / n;
                    b.Both(() => { for (int i = 0; i < n; i++) { float z = back + step * (i + .5f), l = balls ? rad * .78f : len / 2 - 1.5f; foreach (float v in balls ? new[] { 0f } : [-1f, 1f]) { var o = V(rad + 2.9f, y + v * (rad * .98f), z); b.Tank(i % 3 == 1 ? Surf.Accent : Surf.Hull, o - V(0, 0, l), o + V(0, 0, l), rad * (v == 0 ? 1 : .94f), 24); foreach (float q in balls ? new[] { 0f } : [-l * .6f, 0, l * .6f]) b.At(o + V(0, 0, q), () => b.ArcBand(Surf.Dark, rad * (v == 0 ? 1.01f : .95f), .4f, .9f, 0, 360, 24)); b.Beam(Surf.Dark, V(2.2f, y, z), V(rad + 1, y + v * rad * .5f, z), 1.2f, 1.6f); } } });
                    break;
                }
                default:
                {
                    float x = r.Range(9, 12.5f), v = r.Range(-1.5f, 2.5f); int n = (int)(len / 8);
                    b.Both(() => { b.At(V(x, y + v, 0), () => { var h = Box(r.Fork("boom").Range(1.7f, 2.7f), 2.1f, -2.1f, (back - 8, .8f), (back - 4, 1), (front + 3, 1), (front + 7, .7f)); Plated(h, "boom", .8f); Ends(h); }); for (int i = 0; i < n; i++) { float z = back + len * (i + .5f) / n; b.Beam(Surf.Metal, V(2.5f, y - 1, z), V(x - 1, y + v, z), .7f, 1, .2f); b.Beam(Surf.Metal, V(2.5f, y + 1.4f, z), V(x - 1, y + v + .8f, z + 2.5f), .4f, .4f); } });
                    foreach (float s in new[] { -1f, 1f }) { if (c.Chance(.25f)) continue; b.At(V(s * (x + 4.4f), y + v, zc + c.Range(-4, 4)), () => ShipParts.Container(b, c.Pick(Surf.Accent, Surf.Hull, Surf.Metal), 4, 4, 9)); }
                    break;
                }
            }
        }

        /// <summary>The engine room's hull and the engines. Returns where the hull ends.</summary>
        private float Stern(string kind, Rng r, float e0, float e1)
        {
            float top = Low + MothershipPlan.EngineTall + 1.4f, bot = Low - 1.9f, z0 = e0 - 1.6f, z1 = e1 + 1.6f, w = MothershipPlan.EngineHalf + 1.6f, m = (top + bot) / 2;
            switch (kind)
            {
                case "slab":
                {
                    float wide = r.Range(14, 19), big = r.Range(1.9f, 2.5f); int n = r.Int(4, 6); var h = Box(wide, top, bot, (z0, .94f), (z0 + 5, 1), (z1 - 3, 1), (z1, .8f)); Plated(h, "drive", 1.3f); Ends(h); Machinery("stern", V(0, m, z0), wide * 1.5f, 6, 1.2f);
                    for (int i = 0; i < n; i++) Engine((i - (n - 1) / 2f) * wide * 1.7f / n, m, z0, big); return z0;
                }
                case "stack":
                {
                    top += r.Range(5, 9); bot -= r.Range(3, 6); w += r.Range(0, 1.5f); var h = Box(w, top, bot, (z0, .9f), (z0 + 5, 1), (z1 - 4, 1), (z1, .72f)); Plated(h, "drive", 1.3f); Ends(h); m = (top + bot) / 2; Machinery("stern", V(0, m, z0), w * 1.4f, (top - bot) * .8f, 1.2f);
                    float q = (top - bot) * .29f; Engine(0, m, z0, q * .52f); Engine(0, m + q, z0, q * .4f); Engine(0, m - q, z0, q * .4f); foreach (float s in new[] { -1f, 1f }) Engine(s * w * .62f, m, z0, 1); return z0;
                }
                case "pods":
                {
                    var h = Box(w, top, bot, (z0, .88f), (z0 + 4, 1), (z1 - 3, 1), (z1, .8f)); Plated(h, "drive", 1.3f); Ends(h); Machinery("stern", V(0, m, z0), w * 1.3f, 7, 1.2f); Engine(0, m, z0, r.Range(2, 2.8f));
                    float x = w + r.Range(5, 10), y = m + r.Range(-4, 5), pr = r.Range(3, 4), l = r.Range(17, 27), a = e0 - r.Range(3, 9);
                    b.Both(() => { b.At(V(x, y, 0), () => { var n = Box(pr, pr, -pr, (a, .85f), (a + 4, 1), (a + l - 5, .95f), (a + l, .5f)); Plated(n, "pod", .9f, Surf.Accent); Ends(n); }); foreach (float z in new[] { e0 + 3, e0 + 10 }) b.Beam(Surf.Dark, V(w - 1, m, z), V(x - pr * .7f, y, z), 2.6f, 1.7f, .2f); });
                    foreach (float s in new[] { -1f, 1f }) Engine(s * x, y, a, pr * .8f); return a;
                }
                default:
                {
                    w += r.Range(1, 3.5f); top += r.Range(0, 1.5f); var h = Box(w, top, bot - 1, (z0 - 2, .86f), (z0 + 4, 1), (z1 - 4, 1), (z1, .75f)); Plated(h, "drive", 1.3f); Ends(h); float q = r.Range(3.2f, 4); Machinery("stern", V(0, m, z0 - 2), w * 1.4f, 8, 1.2f);
                    Engine(0, m, z0 - 2, q); foreach (float s in new[] { -1f, 1f }) { Engine(s * (q + 2.2f), m + 2, z0 - 2, 1.7f); Engine(s * (q + 1.7f), m - 3, z0 - 2, 1.2f); } return z0 - 2;
                }
            }
        }

        /// <summary>The one large thing bolted on last.</summary>
        private void Gear(string kind, Rng r, MothershipPlan p, float roof, float h0, float e0, float e1, float hw)
        {
            float top = Low + MothershipPlan.EngineTall, len = r.Range(10, 17), zm = (h0 + e1) / 2;
            void Sail(Vector3 n, Vector3 root, Vector3 tip, float chord) { b.Blade(Surf.Dark, n, (root + V(0, 0, chord / 2), root - V(0, 0, chord / 2), .7f), (tip + V(0, 0, chord * .32f), tip - V(0, 0, chord * .5f), .4f)); for (int i = 0; i < 6; i++) { float t = (i + .5f) / 6 - .5f; b.Beam(i % 3 == 2 ? Surf.Accent : Surf.Metal, Vector3.Lerp(root, tip, .06f) + V(0, 0, -t * chord * .9f), Vector3.Lerp(root, tip, .94f) + V(0, 0, -t * chord * .74f - chord * .08f), .9f, .5f, .1f); } }
            switch (kind)
            {
                case "sails": b.Both(() => { var d = Vector3.Normalize(V(r.Fork("lean").Range(.25f, .9f), 1, 0)); Sail(Vector3.Normalize(V(d.Y, -d.X, 0)), V(4.5f, top, e0 + 7.5f), V(4.5f, top, e0 + 5) + d * len, 12); }); break;
                case "wings": b.Both(() => Sail(Vector3.UnitY, V(5, Low + 5.4f, zm + 2), V(9 + len * 1.3f, Low + 5.4f + r.Fork("lift").Range(-3, 4), zm - 3), r.Fork("chord").Range(9, 15))); break;
                case "keel": Sail(Vector3.UnitX, V(0, Low - 1.4f, e0 + 8), V(0, Low - 4 - len, e0 + 4), 13); b.Both(() => Sail(Vector3.UnitX, V(4, top, e0 + 7), V(4.5f, top + len * .6f, e0 + 4), 8)); break;
                case "crane":
                {
                    float s = -p.Side, x = s * hw * .62f, z = h0 + 5, up = roof + r.Range(5, 8), reach = r.Range(16, 26); b.Block(Surf.Dark, V(x, roof - .4f, z), 3.6f, 1.2f, 3.6f, .3f); b.Cylinder(Surf.Accent, V(x, roof, z), V(x, up, z), 1, 14);
                    ShipParts.Truss(b, V(x, up, z + 5), V(x, up, z - reach), 1.6f, .22f, Surf.Accent, Surf.Accent); b.Block(Surf.Metal, V(x, up - 1.3f, z + 3.4f), 2.4f, 2.6f, 3, .3f); b.Beam(Surf.Dark, V(x, up - .3f, z - reach * .8f), V(x, up - .3f, z - reach * .8f + 1.6f), 2, 1, .2f); b.Cylinder(Surf.Dark, V(x, up - 1, z - reach * .8f + .8f), V(x, up - 5, z - reach * .8f + .8f), .1f, 6); b.Block(Surf.Accent, V(x, up - 5.8f, z - reach * .8f + .8f), .9f, .9f, .9f, .2f); break;
                }
                default: { int n = r.Int(2, 3); for (int i = 0; i < n; i++) { float z = h0 + 2 + i * 4.4f, x = (i % 2 == 0 ? 1 : -1) * hw * .5f; b.At(V(x, roof - .2f, z), () => ShipParts.Dish(b, r.Range(2.2f, 3.6f))); } b.Both(() => b.At(V(3.4f, top + 1.2f, e0 + 7), () => ShipParts.Mast(b, len))); break; }
            }
        }

        /// <summary>Numbers, thrusters and navigation lights.</summary>
        private void Trim(MothershipPlan p, Hull house, float hw, float roof)
        {
            if (recipe.Detail < 2) FlankMarking(b, house, $"T-{recipe.Seed % 90 + 10}", -16.5f, Low - .3f, 1.5f, .2f);
            b.Both(() => { b.With(house.FrameAt(0, .5f, -19.5f, .1f), () => ShipParts.RcsBlock(b, 1.4f)); });
            ship.NavLights(V(hw + .1f, Low + 6.1f, -10), .45f);
        }
    }
}
