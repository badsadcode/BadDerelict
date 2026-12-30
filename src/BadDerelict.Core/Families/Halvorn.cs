using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

/// <summary>
/// Halvorn Deep Yards: armour bolted over guts. Slabs of calm grey plate stop short of each other
/// and dense machinery shows in the gaps. Unlike the other yards, ships are assembled: a layout
/// places the big masses, then prow, citadel and drive are chosen independently.
/// </summary>
public sealed partial class Halvorn : Family
{
    public override string Key => "halvorn";
    public override string Name => "Halvorn Deep Yards";

    /// <summary>Hand-composed ships that exist by name only: the seed varies their details but never picks them.</summary>
    private static readonly string[] Classics = ["monolith", "overbite", "broadtail", "sponson", "ram"];
    private static string[] Warships => [.. Frames.Keys, .. Classics];
    private static readonly string[] Freighters = ["bulk", "lifter", "carousel"], Fighters = ["gunboat"];
    public override IReadOnlyList<string> Designs(ShipClass c) => c switch { ShipClass.Warship => [.. Warships, Mothership], ShipClass.Freighter => [.. Freighters, Mothership], ShipClass.Fighter => Fighters, ShipClass.Vehicle => Vehicles, _ => [] };

    public override bool IsAssembled(string? design) => design != null && Frames.ContainsKey(design);
    public override IReadOnlyList<string> SeedDesigns(ShipClass c) => c switch { ShipClass.Warship => [.. Frames.Keys], ShipClass.Freighter => Freighters, _ => Designs(c) };

    public override ShipModel Build(ShipClass cls, ulong seed) => cls is ShipClass.Dropship or ShipClass.Vehicle ? Build(new ShipRecipe(Key, cls, seed)) : BuildDesign(new(Key, cls, seed));

    protected override ShipModel BuildDesign(ShipRecipe recipe)
    {
        var (cls, seed) = (recipe.Class, recipe.Seed); string design = recipe.Design ?? new Rng(seed).Fork(Key + cls + "design").Pick([.. SeedDesigns(cls)]);
        if (design == Mothership) return cls == ShipClass.Warship ? new Rampart(recipe).Build() : new Bastion(recipe).Build();
        if (recipe.Parts != null && !IsAssembled(design)) throw new ArgumentException($"'{design}' is not assembled from parts. These are: {string.Join(", ", Frames.Keys)}");
        var y = new Yard(recipe with { Design = design }, new Rng(seed).Fork(Key + design), Paint(new Rng(seed).Fork(Key + "paint")));
        if (IsAssembled(design)) return y.Assemble(design);
        return design switch { "monolith" => y.Monolith(), "overbite" => y.Overbite(), "broadtail" => y.Broadtail(), "sponson" => y.Sponson(), "bulk" => y.Bulk(), "lifter" => y.Lifter(), "ram" => y.Ram(), "carousel" => y.Carousel(), _ => y.Gunboat() };
    }

    private static Palette Paint(Rng r)
    {
        uint hull = r.Pick(0x6A6C70u, 0x73706Au, 0x5E646Cu, 0x7A7C7Au), accent = r.Pick(0xC4C2BAu, 0xC4C2BAu, 0x8A3A26u, 0xA8813Cu);
        var (glow, window) = r.Pick((new Vector3(1f, .5f, .17f), new Vector3(2.5f, 1.55f, .7f)), (new Vector3(.4f, .7f, 1f), new Vector3(1.25f, 1.9f, 1.8f)), (new Vector3(1f, .5f, .17f), new Vector3(2.3f, 2.0f, 1.45f)));
        return new(new(Palette.Hex(hull), .3f, .5f, TexSet.Plating), new(Palette.Hex(accent), .1f, .6f, TexSet.Plating), new(new(.05f, .051f, .055f), .5f, .5f, TexSet.Plating), glow, window)
        {
            [Surf.Mech] = new(new(.105f, .105f, .11f), .65f, .5f, TexSet.Machinery),
            [Surf.Metal] = new(new(.25f, .245f, .24f), .85f, .45f, TexSet.BareMetal),
        };
    }

    /// <summary>One ship under construction: shared parts bin plus the layouts that arrange it.</summary>
    private sealed partial class Yard(ShipRecipe recipe, Rng rng, Palette paint)
    {
        private ShipModel ship = null!; private MeshBuilder b = null!;

        private static readonly Style Armour = new() { Panel = 24, Plate = 3, Flat = .8f, Bay = .16f, Vent = .16f, Hatch = .08f, PlateHeight = .55f, Gap = .22f, BayDepth = 1.8f, Split = .8f, AltChance = .07f, TintSpread = .19f, Louvre = Surf.Dark };

        private void Start(string name, float tex) { ship = new(recipe, name, paint, tex); b = ship.Mesh; }

        /// <summary>Registers how to lay out rooms, in this ship's own wall colours.</summary>
        private void Rooms(uint wall, uint lower, uint fabric, Vector3 lamp, float shell, float lid, Hull[] hulls, Func<Interiors.Planner, Interiors.InteriorModel> layout)
        {
            var s = ship; paint.WithWalls(wall, lower, fabric);
            s.InteriorPlan = () => { var m = layout(new(s, new Rng(recipe.Seed).Fork("plan"), hulls, shell, lid)); m.LampColor = lamp; return m; };
        }

        private static void DressBand(MeshBuilder b, Hull h, Rng r, Style st, int band) => h.Dress(b, r, st, band, h.Z0, h.Z1);

        /// <summary>An armour slab. Bands in <paramref name="open"/> are left as raw machinery.</summary>
        private Hull Slab(string id, Style st, float[][] stations, int[]? open = null, float crewLow = 1, float crewHigh = 0, float windows = .5f, float winW = 1.3f, float winH = .6f)
        {
            var h = Hull.FromStations(stations); var r = rng.Fork(id); open ??= [];
            if (crewHigh > crewLow)
            {
                int first = ship.Decks.Count; ship.ReserveDecks(h, crewLow, crewHigh, h.Z0 + 3, h.Z1 - 3, 1.5f);
                DressAll(b, h, r, st, h.Z0, h.Z1, open.ToDictionary(k => k, _ => (Style?)null));
                ship.WindowRows(h, r.Fork("w"), MathF.Max(.7f, st.PlateHeight + .55f), h.Z0 + 4, h.Z1 - 4, winW, winH, windows, d => d >= first, winW * 2.2f);
            }
            else DressAll(b, h, r, st, h.Z0, h.Z1, open.ToDictionary(k => k, _ => (Style?)null));
            foreach (int k in open) { ulong s = r.NextU64(); void Side() => h.Guts(b, new Rng(s), k, h.Z0, h.Z1, 9, 2.0f); if (k < 0) Side(); else b.Both(Side); }
            foreach (bool bow in new[] { false, true }) h.Cap(b, bow, Surf.Hull, Surf.Mech, (.05f, .8f), (.10f, .8f), (.13f, -2));
            return h;
        }

        private Hull Core(string id, float cell, float depth, float[][] stations, float lights = .45f)
        {
            var h = Hull.FromStations(stations); var r = rng.Fork(id); ulong s = r.NextU64();
            foreach (int k in new[] { Hull.Top, Hull.Bottom }) h.Guts(b, r, k, h.Z0, h.Z1, cell * 1.5f, depth, 0);
            b.Both(() => { var q = new Rng(s); for (int i = 0; i < h.Points - 1; i++) h.Guts(b, q, i, h.Z0, h.Z1, cell, depth, lights); });
            foreach (bool bow in new[] { false, true })
            {
                h.Cap(b, bow, Surf.Dark, Surf.Mech, (.04f, 0)); var sec = h.Section(bow ? h.Z1 : h.Z0); float hi = sec.Max(p => p.Y), lo = sec.Min(p => p.Y);
                EndDetail(b, r, V(0, (hi + lo) / 2, bow ? h.Z1 : h.Z0), sec.Max(p => p.X) * 1.7f, (hi - lo) * .85f, depth * 1.8f, bow);
            }
            return h;
        }

        /// <summary>Forward antennas and gun barrels poking out of a blunt prow.</summary>
        private void Whiskers(float z, float y, float w, float h, int n, float len)
        {
            var r = rng.Fork("whisk" + z + y);
            for (int i = 0; i < n; i++)
            {
                float x = r.Range(-w, w), yy = y + r.Range(-h, h), l = len * r.Range(.35f, 1), t = r.Range(.18f, .5f);
                b.Cylinder(Surf.Dark, V(x, yy, z - 4), V(x, yy, z + l * .3f), t * 2.4f, 8); b.Cylinder(Surf.Metal, V(x, yy, z), V(x, yy, z + l), t, 6);
            }
        }

        private void Aerials(Hull h, float z0, float z1, int n, float len)
        {
            var r = rng.Fork("aer" + z0);
            for (int i = 0; i < n; i++) { float z = r.Range(z0, z1); var p = h.P(Hull.Top, r.Range(.1f, .9f), z); float l = len * r.Range(.4f, 1); b.Cylinder(Surf.Metal, p, p + V(0, l, 0), .16f, 5); b.Block(Surf.Dark, p, 1.6f, 1.2f, 2.2f, .2f); }
        }

        private enum Drive { Bells, Slots }

        /// <summary>Drive cluster in an open shroud. Grid positions keep big engines low and centred.</summary>
        private void Stern(float z, float y, float w, float h, Drive kind)
        {
            var spots = w > h * 1.5f ? new[] { (-.62f, .1f, 1f), (0f, .1f, 1f), (.62f, .1f, 1f), (-.32f, -.75f, .5f), (.32f, -.75f, .5f) } : [(-.45f, .42f, 1f), (.45f, .42f, 1f), (0f, -.45f, 1f), (-.78f, -.5f, .42f), (.78f, -.5f, .42f)];
            float r = MathF.Min(w * .29f, h * .44f);
            foreach (var (sx, sy, k) in spots)
            {
                float q = r * k; var p = V(sx * w, y + sy * h, z);
                b.At(p, () =>
                {
                    if (kind == Drive.Slots) { ShipParts.SlotThruster(b, q * 2.1f, q * 1.7f, q * 2.0f, 4); return; }
                    // Cylindrical drive can: bands, then a short bell inside a heavy sleeve
                    b.SmoothDegrees = 35;
                    b.Lathe(i => i is 1 or 5 ? Surf.Metal : i == 3 ? Surf.Hull : Surf.Dark, [new(q * .9f, -q * 1.9f), new(q * 1.02f, -q * 1.85f), new(q * 1.02f, -q * 1.35f), new(q * .92f, -q * 1.3f), new(q * .92f, -q * .7f), new(q * 1.05f, -q * .65f), new(q * 1.05f, q * .3f), new(q * .7f, q * .7f)], 26);
                    b.At(V(0, 0, -q * .75f), () => ShipParts.Bell(b, q * .88f, q * 1.15f, 26));
                });
                ship.Socket("engine", p - V(0, 0, q * 2), -Vector3.UnitZ, q);
            }
        }

        private enum Citadel { Drum, Terraces, Tower }

        /// <summary>Command structure standing on deck height y. s is its half width.</summary>
        private void Command(Citadel kind, float x, float y, float z, float s)
        {
            var r = rng.Fork("citadel");
            b.At(V(x, y, z), () =>
            {
                if (kind == Citadel.Drum)
                {
                    b.With(Matrix4x4.CreateRotationX(-MathF.PI / 2), () => // Z of the lathe becomes up
                        b.Lathe(i => i is 1 or 7 ? Surf.Dark : i == 4 ? Surf.Mech : Surf.Hull, [new(s * .8f, -s * .4f), new(s * .82f, s * .12f), new(s * .74f, s * .14f), new(s * .98f, s * .26f), new(s * 1.0f, s * .40f), new(s * .93f, s * .42f), new(s * .93f, s * .50f), new(s * .84f, s * .60f), new(s * .5f, s * .62f), new(s * .46f, s * .70f), new(0, s * .72f)], 32));
                    for (int i = 0; i < 48; i++) { if (i % 8 > 5) continue; float a = MathF.Tau * i / 48; var d = V(MathF.Sin(a), 0, MathF.Cos(a)); b.With(Shapes.Frame(d * s * .995f + V(0, s * .33f, 0), V(0, -1, 0), d, Vector3.Cross(V(0, -1, 0), d)), () => ShipParts.Window(b, s * .075f, s * .035f, .3f)); }
                    b.Both(() => b.Beam(Surf.Hull, V(s * .5f, s * .1f, s * .7f), V(s * .35f, -s * .1f, s * 2.6f), s * .5f, s * .35f, .25f));
                    b.At(V(0, 0, -s * 1.7f), () => { b.Block(Surf.Hull, V(0, -s * .3f, 0), s * 1.1f, s * .62f, s * 1.6f, s * .1f); b.At(V(0, s * .3f, 0), () => Greebles.Patch(b, r, s, s * 1.4f, s * .22f)); });
                    b.At(V(-s * .5f, s * .6f, -s * .3f), () => ShipParts.Mast(b, s * 1.1f));
                    ship.Socket("bridge", V(0, s * .33f, s), Vector3.UnitZ, s); return;
                }
                int tiers = kind == Citadel.Terraces ? 3 : 4;
                for (int i = 0; i < tiers; i++)
                {
                    float k = 1 - i * (kind == Citadel.Terraces ? .2f : .17f), h = s * (kind == Citadel.Terraces ? .34f : .55f), y0 = i * h, back = kind == Citadel.Terraces ? -s * .25f * i : -s * .12f * i, w = s * k;
                    // Slab floor, recessed window belt, overhanging lid
                    b.At(V(0, y0, back), () =>
                    {
                        void Tier(Surf m, float a, float c, float y1, float y2, float kk) { Vector2[] o = [new(-a + a * .3f, c), new(a - a * .3f, c), new(a, c - a * .5f), new(a, -c), new(-a, -c), new(-a, c - a * .5f)]; Loft(m, o, y1, y2, kk); }
                        Tier(Surf.Hull, w, w * 1.25f, -s * .1f, h * .34f, .96f); Tier(Surf.Dark, w * .86f, w * 1.1f, h * .3f, h * .74f, 1); Tier(Surf.Hull, w * .97f, w * 1.22f, h * .7f, h * 1.02f, .9f);
                        int n = Math.Clamp((int)(w * 1.2f / 1.9f), 3, 14);
                        for (int q = 0; q < n; q++) { if (r.Chance(.18f)) continue; float xx = w * 1.15f * ((q + .5f) / n - .5f); b.With(Shapes.Frame(V(xx, h * .52f, w * 1.1f), V(0, -1, 0), V(0, 0, 1), V(-1, 0, 0)), () => ShipParts.Window(b, w * 1.15f / n * .72f, h * .2f, .25f)); }
                        ulong sd = r.NextU64();
                        b.Both(() => { var e = new Rng(sd); int m = Math.Clamp((int)(w * 1.5f / 2.1f), 3, 16); for (int q = 0; q < m; q++) { if (e.Chance(.3f)) continue; float zz = -w * 1.0f + w * 1.55f * (q + .5f) / m; b.With(Shapes.Frame(V(w * .86f, h * .52f, zz), V(0, -1, 0), V(1, 0, 0), V(0, 0, 1)), () => ShipParts.Window(b, w * 1.5f / m * .7f, h * .2f, .25f)); } });
                    });
                }
                float top = tiers * s * (kind == Citadel.Terraces ? .34f : .55f), zb = kind == Citadel.Terraces ? -s * .5f : -s * .36f;
                b.At(V(0, top, zb), () =>
                {
                    Greebles.Patch(b, r, s * .6f, s * .7f, s * .22f);
                    b.At(V(s * .2f, 0, -s * .2f), () => ShipParts.Mast(b, s * 1.3f)); b.At(V(-s * .25f, 0, 0), () => ShipParts.Dish(b, s * .24f));
                    b.Both(() => b.Blade(Surf.Dark, Vector3.UnitY, (V(s * .2f, s * .1f, s * .1f), V(s * .2f, s * .1f, -s * .35f), s * .1f), (V(s * 1.1f, s * .12f, s * .3f), V(s * 1.1f, s * .12f, s * .08f), s * .05f)));
                });
                EndDetail(b, r, V(0, top * .45f, -s * 1.24f), s * 1.4f, top * .7f, s * .16f);
                ship.Socket("bridge", V(0, s * .3f, s * 1.25f), Vector3.UnitZ, s);
            });

            // Plan-view outline (x, z) extruded upward with a slight taper
            void Loft(Surf m, Vector2[] o, float y1, float y2, float k)
            {
                Vector3[] R(float yy, float q) => o.Select(p => V(p.X * q, yy, p.Y * q)).Reverse().ToArray();
                b.LoftRings(m, [R(y1, 1), R(float.Lerp(y1, y2, .75f), 1), R(y2, k)]);
            }
        }

        private void Turrets(Hull h, int band, float s, float size, params float[] zs)
        {
            void Side() { foreach (float z in zs) { b.With(h.FrameAt(band, s, z, .3f), () => { b.Cylinder(Surf.Dark, V(0, -1, 0), V(0, .3f, 0), size * .75f, 18); ShipParts.Turret(b, size, 2, Surf.Hull, .08f); }); ship.Socket("turret", h.P(band, s, z), h.Normal(band, s, z), size); } }
            if (band < 0) Side(); else b.Both(Side);
        }

        /// <summary>Broken diagonal fleet stripe on a flank.</summary>
        private void Chevron(Hull h, int band, float z, float w, float slant, float lift = .62f) => b.Both(() =>
        {
            foreach (var (o, k) in new[] { (0f, 1f), (w * 1.18f, .16f), (w * 1.48f, .16f) })
                h.Paint(b, Surf.Accent, band, lift, new(.02f, z + o), new(.55f, z + o - slant), new(.55f, z + o - slant + w * k), new(.02f, z + o + w * k));
            h.Paint(b, Surf.Accent, band, lift, new(.55f, z - slant), new(.97f, z - slant), new(.97f, z - slant + w * .55f), new(.55f, z - slant + w));
        });

        /// <summary>Hull number on a plate thick enough to bury any windows under it, which then stop counting as windows.</summary>
        private void Number(Hull h, float z, float y, float size)
        {
            string text = $"H-{recipe.Seed % 90 + 10}"; FlankMarking(b, h, text, z, y, size, 1.15f);
            ship.Openings.RemoveAll(o => MathF.Abs(o.Normal.X) > .3f && MathF.Abs(o.Position.Z - z) < text.Length * .4f * size + o.Width && MathF.Abs(o.Position.Y - y) < size * .7f + o.Height);
        }

        private void Pipes(float x, float y, float z0, float z1, float r, int n, float drop) => b.Both(() =>
        {
            for (int i = 0; i < n; i++) { float d = i * r * 2.5f; b.Pipe(i % 3 == 1 ? Surf.Dark : Surf.Metal, [V(x - 5, y - d + drop, z0), V(x, y - d + drop, z0 + 4 + d), V(x + r, y - d, (z0 + z1) / 2), V(x, y - d - drop * .4f, z1 - 4 - d), V(x - 6, y - d - drop * .4f, z1)], r, 8); }
        });

        /// <summary>
        /// Hangs stepped plates off the lower lip of a slab. A broken armour line hides the ruler-straight
        /// edge that gives procedural ships away, and throws interesting shadows on the machinery below.
        /// </summary>
        private void Fringe(Hull h, int band, float z0, float z1, float drop)
        {
            ulong s = rng.Fork("fringe" + z0 + band).NextU64();
            b.Both(() =>
            {
                var r = new Rng(s);
                for (float z = z0; z < z1 - drop * 2;)
                {
                    float l = MathF.Min(r.Range(drop * 2.5f, drop * 9), z1 - z), d = drop * r.Pick(.45f, .8f, 1.25f), th = drop * .28f;
                    if (r.Chance(.8f))
                    {
                        var p = h.P(band, 1, z); var q = h.P(band, 1, z + l); var down = Vector3.Normalize(h.P(band, 1, z + l / 2) - h.P(band, .8f, z + l / 2)); var n = h.Normal(band, .9f, z + l / 2);
                        var f = Vector3.Normalize(q - p); p -= down * drop * .5f; q -= down * drop * .5f; float dd = d + drop * .5f, c = MathF.Min(d, l * .3f);
                        Vector3[] o = [p, q, q + down * (dd - c), q + down * dd - f * c, p + down * dd + f * c, p + down * (dd - c)];
                        var outer = o.Select(v => v + n * (th + .45f)).ToArray(); var inner = o.Select(v => v - n * th).ToArray();
                        b.Tint = r.Range(.82f, 1.12f);
                        // Outline runs bow-wards along the top, so outward winding is top → bow → down.
                        b.Fan(Surf.Hull, outer); b.Fan(Surf.Dark, inner.Reverse().ToArray());
                        for (int i = 0; i < 6; i++) { int j = (i + 1) % 6; b.Quad(Surf.Hull, inner[i], inner[j], outer[j], outer[i]); }
                        b.Tint = 1;
                    }
                    z += l + drop * r.Range(.1f, .7f);
                }
            });
        }

        /// <summary>Row of armoured round hatches.</summary>
        private void Roundels(Hull h, int band, float z, int n, float r) => b.Both(() =>
        {
            for (int i = 0; i < n; i++)
                b.With(h.FrameAt(band, .3f, z + i * r * 2.3f, .5f), () => b.With(Matrix4x4.CreateRotationX(-MathF.PI / 2), () =>
                {
                    b.Lathe(q => q is 2 or 3 ? Surf.Dark : Surf.Hull, [new(r, 0), new(r * .94f, r * .14f), new(r * .78f, r * .14f), new(r * .74f, r * .04f), new(r * .56f, r * .04f), new(r * .5f, r * .12f), new(0, r * .14f)], 24);
                    for (int k = 0; k < 4; k++) b.With(Matrix4x4.CreateRotationZ(MathF.Tau * (k + .5f) / 4), () => b.Beam(Surf.Hull, V(0, r * .66f, 0), V(0, r * .66f, r * .15f), r * .22f, r * .34f, 0));
                }));
        });

        // ------------------------------------------------------------------ warships

        /// <summary>A domed, tiled battering head on a thin neck, with an armour arch and outrigger drives behind.</summary>
        public ShipModel Ram()
        {
            Start("Knock Knock", 24);
            float w = rng.Range(.92f, 1.12f), len = rng.Range(125, 160), nose = 40 + len, neck = rng.Range(-105, -80), archZ = rng.Range(-46, -22), or = rng.Range(46, 56);
            var tiles = Armour with { Panel = 9, Split = .95f, TintSpread = .34f, AltChance = .14f, PlateHeight = .28f, Gap = .12f, Bay = .05f, Vent = .05f, Hatch = .05f, BayDepth = 1.2f };
            float[] S(float z, float k, float dy = 0) => [z, 13 * k * w, 31 * k + dy, 30 * k * w, 24 * k + dy, 41 * k * w, 5 * k + dy, 38 * k * w, -11 * k + dy, 22 * k * w, -22 * k + dy, 7 * k, -25 * k + dy];
            var head = Slab("head", tiles, [S(40, .93f), S(46, 1), S(40 + len * .55f, .98f), S(40 + len * .76f, .85f, -1), S(40 + len * .91f, .63f, -3), S(nose, .36f, -5)], null, -18, 28, .3f);
            // Brow slits wrapping the nose
            for (int i = 0; i < 3; i++)
            {
                float z = nose - 9 - i * 1.5f, y = -1 - i * 5.2f, x = 19 * w + i * 1.5f;
                b.Beam(Surf.Hull, V(0, y, z), V(0, y, z + 13 - i * 1.6f), x * 2, 2.6f, .35f); b.Beam(Surf.Dark, V(0, y - 2.3f, z), V(0, y - 2.3f, z + 10.5f - i * 1.6f), x * 1.9f, 2.2f, .2f);
                for (int q = -6; q <= 6; q++) if (rng.Chance(.75f)) b.Block(Surf.Window, V(q * x * .14f, y - 2.6f, z + 10.5f - i * 1.6f), 1.3f, .55f, .3f);
            }
            // Loose collars behind the head, each a different size
            Core("throat", 9, 2.2f, [[neck, 13, 13, 17, 10, 18, -8, 12, -13], [-10, 14, 15, 19, 11, 20, -9, 13, -15], [44, 20, 22, 28, 15, 30, -8, 18, -17]], .3f);
            float cz = 36; foreach (float k in new[] { .97f, .84f, .74f }) { float l = rng.Range(11, 17); Slab("ring" + k, tiles, [S(cz - l, k * .95f), S(cz - l + 2, k), S(cz - 2, k), S(cz, k * .95f)]); cz -= l + rng.Range(3, 5); }
            Pipes(24, 4, neck + 10, cz + 10, 1.3f, 4, 2);
            // The arch: faceted armour straddling the neck
            b.At(V(0, -3, archZ), () => { b.ArcBand(Surf.Hull, or, 9, 25, -128, 128, 6); b.ArcBand(Surf.Dark, or - 5.5f, 3, 19, -124, 124, 6); b.ArcBand(Surf.Accent, or + 4.6f, 1.2f, 3, -106, 106, 5); });
            b.Both(() => { foreach (float a in new[] { .6f, 1.9f }) { var d = V(MathF.Sin(a), MathF.Cos(a), 0); b.Beam(Surf.Dark, d * 12 + V(0, -3, archZ - 5), d * (or - 5) + V(0, -3, archZ - 5), 5, 7, .2f); b.Beam(Surf.Metal, d * 12 + V(0, -3, archZ + 7), d * (or - 5) + V(0, -3, archZ + 7), 1.6f, 1.6f); } });
            // Drive block and outriggers in a loose cross
            Slab("block", Armour, [[neck - 58, 14, 18, 22, 13, 24, -10, 15, -17], [neck - 50, 17, 23, 26, 17, 28, -12, 18, -21], [neck - 6, 17, 23, 26, 17, 28, -12, 18, -21], [neck + 4, 13, 17, 21, 12, 23, -10, 14, -16]], [1]);
            ulong ps = rng.Fork("out").NextU64(); float px = rng.Range(44, 54), up = rng.Range(22, 32);
            b.Both(() => { foreach (float s in new[] { 1f, -1f }) {
                b.Blade(Surf.Hull, Vector3.Normalize(V(-up * s, px, 0)), (V(18, 9 * s, neck - 4), V(18, 9 * s, neck - 44), 7), (V(px - 6, up * s, neck - 26), V(px - 6, up * s, neck - 62), 4.5f));
                b.At(V(px, up * s, neck - 46), () =>
                {
                    var p = Hull.FromStations([-34, 6, 8, 9.5f, 5, 10, -5, 6, -8], [-26, 7.5f, 11, 12, 7, 12.5f, -7, 7.5f, -11], [6, 7.5f, 11, 12, 7, 12.5f, -7, 7.5f, -11], [26, 4, 5, 7, 3, 7.5f, -3, 4, -5]);
                    DressAll(b, p, new Rng(ps), tiles, p.Z0, p.Z1); p.Cap(b, false, Surf.Dark, Surf.Mech, (.08f, .6f)); p.Cap(b, true, Surf.Hull, Surf.Mech, (.1f, .8f), (.18f, -1.5f));
                    b.At(V(0, 0, -33), () => ShipParts.SlotThruster(b, 15, 13, 13, 4)); ship.Socket("engine", V(0, 0, -46), -Vector3.UnitZ, 7);
                });
            } });
            Command(rng.Pick(Citadel.Drum, Citadel.Terraces), 0, 30, 62, rng.Range(10, 13)); Turrets(head, 0, .35f, 6, 84, 104); Turrets(head, 3, .5f, 5, 70, 96); Aerials(head, 50, 40 + len * .5f, 5, 13);
            Stern(neck - 58, 1, 23, 17, rng.Pick(Drive.Slots, Drive.Bells)); Number(head, 74, 14, 6); ship.NavLights(V(px + 13, up, neck - 50), 1.2f);
            return ship;
        }


        /// <summary>One mass: pitched roof plates riding on an endless wall of machinery.</summary>
        public ShipModel Monolith()
        {
            Start("Weight of Evidence", 30);
            float bow = rng.Range(185, 225), w = rng.Range(.92f, 1.12f), cz = rng.Range(-95, -40);
            var core = Core("core", 11, 2.4f, [[-205, 18, 24, 24 * w, 15, 25 * w, -12, 17, -24], [-60, 20, 24, 27 * w, 15, 28 * w, -14, 19, -26], [bow - 30, 18, 22, 24 * w, 13, 25 * w, -10, 16, -20], [bow - 6, 14, 18, 19 * w, 10, 20 * w, -8, 12, -15]]);
            // Roof, in overlapping lengths of unequal height
            var cuts = new[] { -210f, -112 + rng.Range(-12, 12), rng.Range(-8, 22), rng.Range(100, 124), bow };
            Hull front = null!, second = null!; float[] lift = [3, rng.Range(-2, 1), 2, rng.Range(-3, -1)];
            for (int i = 0; i < 4; i++)
            {
                float a = cuts[i] + (i == 0 ? 0 : 2.5f), e = cuts[i + 1] - 2.5f, l = lift[i], ww = w * (i == 3 ? .92f : i == 0 ? 1.05f : 1), nose = i == 3 ? 9 : 2.5f;
                front = Slab("roof" + i, Armour, [[a, 5, 38 + l, 24 * ww, 30 + l, 32 * ww, 12 + l, 26 * ww, 10], [a + 4, 5.5f, 41 + l, 25 * ww, 32 + l, 34 * ww, 11 + l, 27 * ww, 8], [e - nose, 5.5f, 41 + l, 25 * ww, 32 + l, 34 * ww, 11 + l, 27 * ww, 8], [e, 4, 38 + l - nose * .3f, 23 * ww, 29 + l - nose * .3f, 31 * ww, 13 + l, 25 * ww, 11]], null, 12, 38, .35f);
                if (i == 1) second = front;
                Fringe(front, 1, a + 6, e - 12, 4.5f); if (i == 3) Roundels(front, 1, a + 16, 3, 5.2f);
                if (i == 1) Chevron(front, 1, (a + e) / 2 + 10, 16, 14);
            }
            // Emblem plate on the prow shoulder
            b.Both(() => { float z = bow - 34; front.Paint(b, Surf.Accent, 1, .7f, new(.25f, z), new(.5f, z - 9), new(.62f, z), new(.5f, z + 9)); front.Paint(b, Surf.Dark, 1, .74f, new(.38f, z), new(.5f, z - 4), new(.55f, z), new(.5f, z + 4)); });
            // Flank galleries, longer on some ships
            float g0 = rng.Range(-100, -60), g1 = rng.Range(105, 140);
            ulong gs = rng.Fork("gal").NextU64();
            b.Both(() => b.At(V(33 * w, -5, 0), () =>
            {
                var g = Hull.FromStations([g0, 3, 5, 6, 3, 7, -3, 4, -6], [g0 + 8, 5, 7, 9, 4, 10, -4, 6, -8], [g1 - 12, 5, 7, 9, 4, 10, -4, 6, -8], [g1, 3, 4, 6, 2, 6.5f, -3, 4, -6]);
                DressAll(b, g, new Rng(gs), Armour with { Panel = 17, Bay = .5f, Vent = .3f }, g0, g1); g.Cap(b, false, Surf.Dark, Surf.Mech, (.1f, .5f)); g.Cap(b, true, Surf.Hull, Surf.Mech, (.1f, .8f), (.16f, -2));
                for (int i = 0; i < 5; i++) { float z = float.Lerp(g0 + 16, g1 - 16, i / 4f); b.With(g.FrameAt(1, .4f, z, .4f), () => { b.Block(Surf.Dark, V(0, 0, 0), 4.5f, 1.6f, 8, .4f); foreach (float q in new[] { -2f, 0, 2 }) b.Block(Surf.Window, V(0, 1.5f, q), 1.4f, .25f, .9f); }); b.Beam(Surf.Dark, V(-12, 0, z), V(-4, 0, z), 3, 5); }
            }));
            // Two-part keel: long aft, stubby jaw forward
            Slab("keel", Armour with { Bay = .3f }, [[-190, 20, -20, 24, -24, 20, -38, 9, -44], [-175, 21, -20, 26, -24, 22, -42, 10, -49], [30, 20, -20, 24, -24, 20, -40, 9, -46], [62, 16, -20, 19, -23, 14, -30, 6, -33]], [0], -40, -24, .3f);
            Slab("jaw", Armour with { Bay = .3f }, [[78, 14, -18, 18, -21, 15, -33, 7, -37], [bow - 34, 14, -17, 18, -20, 15, -34, 7, -38], [bow - 12, 11, -15, 14, -18, 11, -28, 5, -31]], [0]);
            Pipes(31 * w, 4, cz - 30, cz + 8, 1.5f, 5, 4);
            cz = Math.Clamp(cz, cuts[1] + 33, cuts[2] - 55); // room for a reactor hall behind the citadel and a hangar ahead of it
            var kind = rng.Pick(Citadel.Drum, Citadel.Terraces); bool drum = kind == Citadel.Drum; float cx = drum ? 0 : rng.Pick(0, 2), cs = rng.Range(15, 19);
            // Seat the citadel so its bridge floor falls on the same 3.2 m grid as the slab's window rows
            float up = drum ? cs * .33f : cs * .34f * 1.52f; const float grid = ShipModel.DeckPitch;
            float cy = 12 + grid * MathF.Floor((42.4f + lift[1] + up - 1.5f - 12) / grid) + 1.5f - up; Command(kind, cx, cy, cz, cs);
            // Bridge front, its right-hand wall and the citadel's face: the drum is round, the terraces have cut corners
            var (inner, right, face) = drum ? (cz + MathF.Sqrt(cs * cs * .774f - 49), 7f, cz + cs) : (cz + cs * .63f - 2.2f, cx + cs * .55f - .4f, cz + cs * .63f);
            Rooms(0x747C84, 0x343B44, 0x2E3A48, V(.82f, .92f, 1), 2.1f, 1.9f, [core, second], p =>
            {
                var m = p.Warship(cuts[1] + 2.5f, cuts[2] - 2.5f, cz - 5, cy + up, inner, right, face, cy, 31.5f + lift[1]);
                m.Craft = Find("halvorn").Build(ShipClass.Fighter, recipe.Seed).Mesh; return m;
            });
            Whiskers(bow - 4, 0, 14, 13, 14, 26); Aerials(front, bow - 80, bow - 14, 5, 12); b.Both(() => { foreach (float z in new[] { -150f, -90, -20, 40 }) b.Cylinder(Surf.Metal, V(9, -46, z), V(9, -46 - rng.Range(8, 9), z), .22f, 5); });
            b.At(V(0, 43, 0), () => { foreach (float z in new[] { 45f, 75f }) { b.At(V(0, -1.6f, z), () => ShipParts.Turret(b, 8.5f, 2, Surf.Hull)); ship.Socket("turret", V(0, 2, z), Vector3.UnitZ, 8.5f); } });
            Stern(-206, 3, 33, 29, rng.Pick(Drive.Bells, Drive.Slots));
            Number(front, bow - 62, 24 + lift[3], 5); ship.NavLights(V(36 * w, 14, -100), 1.6f);
            return ship;
        }

        /// <summary>Two stacked hulls, the upper cut short, with lit terraces sheltering in the gap.</summary>
        public ShipModel Overbite()
        {
            Start("Second Opinion", 30);
            float bow = rng.Range(205, 250), over = rng.Range(38, 82), pod = rng.Range(42, 50);
            var low = Slab("low", Armour, [[-150, 20, 5, 25, 1, 25, -16, 14, -30], [-60, 20, 5, 25, 1, 25, -18, 14, -34], [bow - 80, 18, 4, 23, 0, 23, -19, 12, -37], [bow - 26, 16, 2, 21, -3, 21, -18, 8, -40], [bow, 13, -1, 17, -6, 17, -13, 9, -17]], null, -28, 3, .45f);
            var up = Slab("up", Armour, [[-205, 11, 44, 20, 37, 22, 20, 16, 15], [-180, 14, 52, 26, 43, 29, 18, 21, 12], [-70, 14, 52, 26, 43, 28, 18, 20, 13], [-52, 13, 44, 23, 38, 26, 18, 19, 14], [over - 34, 12, 41, 21, 35, 24, 17, 17, 14], [over, 8, 22, 13, 20, 15, 16, 11, 14.5f]], null, 17, 48, .4f);
            Core("mid", 9, 2, [[-175, 16, 16, 19, 14, 19, 2, 17, 0], [over - 40, 14, 16, 17, 14, 17, 2, 15, 0], [over - 6, 10, 14, 12, 12, 12, 3, 10, 1]], .8f);
            Fringe(up, 1, -195, over - 44, 4); Fringe(low, 1, -40, bow - 90, 3.5f);
            // Raised armour collar where the hulls join
            Slab("collar", Armour with { Panel = 13 }, [[-78, 15, 54, 28, 45, 31, 14, 26, -10], [-72, 16, 56, 30, 46, 33, 14, 28, -14], [-50, 16, 56, 30, 46, 33, 14, 28, -14], [-44, 14, 53, 27, 43, 30, 14, 25, -10]]);
            Command(Citadel.Terraces, 0, 4.6f, over + 6, 13);
            // Open landing well on the forward deck
            float wz = rng.Range(over + 40, bow - 70);
            b.At(V(0, 4.5f, wz), () => { b.Block(Surf.Dark, V(0, -.8f, 0), 17, 1.5f, 27, .3f); b.Block(Surf.Mech, V(0, .72f, 0), 14, .1f, 24); for (int i = 0; i < 8; i++) b.Block(Surf.Metal, V(0, .8f, -10.5f + i * 3), 13, .5f, 1.1f, .1f); b.Both(() => { for (int i = 0; i < 6; i++) b.Block(Surf.LightWhite, V(7.8f, .7f, -11 + i * 4.4f), .4f, .35f, .9f); }); ship.Socket("landing", V(0, 1, 0), Vector3.UnitY, 14); });
            // Split bow with its own little bridge
            b.Both(() => b.Blade(Surf.Hull, Vector3.UnitX, (V(14.5f, 0, bow + 9), V(14.5f, 0, bow - 34), 5), (V(15.5f, -17, bow + 3), V(15.5f, -17, bow - 30), 3.4f)));
            b.At(V(0, -8, bow - 2), () => { Greebles.Patch(b, rng.Fork("bw"), 20, 6, 5); for (int i = -5; i <= 5; i++) b.With(Shapes.Frame(V(i * 1.9f, 3.4f, 3.2f), V(0, -1, 0), V(0, 0, 1), V(-1, 0, 0)), () => ShipParts.Window(b, 1.4f, .9f, .3f)); b.Block(Surf.Hull, V(0, 1.6f, -2), 22, 3.6f, 10, .6f); });
            Whiskers(bow - 1, -11, 10, 4, 6, 16);
            // Heavy side pods with hollow mouths
            ulong ps = rng.Fork("pod").NextU64(); float pl = rng.Range(-52, -30), py = rng.Range(-12, -2);
            b.Both(() =>
            {
                b.Blade(Surf.Hull, Vector3.UnitY, (V(20, py + 4, pl - 24), V(20, py + 4, -150), 15), (V(pod - 7, py, pl - 30), V(pod - 7, py, -146), 12));
                b.At(V(pod, py, 0), () =>
                {
                    var p = Hull.FromStations([-198, 7, 11, 12, 7, 13, -8, 8, -13], [-176, 9, 16, 16, 10, 17, -9, 10, -17], [pl - 40, 9, 16, 16, 10, 17, -9, 10, -17], [pl - 12, 8, 11, 14, 7, 15, -8, 9, -14], [pl, 6, 6, 11, 4, 12, -8, 8, -13]);
                    DressAll(b, p, new Rng(ps), Armour with { Panel = 20 }, p.Z0, p.Z1); p.Cap(b, false, Surf.Dark, Surf.Mech, (.06f, .8f), (.12f, -2)); p.Cap(b, true, Surf.Hull, Surf.Dark, (.10f, 1.2f), (.18f, 0), (.24f, -14));
                    b.At(V(0, -4, pl - 9), () => { for (int i = 0; i < 4; i++) b.Block(Surf.Window, V(5.5f, -4 + i * 2, 2), .5f, .4f, 1.4f); });
                    b.Beam(Surf.Dark, V(0, -14, pl - 20), V(0, -11, pl + 24), 7, 5, .3f); b.Beam(Surf.Hull, V(0, -13, pl - 14), V(0, -10, pl + 17), 9, 4.4f, .3f);
                    b.At(V(0, 0, -197), () => ShipParts.SlotThruster(b, 19, 17, 18, 5)); ship.Socket("engine", V(0, 0, -215), -Vector3.UnitZ, 9);
                });
            });
            Pipes(24, 33, -44, over - 40, 1.1f, 3, 1);
            // Long rail on the upper deck, mounted off-centre
            float rx = rng.Pick(-1, 1) * 6; b.At(V(rx, 41.5f, over - 72), () => { b.Block(Surf.Hull, V(0, -1, 0), 8, 5, 26, 1); b.Beam(Surf.Dark, V(0, 3.5f, 8), V(0, 3.5f, 74), 2, 2.6f, .2f); b.Beam(Surf.Metal, V(0, 5.2f, 4), V(0, 4.6f, 60), 1, 1); ship.Socket("weapon", V(0, 3.5f, 74), Vector3.UnitZ, 2); });
            Turrets(low, Hull.Top, .5f, 7, bow - 46); Turrets(low, 1, .25f, 4.5f, 60, 95); Aerials(up, -170, -90, 6, 20);
            b.At(V(0, 56, -62), () => { b.Both(() => b.Blade(Surf.Dark, Vector3.UnitY, (V(3, 3, 5), V(3, 3, -9), 2.4f), (V(24, 5, 14), V(24, 5, 6), .9f))); b.Block(Surf.Hull, V(0, -1, 0), 12, 6, 18, 1.6f); b.At(V(2, 5, 0), () => ShipParts.Mast(b, 22)); });
            Stern(-203, 30, 17, 13, Drive.Slots); Chevron(low, 1, bow - 60, 9, 8); Number(low, bow - 96, -7, 5); ship.NavLights(V(pod + 17.6f, py, -110), 1.6f);
            return ship;
        }

        /// <summary>Everything heavy at the back: a sloped, ribbed fortress pushing a long low bow.</summary>
        public ShipModel Broadtail()
        {
            Start("Do Not Resuscitate", 28);
            float bow = rng.Range(195, 235), tail = rng.Range(44, 56), waist = rng.Range(-34, -14); int ribs = rng.Int(5, 7);
            var fore = Slab("fore", Armour, [[waist - 20, 15, 24, 27, 19, 31, -4, 25, -8], [60, 13, 20, 24, 15, 28, -5, 22, -9], [bow - 50, 9, 12, 18, 8, 22, -7, 17, -10], [bow, 6, 3, 11, 1, 14, -8, 10, -10]], null, -6, 21, .4f);
            Core("under", 10, 2.4f, [[-180, 26, -6, 28, -9, 24, -25, 12, -31], [20, 22, -8, 24, -10, 19, -25, 9, -30], [bow - 22, 12, -9, 14, -11, 10, -19, 5, -21]]);
            Slab("lip", Armour with { Panel = 20 }, [[20, 21, -20, 24, -22, 18, -33, 8, -36], [bow - 60, 15, -17, 18, -19, 13, -28, 6, -31], [bow - 4, 9, -14, 11, -16, 8, -20, 4, -22]]);
            var rear = Hull.FromStations([-200, 16, 36, tail - 16, 29, tail - 2, -10, tail - 10, -14], [-184, 19, 42, tail - 13, 34, tail + 3, -13, tail - 7, -18], [waist - 12, 19, 42, tail - 13, 34, tail + 3, -13, tail - 7, -18], [waist, 16, 38, tail - 16, 30, tail - 1, -10, tail - 10, -14]);
            ship.ReserveDecks(rear, -9, 40, -196, waist - 4, 2); var rr = rng.Fork("rear"); DressAll(b, rear, rr, Armour, rear.Z0, rear.Z1, new() { [1] = null });
            // Ribbed flanks: tall recessed launch bays between plain armour
            ulong rs = rr.NextU64();
            b.Both(() =>
            {
                var r = new Rng(rs); float z0 = -184, z1 = waist - 12, pitch = (z1 - z0) / ribs;
                foreach (var c in new[] { rear.Area(1, -200, z0), rear.Area(1, z1, waist) }) Dressing.Plate(b, c, Armour, Surf.Hull);
                for (int i = 0; i < ribs; i++)
                {
                    var col = rear.Area(1, z0 + i * pitch, z0 + (i + 1) * pitch).SplitS(.12f, .82f).ToArray();
                    b.Tint = r.Range(.88f, 1.1f); Dressing.Plate(b, col[0], Armour, i % 3 == 1 ? Surf.Accent : Surf.Hull); Dressing.Plate(b, col[2], Armour, Surf.Hull); b.Tint = 1; rear.Occupy(col[1]);
                    var inner = col[1].Step(b, Surf.Hull, pitch * .13f, 1.3f).Step(b, Surf.Dark, pitch * .05f, 0).Step(b, Surf.Dark, pitch * .06f, -3.6f); inner.Fill(b, Surf.Mech);
                    float iw = inner.MinWidth, il = inner.Length; b.With(inner.Frame(.36f, .5f), () => { Greebles.Patch(b, r, iw * .66f, il * .95f, 2.2f, .9f, 4); for (int q = 0; q < 4; q++) b.Block(Surf.Window, V((q / 3f - .5f) * iw * .5f, 2.2f, r.Range(-.3f, .3f) * il), .6f, .2f, 1.2f); });
                    b.With(inner.Frame(.82f, .5f), () => b.Block(Surf.Hull, V(0, 0, 0), iw * .32f, 2.4f, il * .9f, .8f));
                    ship.Socket("launch_bay", inner.Point(inner.Sm, inner.Zm, 2), inner.Hull.Normal(1, .5f, inner.Zm), il);
                }
            });
            rear.Cap(b, false, Surf.Hull, Surf.Mech, (.05f, 1), (.12f, -4)); rear.Cap(b, true, Surf.Hull, Surf.Mech, (.05f, 1), (.1f, -2)); EndDetail(b, rng.Fork("rf"), V(0, 29, waist - 1), tail * 1.1f, 14, 3.2f, true);
            Slab("collar", Armour with { Panel = 16 }, [[waist - 16, 21, 45, tail - 11, 36, tail + 5, -15, tail - 6, -20], [waist - 13, 21, 46, tail - 10, 37, tail + 6.5f, -16, tail - 5, -21], [waist - 7, 21, 46, tail - 10, 37, tail + 6.5f, -16, tail - 5, -21], [waist - 4, 20, 44, tail - 12, 35, tail + 4, -15, tail - 7, -20]]);
            Fringe(fore, 1, waist + 6, bow - 62, 4.5f); Roundels(fore, 0, bow - 74, 2, 4);
            // Armoured skirts and swept stern blades
            b.Both(() =>
            {
                foreach (var (z, d) in new[] { (waist - 14, 34f), (-140f, 30f) })
                {
                    var n = Vector3.Normalize(V(1, .22f, 0)); b.Blade(Surf.Hull, n, (V(tail - 1, -8, z), V(tail - 1, -8, z - 44), 5), (V(tail - 7, -8 - d, z - 14), V(tail - 7, -8 - d, z - 34), 2.6f));
                    b.Beam(Surf.Accent, V(tail + 1.2f, -14, z - 14), V(tail - 2.8f, -14 - d * .55f, z - 19), 2, .9f); b.Beam(Surf.Dark, V(tail + 1.2f, -14, z - 29), V(tail - 2.8f, -14 - d * .55f, z - 29), 2, .9f);
                }
                foreach (var (y, l) in new[] { (22f, 62f), (6f, 76f), (-11f, 48f) }) { float x = tail - 1 - y * .22f; b.Blade(Surf.Hull, Vector3.UnitX, (V(x, y + 5, -160), V(x, y + 5, -196 - l), 4.5f), (V(x + .5f, y - 5, -160), V(x + .5f, y - 5, -196 - l * .45f), 4.5f)); b.Beam(Surf.Dark, V(x + 2.4f, y, -170), V(x + 2.4f, y, -200), 1.4f, 3); b.Beam(Surf.Accent, V(x + 2.4f, y + 2.6f, -204), V(x + 2.4f, y + 2.6f, -214), .6f, .8f); }
            });
            // Tiled top deck with guns
            b.At(V(0, 42.5f, 0), () => { var r = rng.Fork("tiles"); for (int i = 0; i < 9; i++) foreach (float x in new[] { -11.5f, 0, 11.5f }) { float z = -178 + i * (waist + 160) / 8.5f; b.At(V(x, 0, z), () => { if (x == 0) { Greebles.Patch(b, r, 9, 11, 2.2f, .8f, 3); return; } b.Block(Surf.Hull, Vector3.Zero, 9.5f, 1.4f, 11, .5f); b.Block(Surf.Dark, V(0, 1.3f, 0), 6.5f, .4f, 8, .1f); if (r.Chance(.6f)) b.Block(Surf.Metal, V(0, 1.6f, 0), 4, .7f, 5, .3f); if (r.Chance(.5f)) b.Block(Surf.LightRed, V(3.8f, 1.4f, 4.3f), .4f, .3f, .4f); }); } });
            foreach (float x in new[] { -13f, 13f }) { b.At(V(x, 45, waist - 8), () => ShipParts.Turret(b, 10, 2, Surf.Hull)); ship.Socket("turret", V(x, 48, waist - 8), Vector3.UnitZ, 10); }
            Turrets(fore, Hull.Top, .5f, 7.5f, 14, 44); Turrets(fore, 0, .5f, 4, 80, 105, 130); Command(rng.Pick(Citadel.Tower, Citadel.Drum), rng.Pick(-1, 1) * 4, 43.5f, -120, rng.Range(10, 13));
            b.At(V(0, 0, 0), () => { for (int i = 0; i < 6; i++) { float z = 70 + i * 13; var p = fore.P(Hull.Top, .5f, z); b.At(p, () => Greebles.Patch(b, rng.Fork("fd" + i), 9, 10, 2, .8f, 4)); } });
            Chevron(fore, 1, rng.Range(70, 110), 20, 16); Whiskers(bow - 2, -8, 9, 7, 12, 30); Stern(-198, 12, tail * .62f, 19, rng.Pick(Drive.Slots, Drive.Bells));
            Number(fore, 22, 4, 6); ship.NavLights(V(tail + 7, -12, waist - 10), 1.6f);
            return ship;
        }

        /// <summary>Two long armoured arms flank a sunken spine that carries the guns and the bridge.</summary>
        public ShipModel Sponson()
        {
            Start("Reasonable Force", 28);
            float reach = rng.Range(170, 215), sx = rng.Range(40, 50), spine = rng.Range(85, 125), tilt = rng.Range(.12f, .24f);
            var mid = Slab("spine", Armour with { Bay = .5f }, [[-165, 17, 14, 23, 10, 24, -8, 15, -18], [-40, 18, 14, 24, 10, 25, -8, 16, -19], [spine - 30, 14, 9, 19, 6, 20, -8, 12, -16], [spine, 9, 5, 13, 3, 14, -6, 8, -11]], [1], -16, 11);
            Core("bridging", 10, 2.2f, [[-160, sx - 6, 3, sx - 4, 1, sx - 4, -9, sx - 8, -12], [-20, sx - 6, 3, sx - 4, 1, sx - 4, -9, sx - 8, -12], [30, 20, 1, 21, 0, 21, -7, 17, -9]], .2f);
            ulong ss = rng.Fork("arm").NextU64(); float c1 = rng.Range(-86, -64), c2 = rng.Range(12, 44);
            b.Both(() => b.With(Matrix4x4.CreateRotationZ(-tilt) * Matrix4x4.CreateTranslation(sx, 0, 0), () =>
            {
                float[] z = [-185, c1, c2, reach]; var r = new Rng(ss);
                for (int i = 0; i < 3; i++)
                {
                    float a = z[i] + 1.2f, e = z[i + 1] - 1.2f; float K(float q) => float.Lerp(1.05f, .52f, Math.Clamp((q - c1) / (reach - c1), 0, 1)); float ka = i == 0 ? .72f : K(a), ke = K(e);
                    float[] S(float q, float k, float s) => [q, 6 * k * s, 15 * k * s, 20 * k * s, 8 * k * s, 23 * k * s, -4 * k, 17 * k * s, -12 * k * s];
                    var arm = Hull.FromStations(S(a, ka, .93f), S(a + 3, ka, 1), S(e - 3, ke, 1), S(e, ke, i == 2 ? .8f : .93f));
                    DressAll(b, arm, r, Armour with { Panel = 26, Split = .5f }, a, e, new() { [0] = Armour with { Panel = 30, Split = .9f, AltChance = .3f } });
                    arm.Cap(b, false, Surf.Dark, Surf.Mech, (.08f, .4f)); arm.Cap(b, true, Surf.Hull, i == 2 ? Surf.Dark : Surf.Mech, (.08f, i == 2 ? 1.6f : .4f), (.16f, i == 2 ? 0 : -1));
                    if (i == 2) foreach (float y in new[] { -3f, 2.5f }) { b.Block(Surf.LightWhite, V(0, y * .5f, e + 1.4f), 1.6f, 1.2f, .5f); ship.Socket("light", V(0, y, e + 2), Vector3.UnitZ, 1); }
                    int n = i == 0 ? 2 : 3; for (int q = 0; q < n; q++) { float zz = float.Lerp(a + 14, e - 16, (q + .5f) / n); b.With(Matrix4x4.CreateRotationZ(tilt) * Matrix4x4.CreateTranslation(arm.P(Hull.Top, .5f, zz)), () => { b.Block(Surf.Dark, V(0, -1.5f, 0), 6, 2.4f, 7, .5f); b.At(V(0, .8f, 0), () => ShipParts.Turret(b, 5.2f, 2, Surf.Hull)); }); ship.Socket("turret", arm.P(Hull.Top, .5f, zz), Vector3.UnitY, 5.2f); }
                    if (i == 1) for (int q = 0; q < 9; q++) { float zz = float.Lerp(a + 10, e - 10, q / 8f); b.With(arm.FrameAt(0, .52f, zz, .4f), () => { b.Block(Surf.Metal, Vector3.Zero, 6.5f, 2.6f, (e - a - 20) / 9 * .8f, .5f); b.Block(Surf.Dark, V(0, 2.5f, 0), 4.6f, .4f, (e - a - 20) / 9 * .55f, .1f); }); ship.Socket("missile", arm.P(0, .52f, zz), arm.Normal(0, .52f, zz), 3); }
                    foreach (var (s, zz) in Enumerable.Range(0, 7).Select(q => (.3f, float.Lerp(a + 8, e - 8, q / 6f)))) if (r.Chance(.7f)) b.With(arm.FrameAt(1, s, zz, .4f), () => { for (int q = 0; q < 4; q++) b.Block(Surf.Window, V(0, .3f, q * 2.4f - 3.6f), .55f, .2f, 1.3f); });
                }
                // Drive cans hang off the arm roots
                b.At(V(0, 1, -186), () => { float q = 8.5f; b.SmoothDegrees = 35; b.Lathe(i => i is 1 or 4 ? Surf.Metal : Surf.Dark, [new(q * .9f, -q * 2), new(q * 1.02f, -q * 1.95f), new(q * 1.02f, -q * 1.4f), new(q * .9f, -q * 1.35f), new(q * .9f, -q * .5f), new(q * 1.06f, -q * .45f), new(q * 1.06f, 2)], 28); b.At(V(0, 0, -q * .9f), () => ShipParts.Bell(b, q * .86f, q * 1.1f)); ship.Socket("engine", V(0, 0, -q * 2), -Vector3.UnitZ, q); });
            }));
            Command(rng.Pick(Citadel.Terraces, Citadel.Tower), 0, 14, rng.Range(-62, -34), rng.Range(13, 16));
            // The big gun lies along the spine
            b.At(V(0, 12, spine - 62), () => { b.Block(Surf.Hull, V(0, -3, -16), 15, 8, 26, 2.2f); b.At(V(0, 5, -16), () => Greebles.Patch(b, rng.Fork("gun"), 11, 20, 2.5f)); b.Beam(Surf.Dark, V(0, 1, -4), V(0, 0, 30), 7, 6, .3f); b.Cylinder(Surf.Metal, V(0, 0, 26), V(0, -1.5f, 88), 1.7f, 16); b.Cylinder(Surf.Dark, V(0, -1.4f, 78), V(0, -1.6f, 92), 2.6f, 16); foreach (float z in new[] { 38f, 48, 58 }) b.At(V(0, -.3f, z), () => b.ArcBand(Surf.Dark, 2.2f, 1.2f, 2.4f, 0, 360, 14)); ship.Socket("spinal_weapon", V(0, -1.6f, 92), Vector3.UnitZ, 2.6f); });
            b.Both(() => { foreach (float x in new[] { 10f, 14f }) b.Cylinder(Surf.Metal, V(x, 16, -150), V(x, 15.5f, -70), 1.3f, 10); });
            b.At(V(rng.Pick(-1, 1) * 9, 15, -100), () => { b.Tank(Surf.Accent, V(0, -4, 0), V(0, 5.5f, 0), 6, 24); });
            Slab("keel", Armour, [[-140, 13, -16, 16, -19, 12, -30, 5, -33], [-20, 13, -16, 16, -19, 12, -30, 5, -33], [20, 9, -14, 11, -16, 8, -21, 3, -23]]);
            Whiskers(spine - 2, 0, 7, 5, 8, 20); Stern(-164, 0, 20, 12, Drive.Bells); Number(mid, spine - 36, 1, 4); ship.NavLights(V(sx + 24, -9, -120), 1.6f);
            return ship;
        }

        // ------------------------------------------------------------------ freighters

        /// <summary>A flying refinery wall: deep body, overhanging roof, modules hung wherever there was a bracket.</summary>
        public ShipModel Bulk()
        {
            Start("Overdue Inspection", 17); var st = Armour with { Panel = 13, PlateHeight = .32f, Gap = .13f, BayDepth = 1.1f, Bay = .3f };
            float bow = rng.Range(82, 100), deep = rng.Range(20, 26);
            var core = Core("core", 7, 1.6f, [[-95, 10, 14, 13, 10, 13.5f, -8, 9, -14], [-50, 11, 16, 14, 11, 15, -11, 10, -17], [10, 11, 18, 15, 12, 16, -14, 11, -deep], [bow - 22, 11, 20, 15, 13, 16, -10, 11, -16], [bow - 8, 9, 20, 12, 13, 12.5f, -6, 9, -9]], .6f);
            var roof = Slab("roof", st, [[-98, 6, 16, 13, 13, 16, 8, 13, 7], [-30, 7, 21, 15, 17, 18, 10, 15, 8.5f], [bow - 50, 7, 27, 15, 22, 18.5f, 12, 15, 10.5f], [bow - 22, 8, 28, 17, 22, 20, 16, 16, 14], [bow + 9, 7, 23.5f, 16, 21.5f, 18.5f, 17.5f, 15, 14.8f]], null, 10, 25, .75f, 1.7f, 1.05f);
            ship.InteriorPlan = () => new Interiors.Planner(ship, new Rng(recipe.Seed).Fork("plan"), [core, roof]).Freighter(bow, .4f, [10, 13.2f, 16.4f]);
            Fringe(roof, 1, -90, bow - 54, 2.6f);
            // Tall lit slot in the prow, between roof and chin
            b.At(V(0, 0, bow - 8), () => { b.Both(() => b.Blade(Surf.Hull, Vector3.UnitX, (V(9, 17, 8), V(9, 17, -14), 3), (V(9, -8, 5), V(9, -8, -14), 3))); b.Block(Surf.Dark, V(0, -8, 0), 14, 24, 3); for (int i = -4; i <= 4; i++) b.Beam(i % 2 == 0 ? Surf.GlowSoft : Surf.Dark, V(i * 1.3f, 4, 1.4f), V(i * 1.3f, 4, 2.2f), .55f, 20, 0); ship.Socket("cargo_door", V(0, 4, 3), Vector3.UnitZ, 10); });
            Slab("chin", st, [[bow - 46, 12, -9, 17, -11, 15, -17, 8, -19], [bow - 10, 12, -8, 17, -10, 15, -15, 8, -17], [bow + 3, 9, -8, 13, -9.5f, 11, -13, 6, -14]]);
            // Belly plates and landing sleds
            Slab("belly", st, [[-46, 9, -15, 15, -13, 12, -deep, 5, -deep - 4], [-8, 11, -17, 17.5f, -11, 14, -deep - 3, 5, -deep - 8], [24, 9, -16, 16, -10, 11, -deep + 2, 4, -deep - 1]]);
            ulong sl = rng.Fork("sled").NextU64(); float sz = rng.Range(10, 26);
            b.Both(() => b.At(V(13, -deep - 4, 0), () =>
            {
                var s = Hull.FromStations([sz, 4, 3, 6, 1.5f, 6.5f, -2, 4, -4.5f], [sz + 6, 5, 4, 7.5f, 2, 8, -2.5f, 5, -5.5f], [sz + 40, 5, 4, 7.5f, 2, 8, -2.5f, 5, -5.5f], [sz + 48, 4, 3, 6, 1.5f, 6.5f, -1, 4, -3.5f]);
                DressAll(b, s, new Rng(sl), st with { Panel = 7, Vent = 2, Plate = 2 }, s.Z0, s.Z1); s.Cap(b, false, Surf.Dark, Surf.Mech, (.1f, .4f)); s.Cap(b, true, Surf.Hull, Surf.Mech, (.1f, .5f), (.15f, -1));
                foreach (float z in new[] { sz + 12, sz + 34 }) { b.Beam(Surf.Dark, V(-2, 3, z), V(-5, 12, z), 3.4f, 5); b.Cylinder(Surf.Metal, V(1, 3, z + 5), V(-3, 12, z + 5), .6f, 8); }
            }));
            // Hung modules: containers aft, a patchwork of tanks, blocks and louvred boxes forward. Each side gets its own.
            foreach (float side in new[] { 1f, -1f })
            {
                var r = rng.Fork("mods" + side);
                b.With(Matrix4x4.CreateScale(side, 1, 1), () =>
                {
                    int racks = r.Int(2, 3);
                    for (int i = 0; i < racks; i++) { float z = -76 + i * 19; b.Beam(Surf.Hull, V(12, 9.5f, z - 8.5f), V(12, 9.5f, z + 8.5f), 16, 1.2f); b.Beam(Surf.Hull, V(12, -7, z - 8.5f), V(12, -7, z + 8.5f), 15, 1.2f); if (r.Chance(.15f)) continue; b.At(V(19, 1.2f, z), () => { ShipParts.Container(b, r.Pick(Surf.Hull, Surf.Metal, Surf.Accent), 7, 14, 16); b.Block(Surf.Window, V(3.3f, 3, 3), .5f, .35f, 5); }); ship.Socket("cargo", V(22.6f, 1, z), Vector3.UnitX, 8); }
                    for (float z = -76 + racks * 19; z < bow - 34;)
                    {
                        float l = r.Range(8, 15), y = r.Range(2, 7);
                        switch (r.Int(0, 4))
                        {
                            case 0: b.With(Shapes.Frame(V(15.5f, y, z + l / 2), V(0, -1, 0), V(1, 0, 0), V(0, 0, 1)), () => { b.Block(Surf.Hull, Vector3.Zero, 10, 3, l * .85f, .6f); b.At(V(0, 3, 0), () => Greebles.Patch(b, r, 8, l * .75f, 1.6f, 1, 4)); }); break;
                            case 1: foreach (float q in new[] { -3.2f, 0.4f, 4f }) b.Tank(q > 0 ? Surf.Metal : Surf.Dark, V(17.5f, y + q - 3, z), V(17.5f, y + q - 3, z + l * .9f), 1.7f, 14); break;
                            case 2: b.With(Shapes.Frame(V(15.5f, y - 1, z + l / 2), V(0, -1, 0), V(1, 0, 0), V(0, 0, 1)), () => { b.Block(Surf.Dark, Vector3.Zero, 13, 2, l * .9f, .4f); int n = (int)(l / 1.7f); for (int q = 0; q < n; q++) b.Block(Surf.Metal, V(0, 2, l * .86f * ((q + .5f) / n - .5f)), 11.5f, 2.2f, .8f, .15f); }); break;
                            case 3: b.With(Shapes.Frame(V(15.5f, y - 2, z + l / 2), V(0, -1, 0), V(1, 0, 0), V(0, 0, 1)), () => { b.Block(Surf.Hull, Vector3.Zero, 8, 5, l * .7f, 1.2f); for (int q = 0; q < 4; q++) b.Block(Surf.Window, V(-1 + q % 2 * 2.4f, 4.9f, (q / 2 - .5f) * 2.6f), .8f, .25f, 1.4f); b.At(V(0, 5, 0), () => b.Cylinder(Surf.Dark, V(2.6f, 0, 0), V(2.6f, .8f, 0), .9f, 10)); }); break;
                            default: b.Blade(Surf.Hull, Vector3.UnitX, (V(17.5f, 12, z + l), V(17.5f, 12, z), 1.6f), (V(18.5f, -9, z + l * .6f), V(18.5f, -9, z + l * .1f), 1.6f)); break;
                        }
                        z += l + 1;
                    }
                    b.Pipe(Surf.Dark, [V(17, 8.6f, -40), V(18.6f, 8.6f, -30), V(18.6f, 8.6f, 10), V(18.6f, 3, 16), V(18.6f, 3, bow - 30), V(14, 3, bow - 24)], .8f, 8);
                });
            }
            for (int i = 0; i < 4; i++) { float z = -34 + i * 9 + rng.Range(-2, 2); float l = rng.Range(12, 20); b.Beam(Surf.Metal, V(i % 2 * 8 - 4, -deep, z), V(i % 2 * 8 - 4, -deep - l, z), 1, 1.6f); b.Beam(Surf.Dark, V(i % 2 * 8 - 4, -deep - l * .7f, z), V(i % 2 * 8 - 4, -deep - l * .7f - 1.4f, z), 2, 2.6f); }
            Command(rng.Pick(Citadel.Terraces, Citadel.Drum), rng.Pick(-1, 1) * 3, 27.5f, bow - 42, 6.5f); Aerials(roof, -80, bow - 60, 7, 9); Whiskers(bow + 1, -11.5f, 9, 1.2f, 6, 12);
            Stern(-96, 0, 14, 12, Drive.Bells); Number(roof, bow - 34, 18.6f, 2.6f); ship.NavLights(V(18.6f, 17, bow + 4), .9f);
            return ship;
        }

        /// <summary>A strongback with a face: blunt faceted nose, big square lifts, open gantry and tanks on top.</summary>
        public ShipModel Lifter()
        {
            Start("Bill of Lading", 16); var st = Armour with { Panel = 9, PlateHeight = .22f, Gap = .1f, BayDepth = .8f, Bay = .2f };
            int bays = rng.Int(3, 5); float bay = 27, z0 = -bays * bay / 2, z1 = -z0, high = rng.Range(24, 30);
            var spine = Core("spine", 7, 1.4f, [[z0 - 8, 9, 9, 11, 6, 11, -7, 8, -10], [z1 + 6, 9, 9, 11, 6, 11, -7, 8, -10]], .3f);
            // Faceted head
            float n = rng.Range(38, 48), flat = MathF.Max(n * .42f, 18.5f); var head = Slab("head", st, [[z1 + 4, 11, 13, 19, 9, 20, -9, 12, -14], [z1 + flat, 11, 13, 19, 9, 20, -9, 12, -14], [z1 + n * .8f, 7, 6.5f, 12, 4, 13.5f, -4.5f, 7, -8.5f], [z1 + n, 4.5f, 1.5f, 7, .5f, 8, -3, 4, -5]], null, -13, 12.2f, .8f);
            b.At(V(0, 0, z1 + flat), () => { b.Block(Surf.Hull, V(0, 11.5f, -5), 15, 4.5f, 17, 1.4f); for (int i = -3; i <= 3; i++) b.With(Shapes.Frame(V(i * 1.75f, 14.1f, 3.6f), V(0, -1, 0), V(0, 0, 1), V(-1, 0, 0)), () => ShipParts.Window(b, 1.5f, 1.2f, .2f)); b.At(V(-3, 16, -7), () => Greebles.Patch(b, rng.Fork("hd"), 6, 9, 1.8f)); });
            b.Both(() => { b.Cylinder(Surf.LightWhite, V(3, -1.2f, z1 + n + .4f), V(3, -1.2f, z1 + n + .8f), .7f, 12); b.Beam(Surf.Dark, V(13.5f, -3, z1 + n * .78f), V(19.9f, -3, z1 + n * .44f), 1, 3, .1f); });
            // Cargo blocks: each a stack of dissimilar boxes in one clamp
            foreach (float side in new[] { 1f, -1f })
                for (int i = 0; i < bays; i++)
                {
                    var r = rng.Fork($"box{side}{i}"); float z = z0 + (i + .5f) * bay; if (r.Chance(.07f)) continue;
                    b.At(V(side * 20.5f, -3, z), () =>
                    {
                        for (int q = 0; q < 3; q++)
                        {
                            float zz = (q - 1) * 7.8f, d = q == 1 ? 1.6f : 0; b.Tint = r.Range(.8f, 1.2f); var m = r.Pick(Surf.Hull, Surf.Hull, Surf.Metal, Surf.Accent);
                            for (float y = -high / 2; y < high / 2 - 1;)
                            {
                                float h = MathF.Min(r.Pick(6f, 9f, 12f), high / 2 - y); float yc = y + h / 2; b.Beam(q == 1 ? Surf.Hull : m, V(side * d / 2, yc, zz - 3.7f), V(side * d / 2, yc, zz + 3.7f), 17 + d, h - .35f, .035f);
                                float fx = side * (8.5f + d);
                                b.With(Shapes.Frame(V(fx, yc, zz), V(0, -side, 0), V(side, 0, 0), V(0, 0, 1)), () => { if (q == 1) { b.Block(Surf.Dark, V(0, -.2f, 0), h * .62f, .6f, 5, .2f); b.Block(Surf.Metal, V(0, .3f, 0), h * .42f, .5f, 3.6f, .25f); if (r.Chance(.4f)) b.Block(Surf.Window, V(-h * .38f, 0, 1.5f), .4f, .3f, 1.6f); } else if (r.Chance(.5f)) for (int g = 0; g < 4; g++) b.Block(Surf.Dark, V(0, -.2f, (g - 1.5f) * 1.7f), h * .74f, .5f, .5f); });
                                y += h;
                            }
                        }
                        b.Tint = 1; b.Beam(Surf.Dark, V(0, -high / 2 - .4f, -11), V(0, -high / 2 - .4f, 11), 14, 1.2f, .1f); ship.Socket("cargo", V(side * 10, 0, 0), V(side, 0, 0), high);
                    });
                }
            // Gantry
            float gy = high / 2 + 2;
            for (int i = 0; i < bays; i++)
            {
                float z = z0 + (i + .5f) * bay;
                foreach (float zz in new[] { z - 5, z + 5 }) { b.Beam(Surf.Accent, V(-13, gy, zz), V(13, gy, zz), 1.1f, 1.1f); b.Both(() => b.Beam(Surf.Accent, V(12.6f, gy, zz), V(23, high / 2 - 3.2f, zz), 1.1f, 1.1f)); }
                b.Both(() => { b.Beam(Surf.Accent, V(12.6f, gy, z - 5), V(12.6f, gy, z + 5), 1, 1); b.Beam(Surf.Accent, V(4, gy, z - 5), V(4, gy, z + 5), .8f, .8f); b.Beam(Surf.Metal, V(12.6f, gy, z - 5), V(4, gy, z + 5), .5f, .5f); });
                b.At(V(0, 8.6f, z), () => Greebles.Patch(b, rng.Fork("gg" + i), 17, 16, 4, 1, 4));
            }
            b.Both(() => { foreach (float x in new[] { 6.5f, 9.3f }) b.Cylinder(Surf.Metal, V(x, gy - 1.6f, z0 + 2), V(x, gy - 1.6f, z1 - 1), .8f, 10); b.Beam(Surf.Accent, V(4, gy, z0 + 8), V(4, gy, z1 - 8), .7f, .9f); });
            // Tanks and the drive block
            float e = z0 - 34; var drive = Slab("drive", st with { Bay = .7f }, [[e, 9, 11, 15, 8, 16, -8, 10, -13], [e + 8, 11, 14, 18, 9, 19, -9, 12, -15], [z0 - 3, 11, 14, 18, 9, 19, -9, 12, -15]]);
            Rooms(0x8E9482, 0x3A4640, 0x4A3A22, V(1, .9f, .74f), 1.45f, .95f, [spine, head, drive], p => p.Lifter(e, z0, z1 + 4, z1 + n, z1 + flat + 3.5f));
            float tr = rng.Range(5, 6.4f); b.Both(() => { b.Tank(Surf.Metal, V(8.5f, 15.6f + tr, e + 4), V(8.5f, 15.6f + tr, z0 + 9), tr, 26); foreach (float z in new[] { e + 13, z0 - 3 }) { b.At(V(8.5f, 15.6f + tr, z), () => b.ArcBand(Surf.Dark, tr + .1f, .5f, 1.5f, 0, 360, 26)); b.Beam(Surf.Dark, V(8.5f, 12, z), V(8.5f, 16.5f, z), 4, 2); } b.Pipe(Surf.Metal, [V(8.5f, 15.6f + tr, e + 5), V(8.5f, 15.6f + tr, e + 1), V(8.5f, 11, e + 1), V(8.5f, 8, e + 5)], .8f, 8); });
            Stern(e + 1, 0, 17, 14, Drive.Bells); Aerials(head, z1 + 6, z1 + 14, 3, 8); Number(head, z1 + n * .24f, 2.6f, 2.4f); ship.NavLights(V(20.1f, -7.6f, z1 + 13), .8f);
            return ship;
        }

        /// <summary>Long-haul barrel ship. The crew lives in the turning ring; everything else is tank and engine.</summary>
        public ShipModel Carousel()
        {
            Start("Are We There Yet", 16); var st = Armour with { Panel = 10, PlateHeight = .3f, Gap = .12f, BayDepth = 1, Split = .7f, Bay = .25f };
            float R = rng.Range(52, 68), rad = rng.Range(20, 24), ringZ = rng.Range(-52, -34), bow = rng.Range(86, 112); int spokes = rng.Int(3, 5);
            Hull Barrel(string id, Style s, params (float z, float r)[] q) => Drum(rng.Fork(id), s, q);
            // Barrel in flanged lengths of unequal girth
            float z = 0; float[] cuts = [rng.Range(22, 34), rng.Range(54, 70), bow]; float[] k = [.86f, 1, .93f];
            for (int i = 0; i < 3; i++)
            {
                float e = cuts[i], r = rad * k[i]; Barrel("barrel" + i, st, i == 2 ? [(z, r * .96f), (z + 1.5f, r), (e - 14, r), (e - 5, r * .9f), (e, r * .74f)] : [(z, r * .96f), (z + 1.5f, r), (e - 1.5f, r), (e, r * .96f)]);
                if (i < 2) Barrel("flange" + i, st with { Panel = 6, Main = Surf.Dark, AltChance = 0, Bay = 0, Vent = 0, Hatch = 0 }, (e - .5f, r * 1.0f), (e + .2f, r * 1.05f), (e + 2.2f, r * 1.05f), (e + 2.9f, r * .8f)); z = e + 2.4f;
            }
            // Face: a round maw of machinery with a sensor eye
            b.At(V(0, 0, bow + 2), () =>
            {
                float q = rad * .68f; b.Lathe(i => i is 2 or 3 ? Surf.Dark : Surf.Hull, [new(q * 1.02f, -1), new(q, 2.5f), new(q * .84f, 2.5f), new(q * .8f, -1), new(0, -1)], 28); EndDetail(b, rng.Fork("maw"), V(0, 0, -1), q * 1.15f, q * 1.15f, 2.6f, true);
                b.Lathe(i => i == 4 ? Surf.Glass : i == 3 ? Surf.Dark : Surf.Metal, [new(4.6f, -1), new(4.4f, 4), new(3.6f, 4.4f), new(3.3f, 3.6f), new(0, 4.1f)], 20);
            });
            // Cheek tanks and hung boxes, handed per side
            foreach (float side in new[] { 1f, -1f })
            {
                var r = rng.Fork("cheek" + side); float a = r.Range(2, 12), l = r.Range(34, 48), cr = rad * .42f;
                b.With(Matrix4x4.CreateTranslation(side * rad * 1.02f, r.Range(-4, 3), 0), () => { Drum(r.Fork("d"), st with { Panel = 8 }, [(a, cr * .55f), (a + 7, cr), (a + l - 9, cr), (a + l, cr * .62f)]); b.At(V(0, 0, a + l), () => b.Cylinder(Surf.Dark, V(0, 0, -1), V(0, 0, 2), cr * .5f, 18)); });
                for (int i = 0; i < 3; i++) { float zz = 58 + i * 12, an = (side > 0 ? 1.0f : -1.0f) * r.Range(1.0f, 2.2f); var d = V(MathF.Sin(an), MathF.Cos(an), 0); b.With(Shapes.Frame(d * (rad * .94f) + V(0, 0, zz), Vector3.Cross(d, Vector3.UnitZ), d, Vector3.UnitZ), () => { b.Block(Surf.Hull, Vector3.Zero, 9, 3.2f, 10, .7f); b.At(V(0, 3.2f, 0), () => Greebles.Patch(b, r, 7, 8, 1.4f, 1, 4)); for (int g = 0; g < 3; g++) b.Block(Surf.Window, V(4.3f, 1.8f, g * 2.4f - 2.4f), .5f, .6f, 1.2f); }); }
            }
            // Spine
            Core("spine", 6, 1.3f, [[-128, 6, 9, 9, 6, 9, -6, 6, -9], [4, 7, 10, 10, 7, 10, -7, 7, -10]], .5f); ShipParts.Truss(b, V(0, 0, -122), V(0, 0, 0), 23, .9f, Surf.Dark, Surf.Metal);
            // Habitat ring on a hub, built from flat floors so it can hold rooms
            b.At(V(0, 0, ringZ), () =>
            {
                Drum(rng.Fork("hub"), st with { Panel = 6 }, [(-13, 13), (-11, 15.5f), (11, 15.5f), (13, 13)]); const int seg = 28;
                b.ArcBand(Surf.Hull, R, 8.5f, 15, 0, 360, seg); b.ArcBand(Surf.Dark, R + 4.3f, 1.4f, 9, 0, 360, seg); b.ArcBand(Surf.Dark, R - 4.3f, 1.2f, 8, 0, 360, seg);
                var r = rng.Fork("ring");
                for (int i = 0; i < seg; i++)
                    b.With(Matrix4x4.CreateRotationZ(-MathF.Tau * (i + .5f) / seg), () =>
                    {
                        float half = MathF.PI * R / seg, y = R * MathF.Cos(MathF.PI / seg); b.Tint = r.Range(.8f, 1.15f);
                        b.Block(r.Chance(.12f) ? Surf.Accent : Surf.Hull, V(0, y + 4.6f, 0), half * 1.75f, 1.1f, 12.5f, .5f); b.Beam(Surf.Dark, V(half, y, -8), V(half, y, 8), .8f, 9.4f, .1f); b.Tint = 1;
                        foreach (float f in new[] { 1f, -1f }) if (r.Chance(.85f)) for (int q = 0; q < 4; q++) { if (r.Chance(.25f)) continue; var p = V((q - 1.5f) * half * .4f, y + .9f, f * 7.5f); b.With(Shapes.Frame(p, V(0, -f, 0), V(0, 0, f), V(-1, 0, 0)), () => ShipParts.Window(b, 1.7f, 1.1f, .2f)); ship.Openings.Add(new(-1, b.ToShip(p), b.DirToShip(V(0, 0, f)), 1.7f, 1.1f)); }
                    });
                for (int i = 0; i < spokes; i++)
                    b.With(Matrix4x4.CreateRotationZ(MathF.Tau * i / spokes + .3f), () => { b.Beam(Surf.Hull, V(0, 14, 0), V(0, R - 4, 0), 5, 6.5f, .22f); b.Beam(Surf.Dark, V(0, 14, 0), V(0, R - 4, 0), 3, 8, .1f); b.Both(() => { b.Cylinder(Surf.Metal, V(4, 14, 0), V(4, R - 4, 0), .5f, 8); b.Beam(Surf.Metal, V(3, R * .62f, 0), V(13, R - 4, 0), 1.3f, 1.8f); }); });
                ship.Socket("rotating_section", Vector3.Zero, Vector3.UnitZ, R);
            });
            // Drives on a cross-frame
            b.Both(() => { foreach (float s in new[] { 1f, -1f }) {
                b.Beam(Surf.Dark, V(6, 5 * s, -112), V(17, 13 * s, -112), 5, 9, .2f);
                b.At(V(20, 14.5f * s, -124), () => { Drum(new Rng(recipe.Seed + 77), st with { Panel = 7 }, [(-14, 7), (-12.5f, 8.4f), (2, 8.4f), (4, 9), (24, 9), (31, 5.5f)]); b.At(V(0, 0, -13.5f), () => ShipParts.Bell(b, 7.4f, 11, 26)); ship.Socket("engine", V(0, 0, -24.5f), -Vector3.UnitZ, 7.4f); });
            } });
            b.At(V(0, rad * k[1] - .5f, 44), () => { b.Block(Surf.Hull, V(0, -1, 0), 14, 4, 18, 1.2f); b.At(V(0, 2.8f, 3), () => ShipParts.Turret(b, 4.6f, 2, Surf.Hull)); b.At(V(-3, 3, -6), () => ShipParts.Mast(b, 13)); b.At(V(4, 3, -5), () => ShipParts.Dish(b, 2.8f)); });
            Command(Citadel.Terraces, 0, rad * k[2] - 1.5f, bow - 26, 6); Whiskers(bow + 2, -rad * .72f, 5, 1.5f, 5, 14); ship.NavLights(V(rad + 9.5f, 0, 24), .9f);
            return ship;
        }

        /// <summary>Panelled body of revolution through (z, radius) pairs.</summary>
        private Hull Drum(Rng r, Style st, (float z, float r)[] q)
        {
            const int n = 9;
            var h = Hull.FromStations(q.Select(p => new[] { p.z }.Concat(Enumerable.Range(0, n).SelectMany(i => { float a = MathF.PI * (i + .5f) / n; return new[] { p.r * MathF.Sin(a), p.r * MathF.Cos(a) }; })).ToArray()).ToArray());
            DressAll(b, h, r, st, h.Z0, h.Z1); foreach (bool bow in new[] { false, true }) h.Cap(b, bow, Surf.Dark, Surf.Mech, (.12f, .2f), (.2f, -.6f));
            return h;
        }

        // ------------------------------------------------------------------ small craft

        /// <summary>The same idea at 25 metres: a cockpit wearing somebody else's armour.</summary>
        public ShipModel Gunboat()
        {
            Start("Small Claims", 5.5f); var st = Armour with { Panel = 2.4f, PlateHeight = .07f, Gap = .03f, BayDepth = .24f, Bay = .3f, Vent = .25f };
            float nose = rng.Range(8.5f, 10), podX = rng.Range(3.9f, 4.6f), podZ = rng.Range(-1, 1.6f); bool high = rng.Chance(.5f);
            var core = Hull.FromStations([-8, 1.1f, 1.3f, 1.7f, .8f, 1.8f, -.8f, 1.1f, -1.3f], [2, 1.2f, 1.4f, 1.8f, .8f, 1.9f, -.9f, 1.2f, -1.4f], [6.4f, .9f, .4f, 1.2f, .2f, 1.3f, -.8f, .8f, -1.1f]);
            DressAll(b, core, rng.Fork("core"), st with { Bay = 4, Main = Surf.Dark }, -8, 6.4f); core.Cap(b, false, Surf.Dark, Surf.Mech, (.08f, .1f)); core.Cap(b, true, Surf.Dark, Surf.Mech, (.08f, .1f)); EndDetail(b, rng.Fork("nose"), V(0, -.35f, 6.5f), 1.9f, 1.1f, .35f, true);
            Hull Plate(string id, Style s, float[][] q) { var h = Hull.FromStations(q); DressAll(b, h, rng.Fork(id), s, h.Z0, h.Z1); h.Cap(b, false, Surf.Hull, Surf.Mech, (.06f, .06f), (.1f, -.15f)); h.Cap(b, true, Surf.Hull, Surf.Mech, (.06f, .08f), (.1f, -.1f)); return h; }
            var roof = Plate("roof", st, [[-8.4f, 1, 1.9f, 1.9f, 1.5f, 2.3f, .7f, 1.9f, .6f], [-4, 1.1f, 2.5f, 2.1f, 1.9f, 2.5f, .7f, 2, .6f], [.9f, 1, 2.3f, 1.9f, 1.8f, 2.3f, .8f, 1.9f, .7f]]);
            Plate("chin", st, [[-3.5f, 1.4f, -1, 2.1f, -1.2f, 1.7f, -1.8f, .8f, -2.1f], [4, 1.3f, -.9f, 2, -1.1f, 1.6f, -1.8f, .8f, -2.1f], [nose, .7f, -.7f, 1.1f, -.8f, .9f, -1.2f, .4f, -1.3f]]);
            Canopy(b, Hull.FromStations([1.0f, .8f, 2.15f, 1.2f, 1.75f, 1.35f, .8f], [2.6f, .75f, 1.95f, 1.1f, 1.55f, 1.3f, .7f], [4.6f, .55f, .95f, .8f, .75f, 1.05f, .3f], [6, .35f, .45f, .5f, .4f, .8f, .1f]), .13f, Surf.Dark);
            ulong ps = rng.Fork("pod").NextU64(); float py = high ? .7f : -.5f;
            b.Both(() =>
            {
                b.Blade(Surf.Hull, Vector3.Normalize(V(-.12f, 1, 0)), (V(1.9f, .3f, .4f), V(1.9f, .3f, -5.6f), .8f), (V(podX - .5f, py, podZ - 1), V(podX - .5f, py, podZ - 5.4f), .6f));
                b.Pipe(Surf.Metal, [V(1.9f, -.2f, -2), V(podX - 1.2f, py - .55f, -2), V(podX - .6f, py - .5f, -1.8f)], .09f);
                b.At(V(podX, py, podZ), () =>
                {
                    var p = Hull.FromStations([-7.4f, .5f, .8f, .9f, .5f, 1, -.6f, .6f, -.9f], [-6, .7f, 1.15f, 1.15f, .7f, 1.25f, -.7f, .8f, -1.15f], [-.8f, .7f, 1.15f, 1.15f, .7f, 1.25f, -.7f, .8f, -1.15f], [2.2f, .4f, .4f, .7f, .2f, .8f, -.6f, .5f, -.9f]);
                    DressAll(b, p, new Rng(ps), st, p.Z0, p.Z1); p.Cap(b, false, Surf.Dark, Surf.Mech, (.08f, .06f)); p.Cap(b, true, Surf.Hull, Surf.Dark, (.12f, .1f), (.22f, -.4f));
                    b.At(V(0, 0, -7.3f), () => ShipParts.SlotThruster(b, 1.6f, 1.4f, 1.5f, 3)); ship.Socket("engine", V(0, 0, -8.8f), -Vector3.UnitZ, .75f);
                    foreach (float x in new[] { -.22f, .22f }) b.Cylinder(Surf.Metal, V(x, -.35f, 2), V(x, -.35f, 4.6f), .075f, 8); b.Beam(Surf.Dark, V(0, -.35f, 1.4f), V(0, -.35f, 3), .7f, .4f, .2f); ship.Socket("weapon", V(0, -.35f, 4.6f), Vector3.UnitZ, .2f);
                    b.With(p.FrameAt(1, .4f, -3.4f, .08f), () => ShipParts.Marking(b, $"{recipe.Seed % 90 + 10}", .7f));
                    b.Block(Surf.Mech, V(0, 1.1f, -4.6f), .9f, .5f, 1.9f, .1f); b.At(V(0, 1.55f, -4.6f), () => Greebles.Patch(b, new Rng(ps), .8f, 1.7f, .3f));
                });
                b.Blade(Surf.Hull, Vector3.Normalize(V(1, .3f, 0)), (V(1.8f, 1.8f, -5.6f), V(1.8f, 1.8f, -8.6f), .3f), (V(2.7f, 3.9f, -8), V(2.7f, 3.9f, -9.8f), .14f));
                b.At(V(.95f, .1f, -8), () => ShipParts.SlotThruster(b, 1.5f, 1.7f, 1.5f, 3)); ship.Socket("engine", V(.95f, .1f, -9.5f), -Vector3.UnitZ, .8f);
                b.Beam(Surf.Dark, V(1.5f, -2.1f, -2.4f), V(1.5f, -2.1f, 3), .35f, .2f); foreach (float z in new[] { -1.6f, 2.1f }) b.Beam(Surf.Metal, V(1.2f, -1.5f, z), V(1.5f, -2.1f, z), .2f, .2f);
            });
            b.At(V(0, -2, 2.4f), () => b.With(Matrix4x4.CreateScale(1, -1, 1), () => ShipParts.Turret(b, 1.1f, 2, Surf.Dark))); ship.Socket("turret", V(0, -2.3f, 2.4f), Vector3.UnitZ, 1.1f);
            b.At(V(0, 2.4f, -5.6f), () => Greebles.Patch(b, rng.Fork("spine"), 1.6f, 3.4f, .5f)); b.At(V(-.6f, 2.3f, -3), () => ShipParts.Mast(b, 1.5f)); roof.Paint(b, Surf.Accent, Hull.Top, .09f, new(.05f, -1.6f), new(.95f, -1.6f), new(.95f, -.9f), new(.05f, -.9f));
            ship.NavLights(V(podX + 1.25f, py, podZ - 1.8f), .13f); ship.Socket("cockpit", V(0, 1.2f, 3), Vector3.UnitZ, 1);
            return ship;
        }
    }
}
