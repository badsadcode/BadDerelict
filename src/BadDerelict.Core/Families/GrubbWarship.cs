using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

public sealed partial class Grubb
{
    /// <summary>
    /// The armed mothership: the same home with everything the yard uses for breaking ships, pointed the other way. Cargo gave way to plate,
    /// and every gun is far too large for its mounting. Rooms are those of the <see cref="Tender"/>.
    /// </summary>
    private sealed class Bailiff(ShipRecipe recipe) : Tender(recipe, Served)
    {
        private static readonly string[] Served =
        [
            "Final Demand", "Letter Before Action", "Hostile Takeover", "Constructive Dismissal", "Breach of Contract", "Disciplinary Matter", "Terms and Conditions", "Debt Collector", "Without Prejudice", "Gross Misconduct",
            "Liquidated Damages", "Termination Clause", "Exit Strategy", "Penalty Rates", "Forced Redundancy", "Collective Bargaining",
        ];

        protected override void Shape()
        {
            st = Rugged with { Panel = 4.6f, PlateHeight = .22f, BayDepth = .5f, Bay = .22f };
            string gate = Choose("hangar", "bow", "port", "starboard"), nose = gate == "bow" ? Choose("nose", "jaws", "ram", "gauntlet") : Choose("nose", "breaker", "dozer", "rotary"), hull = Choose("hull", "slabs", "walls", "magazine"), stern = Choose("stern", "block", "slab", "stack", "pods"), guns = Choose("guns", "line", "broadside", "mortars", "siege");
            var r = rng.Fork("proportions"); var p = Plan(r, gate, r.Range(26, 36));

            float hw = p.House + r.Range(1.5f, 2.2f), roof = Low + r.Range(6.9f, 7.3f), keel = Low - r.Range(2, 3), end = p.HangarLen + 1.4f, h0 = MothershipPlan.Aft - 1.5f, front = p.ToBow ? 1 : end;
            var house = Box(hw, roof, keel, (h0 - 2, .84f), (h0, 1), (front, 1)); Plated(house, "house", 1.1f); house.Cap(b, false, Surf.Dark, Surf.Mech, (.08f, .3f), (.14f, -.4f)); house.Cap(b, true, Surf.Hull, Surf.Dark, (.03f, .15f));
            if (!p.ToBow) Bulkhead(hw, roof, keel, end + .15f);
            float skin;
            if (p.ToBow)
            {
                float gw = p.HangarHalf + r.Range(1.6f, 2.1f); var shed = Box(gw, Low + p.HangarTall + 1.5f, Low - 1.7f, (-1, 1), (end, 1)); Plated(shed, "shed", .8f); shed.Cap(b, true, Surf.Hull, Surf.Dark, (.02f, .1f)); skin = end + .3f;
                AtGate(p, skin, () => Portal(p, skin)); Prow(nose, r, p, gw, end);
            }
            else { skin = Flank(house, p, 5); AtGate(p, skin, () => Portal(p, skin)); Beak(nose, r, hw, roof, keel, end); }

            var tower = Tower(r, p); float e1 = p.EngineFront, e0 = e1 - MothershipPlan.EngineLen;
            // Fighting keel below the living quarters, with guns of its own
            float kw = hw * .6f, kd = keel - r.Range(3, 5.5f); var belly = Box(kw, keel + 1, kd, (h0 - 5, .7f), (h0, 1), (-6, 1), (front - (p.ToBow ? 1 : 3), .7f)); Plated(belly, "belly", .8f); Ends(belly);
            foreach (float z in new[] { -17f, -8f }) b.With(belly.FrameAt(Hull.Bottom, .5f, z, .1f), () => Turret(3, 2, Surf.Accent, .05f, "point_defence"));
            Belt(p, hw, h0, front); var (deck, side, x) = Armoured(hull, r, h0, e1); Stern(stern, r, e0, e1); Guns(guns, r, p, deck, side, x, h0, e1);
            float t = tower.Section(2)[0].Y; b.Both(() => TurretAt(V(p.Tower * .62f, t - .1f, p.Bridge - 1.5f), 0, 2.2f, 2, Surf.Accent, .15f, "point_defence"));
            Trim(p, house, hw, roof); Rooms(p, house, tower, skin, V(1, .74f, .5f));
        }

        /// <summary>Scrap plate bolted along the flanks, below the windows.</summary>
        private void Belt(MothershipPlan p, float hw, float h0, float front)
        {
            var c = rng.Fork("belt"); void Run(float a, float e, float top) { for (float z = a; z < e - 2;) { float l = MathF.Min(c.Range(3.4f, 6), e - z), h = c.Range(2.8f, 3.8f); var s = c.Chance(.25f) ? Surf.Accent : Surf.Hull; b.Tint = c.Range(.82f, 1.12f); float q = z; b.Both(() => { b.Beam(s, V(hw + .15f, top - h / 2, q), V(hw + .15f, top - h / 2, q + l - .4f), .9f, h, .2f); if (Fine) foreach (float d in new[] { .2f, .8f }) b.Beam(Surf.Metal, V(hw + .6f, top - h * .5f, q + l * d - .4f), V(hw + .6f, top - h * .5f, q + l * d), .22f, h * .8f, .1f); }); b.Tint = 1; z += l; } }
            Run(h0 + .5f, -6.6f, .15f); if (p.ToBow) Run(-2.4f, front, .15f);
        }

        /// <summary>Around a hangar that opens forward. Everything stays outside the doors and the way out.</summary>
        private void Prow(string kind, Rng r, MothershipPlan p, float gw, float end)
        {
            float clear = MathF.Max(gw, p.GateWide / 2 + 1.3f), len = r.Range(15, 25);
            switch (kind)
            {
                case "jaws": // two blunt hulls with a gun in each
                {
                    float w = r.Range(2.9f, 3.8f), x = clear + w + .3f, up = r.Range(3, 4.5f), dn = r.Range(4, 6);
                    b.Both(() =>
                    {
                        b.At(V(x, Low + 2, 0), () => { var h = Box(w, up, -dn, (1.5f, .8f), (5, 1), (end + len * .55f, .96f)); Plated(h, "jaw", .5f); Ends(h); var t = Box(w * .93f, up * .92f, -dn * .92f, (end + len * .55f + .5f, 1), (end + len, .62f)); Plated(t, "tooth", .2f, Surf.Accent); Ends(t); b.At(V(0, (up - dn) / 2, end + len - 3), () => Cannon(w * .3f, 6.5f, Surf.Dark)); foreach (float z in new[] { end - 2, end + len * .3f }) TurretAt(V(0, up - .1f, z), 0, 3.2f, 2, Surf.Hull); });
                        foreach (float z in new[] { 4f, end - 3 }) b.Beam(Surf.Dark, V(gw - 1, Low + 1.5f, z), V(x - w * .6f, Low + 1.5f, z), 2.4f, 3, .2f);
                    }); break;
                }
                case "ram": // the keel runs on under the doors
                {
                    float y = Low - 3.5f, d = r.Range(5, 7), w = clear * .72f; var h = Hull.FromStations([-10, w * .7f, y + 1.6f, w, y + .4f, w, y - d * .5f, w * .9f, y - d + 1, w * .5f, y - d], [end + 1, w * .7f, y, w, y - .8f, w, y - d * .55f, w * .9f, y - d + .6f, w * .5f, y - d - .4f], [end + len * .7f, w * .55f, y - .6f, w * .8f, y - 1.4f, w * .85f, y - d * .6f, w * .7f, y - d + .4f, w * .4f, y - d - .4f]); Plated(h, "ram", .5f); Ends(h);
                    var t = Hull.FromStations([end + len * .7f + .5f, w * .5f, y - .7f, w * .76f, y - 1.5f, w * .8f, y - d * .6f, w * .66f, y - d + .4f, w * .36f, y - d - .3f], [end + len + 2, w * .1f, y - d * .5f, w * .3f, y - d * .55f, w * .34f, y - d * .62f, w * .3f, y - d * .7f, w * .1f, y - d * .75f]); Plated(t, "beak", .1f, Surf.Accent); Ends(t);
                    b.Both(() => { b.At(V(w * 1.02f + .8f, y - d * .45f, end - 4), () => Cannon(.95f, len + 4, Surf.Accent)); foreach (float z in new[] { -6f, end - 5 }) b.Beam(Surf.Dark, V(w * .7f, Low - 1, z), V(w * .7f, y - 1, z), 2.4f, 4, .2f); }); break;
                }
                default: // four arms, each a gun with a shoulder
                {
                    float x = clear + 2; b.Both(() => { foreach (var (y, k) in new[] { (Low + p.HangarTall + 1.2f, 1f), (Low - 2.2f, .8f) }) b.At(V(x, y, 0), () => { float w = 1.9f * k + .4f; var h = Box(w, w * 1.05f, -w * 1.05f, (1.5f, .8f), (4, 1), (end - 4, 1), (end - 1, .8f)); Plated(h, "arm" + k, .8f, k < 1 ? Surf.Accent : Surf.Hull); Ends(h); b.At(V(0, 0, end - 2), () => Cannon(1.05f * k, len * k, Surf.Accent)); foreach (float z in new[] { 5f, end - 5 }) b.Beam(Surf.Dark, V(-w - 2.4f, 0, z), V(-w * .6f, 0, z), 2, 1.8f, .2f); }); }); break;
                }
            }
        }

        /// <summary>Ahead of a hangar that opens to the side: room for one unreasonable weapon.</summary>
        private void Beak(string kind, Rng r, float hw, float roof, float keel, float end)
        {
            float len = r.Range(16, 25), m = (roof + keel) / 2, h = roof - keel;
            switch (kind)
            {
                case "breaker": // two prongs with the gun between them
                {
                    float x = hw * .66f, w = hw * .32f; b.Both(() => b.At(V(x, 0, 0), () => { var n = Box(w, roof - .3f, keel - .6f, (end - .5f, 1), (end + len * .6f, .92f)); Plated(n, "prong", .6f); Ends(n); var t = Box(w * .9f, roof - 1, keel + .1f, (end + len * .6f + .5f, 1), (end + len, .55f)); Plated(t, "tip", .1f, Surf.Accent); Ends(t); TurretAt(V(0, roof - .4f, end + len * .3f), 0, 3.4f, 2, Surf.Accent); }));
                    b.At(V(0, m, end - 1), () => Cannon(hw * .15f, len * 1.12f, Surf.Hull)); foreach (float t in new[] { .2f, .48f }) b.Beam(Surf.Dark, V(-x, m - h * .22f, end + len * t), V(x, m - h * .22f, end + len * t), 2.4f, 2, .2f); break;
                }
                case "dozer": // a blade the height of the ship, guns looking over it
                {
                    var n = Hull.FromStations([end, hw * .7f, roof - .4f, hw * .95f, roof - 1.4f, hw * .97f, m, hw * .95f, keel + 1, hw * .7f, keel], [end + len * .5f, hw * .6f, roof - 1.4f, hw * .8f, roof - 2.4f, hw * .84f, m, hw * .8f, keel + .6f, hw * .6f, keel - .3f]); Plated(n, "neck", .9f); Ends(n);
                    float z = end + len * .5f, o = hw + r.Range(1, 4); var v = Hull.FromStations([z + .4f, o * .8f, roof + .4f, o, roof - .8f, o * 1.02f, m, o, keel - 1, o * .8f, keel - 2.4f], [z + 3, o * .84f, roof + .2f, o * 1.03f, roof - 1, o * 1.05f, m - .5f, o * 1.03f, keel - 1.2f, o * .84f, keel - 2.6f], [z + len * .4f, o * .6f, m - h * .16f, o * .98f, m - h * .22f, o * 1.05f, m - h * .4f, o, keel - 1.4f, o * .84f, keel - 2.4f]); Plated(v, "blade", .15f, Surf.Accent); Ends(v);
                    for (int i = -3; i <= 3; i++) b.Beam(Surf.Dark, V(i * o * .28f, keel - 1, z + len * .3f), V(i * o * .28f, keel - 1.4f, z + len * .4f + 1.8f), 1.1f, 1.3f, .2f); foreach (float s in new[] { -1f, 1f }) TurretAt(V(s * hw * .4f, roof - .8f, end + len * .22f), 0, 4, 2, Surf.Hull, .2f); break;
                }
                default: // a rotary gun of the size other yards use for engines
                {
                    var n = Box(hw * .62f, m + h * .4f, m - h * .4f, (end - .5f, 1), (end + len * .35f, .9f)); Plated(n, "neck", 1); Ends(n); float a = end + len * .3f, rad = r.Range(2.3f, 3), l = len * .95f; b.Cylinder(Surf.Dark, V(0, m, a), V(0, m, a + l * .3f), rad * 1.7f, 26); b.Cylinder(Surf.Accent, V(0, m, a + l * .08f), V(0, m, a + l * .22f), rad * 1.85f, 26);
                    int k = r.Int(5, 7); for (int i = 0; i < k; i++) { float q = MathF.Tau * i / k; b.Cylinder(Surf.Metal, V(rad * MathF.Cos(q), m + rad * MathF.Sin(q), a + l * .28f), V(rad * MathF.Cos(q), m + rad * MathF.Sin(q), a + l), rad * .3f, 12); }
                    foreach (float t in new[] { .55f, .86f }) b.Cylinder(Surf.Dark, V(0, m, a + l * t), V(0, m, a + l * (t + .05f)), rad * 1.4f, 24); b.Cylinder(Surf.Dark, V(0, m, a), V(0, m, a + l * .95f), rad * .5f, 12); ship.Socket("weapon", V(0, m, a + l), Vector3.UnitZ, rad);
                    b.Both(() => b.At(V(hw * .68f, m, 0), () => { var c = Box(hw * .2f, h * .3f, -h * .34f, (end - .5f, 1), (end + len * .5f, .7f)); Plated(c, "cheek", .4f, Surf.Accent); Ends(c); })); break;
                }
            }
        }

        /// <summary>Plate around the passage. Returns what guns can stand on: a deck, a pair of flanks and how far out those are.</summary>
        private (Hull Deck, Hull Side, float X) Armoured(string kind, Rng r, float h0, float e1)
        {
            float a = e1 - 1, e = h0 + .5f, l = e - a; var c = rng.Fork("armour");
            switch (kind)
            {
                case "walls": // a narrow core between two standing walls
                {
                    var core = Box(5, r.Range(1.8f, 3), -7, (a, 1), (e, 1)); Plated(core, "core", 1.8f); float x = r.Range(9.5f, 13), up = r.Range(2, 5), dn = r.Range(8, 11), z1 = h0 - 1.5f; var w = Box(1.5f, up, -dn, (a - 9, .7f), (a - 5, 1), (z1 - 3, 1), (z1, .8f));
                    b.Both(() => { b.At(V(x, 0, 0), () => { Plated(w, "wall", .5f); Ends(w); if (Detail < 2) foreach (float t in new[] { .2f, .5f, .8f }) b.Beam(Surf.Accent, V(1.3f, (up - dn) / 2, a + (z1 - a) * t - 1.3f), V(1.3f, (up - dn) / 2, a + (z1 - a) * t + 1.3f), .9f, (up + dn) * .82f, .15f); }); foreach (float t in new[] { .12f, .5f, .88f }) foreach (float y in new[] { -.5f, -5.5f }) b.Beam(Surf.Dark, V(4, y, a + (z1 - a) * t), V(x - .8f, y, a + (z1 - a) * t), 1.6f, 1.6f, .2f); }); return (core, w, x);
                }
                case "magazine": // ammunition where the containers used to be
                {
                    var core = Box(5.4f, r.Range(2, 3.4f), -7.4f, (a, 1), (e, 1)); Plated(core, "core", 1); int n = Math.Max(2, (int)((l - 4) / 8)); float step = (l - 3) / n, w = r.Range(2.6f, 3.6f), h = r.Range(3, 4); Hull rack = Box(w, h, -h, (a, 1), (h0, 1));
                    foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < n; i++) { if (c.Chance(.1f)) continue; float z = a + 1 + step * i; var surf = c.Chance(.35f) ? Surf.Accent : Surf.Hull; b.Tint = c.Range(.85f, 1.1f); b.At(V(s * (5 + w), Low + 1.2f, 0), () => { var q = Box(w, h, -h, (z, .92f), (z + .8f, 1), (z + step - 1.8f, 1), (z + step - 1, .92f)); Plated(q, "rack" + i, .2f, surf); Ends(q); b.At(V(0, h, z + step / 2 - .5f), () => Cells(2, Math.Max(2, (int)((step - 2) / 1.8f)), 1.7f, Surf.Metal)); }); b.Tint = 1; }
                    return (core, rack, 5 + w);
                }
                default: // one block of plate from house to engine
                {
                    float w = r.Range(7.6f, 9.6f), top = r.Range(2.4f, 4.2f), bot = Low - r.Range(4, 6); var core = Box(w, top, bot, (a, .94f), (a + l * .3f, 1), (e - 4, 1), (e, .9f)); Plated(core, "core", 1.2f);
                    for (float z = a + 1; z < h0 - 5;) { float q = z, d = c.Range(4, 7); b.Tint = c.Range(.85f, 1.1f); var s = c.Chance(.25f) ? Surf.Accent : Surf.Hull; b.Both(() => b.Beam(s, V(w + .2f, bot * .5f - .3f, q), V(w + .2f, bot * .5f - .3f, q + d - .6f), 1.1f, (top - bot) * .42f, .2f)); b.Tint = 1; z += d; }
                    return (core, core, 0);
                }
            }
        }

        private void Guns(string kind, Rng r, MothershipPlan p, Hull deck, Hull side, float x, float h0, float e1)
        {
            float a = e1 + 3, e = h0 - 5, l = e - a; float Top(float z) => deck.Section(z)[0].Y;
            switch (kind)
            {
                case "line": // the nearer to the tower, the higher, so that they fire over each other
                {
                    int n = r.Int(2, 3); float s = MathF.Min(r.Range(5, 6.4f), l / n * .7f); for (int i = 0; i < n; i++) { float z = a + s + (l - s) * i / (n - 1), up = i * s * .42f; b.Cylinder(Surf.Hull, V(0, Top(z) - 1, z), V(0, Top(z) + up, z), s * .8f, 22); TurretAt(V(0, Top(z) + up, z), MathF.PI, s, 3, Surf.Accent, .16f); }
                    break;
                }
                case "broadside":
                {
                    int n = r.Int(3, 4); b.Both(() => b.At(V(x, 0, 0), () => { for (int i = 0; i < n; i++) { float z = a + l * (i + .5f) / n; b.With(side.FrameAt(1, .55f, z, .6f), () => { b.Cylinder(Surf.Dark, V(0, -1.4f, 0), V(0, .1f, 0), 2.7f, 18); Turret(3.7f, 3, Surf.Accent, .14f); }); } })); foreach (float s in new[] { -1f, 1f }) TurretAt(V(s * 2.4f, Top(a + 4) - .1f, a + 4), MathF.PI, 3, 2, Surf.Hull); break;
                }
                case "mortars":
                {
                    int n = r.Int(3, 5); float rad = MathF.Min(l / n * .4f, 2.1f), lean = r.Range(.35f, .6f), y = Top(a + l / 2); b.Beam(Surf.Hull, V(0, y + .5f, a - 1), V(0, y + .5f, e + 1), rad * 2.8f, 2, .2f);
                    for (int i = 0; i < n; i++) { float z = a + l * (i + .5f) / n; b.With(Matrix4x4.CreateRotationX(-MathF.PI / 2 + lean) * Matrix4x4.CreateTranslation(0, y + .6f, z), () => Cannon(rad * .62f, 8.5f, Surf.Accent)); b.Both(() => b.Beam(Surf.Dark, V(rad * 1.25f, y, z), V(rad * 1.15f, y + 4, z + 1.5f), .6f, 1.6f, .2f)); } break;
                }
                default: // one gun. It was on sale
                {
                    float z = a + l * .5f, y = Top(z), len = r.Range(30, 38), q = r.Range(2.2f, 2.9f), s = -p.Side; b.Cylinder(Surf.Dark, V(0, y - 1, z), V(0, y + 1.4f, z), 5, 26); b.Cylinder(Surf.Accent, V(0, y + 1.3f, z), V(0, y + 2.4f, z), 4.3f, 26);
                    b.With(Matrix4x4.CreateRotationX(-r.Range(.2f, .28f)) * Matrix4x4.CreateRotationY(-s * .05f) * Matrix4x4.CreateTranslation(0, y + 5.4f, z), () => { var h = Box(q * 1.45f, q * 1.35f, -q * 1.3f, (-8, .7f), (-6, 1), (4, 1), (6, .8f)); Plated(h, "breech", .9f); Ends(h); b.At(V(0, 0, 3), () => Cannon(q * .62f, len, Surf.Accent)); b.Both(() => b.Tank(Surf.Metal, V(q * 1.1f, q * 1.2f, 1), V(q * 1.1f, q * 1.2f, 13), .5f, 10)); }); b.Both(() => b.Beam(Surf.Hull, V(q * 1.7f, y + 2, z), V(q * 1.7f, y + 7, z), 1.1f, 4, .25f)); break;
                }
            }
        }
    }
}
