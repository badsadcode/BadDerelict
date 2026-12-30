using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

/// <summary>
/// Kestrane Arsenal: predators. Knife-edge chines, everything raked forward, calm plating
/// broken by a few deep slots where the violence comes out.
/// </summary>
public sealed partial class Kestrane : Family
{
    public override string Key => "kestrane";
    public override string Name => "Kestrane Arsenal";

    private static Palette Paint(Rng r)
    {
        uint hull = r.Pick(0x5B646Eu, 0x505B68u, 0x7C8078u, 0x4A4F45u), accent = r.Pick(0xA3161Cu, 0xA3161Cu, 0xD8D4CAu, 0xC77A12u);
        return new(new(Palette.Hex(hull), .35f, .42f, TexSet.Plating), new(Palette.Hex(accent), .15f, .45f, TexSet.Plating),
            new(new(.028f, .03f, .035f), .5f, .45f, TexSet.Plating), new(.28f, .58f, 1f), new(1.5f, 2.2f, 2.9f), 11);
    }

    private static readonly Style Sleek = new() { Panel = 4, Plate = 3.2f, Flat = 1, Bay = .05f, Vent = .05f, Hatch = .04f, PlateHeight = .08f, Gap = .05f, BayDepth = .4f, AltChance = .05f, TintSpread = .055f, Split = .3f };

    public override ShipModel Build(ShipClass cls, ulong seed)
    {
        if (cls is ShipClass.Dropship or ShipClass.Vehicle) return Build(new ShipRecipe(Key, cls, seed));
        var rng = new Rng(seed).Fork(Key + cls); var paint = Paint(new Rng(seed).Fork(Key + "paint")) /* per fleet, not per ship */;
        return cls switch { ShipClass.Fighter => Interceptor(seed, rng, paint), ShipClass.Freighter => Runner(seed, rng, paint), _ => Dreadnought(seed, rng, paint) };
    }

    // One big idea: forward-swept talons. Wing tips lead, the nose is a needle, the tail is all thrust.
    private ShipModel Interceptor(ulong seed, Rng rng, Palette paint)
    {
        var ship = new ShipModel(new(Key, ShipClass.Fighter, seed), "Shrike", paint, 5); var b = ship.Mesh;
        var st = Sleek with { Panel = 1.9f, PlateHeight = .03f, Gap = .014f, BayDepth = .13f, Vent = .15f };
        float nose = rng.Range(9.2f, 11f), span = rng.Range(6.6f, 8f), sweep = rng.Range(2.4f, 4.4f), droop = rng.Range(.5f, 1.5f), ztip = -2.6f + sweep;

        var hull = Hull.FromStations(
            [-6.4f, .55f, .8f, 1.6f, .58f, 2.15f, .02f, 1.5f, -.5f, .5f, -.62f],
            [-2.4f, .6f, 1.25f, 1.75f, .8f, 2.7f, .02f, 1.7f, -.7f, .6f, -.86f],
            [1.4f, .5f, 1.05f, 1.15f, .72f, 1.9f, .04f, 1.15f, -.58f, .5f, -.74f],
            [5.2f, .26f, .55f, .6f, .34f, .95f, -.02f, .55f, -.36f, .22f, -.46f],
            [nose, .02f, -.04f, .05f, -.06f, .08f, -.1f, .05f, -.14f, .02f, -.16f]);
        DressAll(b, hull, rng.Fork("hull"), st, -6.4f, nose, new() { [Hull.Top] = st with { Main = Surf.Accent, AltChance = 0, Bay = 0 }, [1] = st with { Vent = .5f } });
        hull.Cap(b, false, Surf.Dark, Surf.Mech, (.08f, .05f), (.12f, -.35f));
        b.Cylinder(Surf.Metal, V(0, -.1f, nose - .1f), V(0, -.1f, nose + 1.1f), .025f, 6);

        var glass = Hull.FromStations([.3f, .22f, 1.28f, .42f, 1.18f, .62f, .85f], [1.9f, .3f, 1.68f, .54f, 1.42f, .74f, .72f], [3.6f, .24f, 1.28f, .44f, 1.05f, .6f, .45f], [5.6f, .05f, .52f, .12f, .46f, .24f, .3f]);
        Canopy(b, glass, .07f, Surf.Dark);
        b.Blade(Surf.Hull, Vector3.UnitX, (V(0, 1.1f, 1.2f), V(0, 1.1f, -5.8f), .85f), (V(0, 1.62f, .2f), V(0, 1.42f, -5.4f), .4f));

        b.Both(() =>
        {
            // Intake trunks slung under the chine
            var duct = Hull.FromStations([-5.4f, .4f, .2f, .6f, 0, .6f, -.3f, .35f, -.45f], [-1f, .5f, .45f, .72f, .25f, .72f, -.4f, .45f, -.62f], [2.3f, .48f, .42f, .66f, .22f, .62f, -.35f, .4f, -.55f]);
            b.At(V(1.95f, -.42f, 0), () =>
            {
                DressAll(b, duct, rng.Fork("duct"), st with { Bay = 0 }, -5.4f, 2.3f);
                duct.Cap(b, false, Surf.Dark, Surf.Dark, (.2f, .1f)); duct.Cap(b, true, Surf.Metal, Surf.Dark, (.1f, .1f), (.16f, -1.2f));
                b.Beam(Surf.Dark, V(0, -.06f, 1.0f), V(0, -.06f, 2.2f), .06f, .8f);
            });
            // Strakes, wings with separate control surfaces, coloured talons
            b.Blade(Surf.Hull, Vector3.UnitY, (V(.55f, -.02f, 6.6f), V(.55f, -.02f, .5f), .1f), (V(1.5f, .0f, 4.2f), V(1.5f, 0, .5f), .1f), (V(2.9f, .02f, .9f), V(2.9f, .02f, -.4f), .05f));
            float y1 = -droop * .4f, x1 = span * .55f;
            var nW = Vector3.Normalize(V(droop / span, 1, 0));
            b.Blade(Surf.Hull, nW, (V(2.0f, .05f, .6f), V(2.0f, .05f, -4.2f), .34f), (V(x1, y1, .1f + sweep * .35f), V(x1, y1, -2.9f + sweep * .2f), .2f), (V(span * .86f, -droop * .82f, ztip + 2.6f), V(span * .86f, -droop * .82f, ztip + .6f), .12f));
            b.Blade(Surf.Dark, nW, (V(2.2f, .05f, -4.26f), V(2.2f, .05f, -5.3f), .2f), (V(x1 - .1f, y1, -2.96f + sweep * .2f), V(x1 - .1f, y1, -3.8f + sweep * .2f), .12f));
            b.Blade(Surf.Accent, nW, (V(span * .86f, -droop * .82f, ztip + 2.75f), V(span * .86f, -droop * .82f, ztip + .45f), .15f), (V(span, -droop, ztip + 5.2f), V(span, -droop, ztip + 2.7f), .04f));
            // Raised spar panels, both faces
            foreach (float f in new[] { .28f, .55f }) b.Beam(Surf.Dark, V(float.Lerp(2.3f, span * .8f, .02f), .05f, float.Lerp(.2f, -3.8f, f)), V(span * .82f, -droop * .78f, float.Lerp(ztip + 2.2f, ztip + .8f, f)), .07f, .27f, .3f);
            // Cannon on the wing break
            b.At(V(x1, y1 - .18f, 0), () =>
            {
                b.Beam(Surf.Dark, V(0, 0, -2.4f), V(0, 0, 1.9f), .38f, .42f, .3f); b.Beam(Surf.Hull, V(0, .05f, -1.6f), V(0, .05f, .9f), .5f, .4f, .3f);
                b.Cylinder(Surf.Metal, V(0, 0, 1.8f), V(0, 0, 4.2f), .07f, 8); b.Cylinder(Surf.Dark, V(0, 0, 3.9f), V(0, 0, 4.5f), .11f, 8);
                ship.Socket("weapon", V(0, 0, 4.5f), Vector3.UnitZ, .2f);
            });
            // Missiles tucked inboard
            foreach (float x in new[] { 2.95f, 3.35f }) b.At(V(x, -.42f, -1.2f), () => { b.Lathe(i => i == 3 ? Surf.Accent : i < 1 ? Surf.Dark : Surf.Metal, [new(0, -1.3f), new(.11f, -1.3f), new(.12f, -1.2f), new(.12f, 1.0f), new(.12f, 1.2f), new(.06f, 1.6f), new(0, 1.7f)], 10); ship.Socket("missile", V(0, 0, 1.7f), Vector3.UnitZ, .12f); });
            // Canted tails
            var nT = Vector3.Normalize(V(1, -.5f, 0));
            b.Blade(Surf.Hull, nT, (V(1.5f, .55f, -2.6f), V(1.5f, .55f, -6.2f), .24f), (V(2.7f, 2.95f, -5.3f), V(2.7f, 2.95f, -7.2f), .1f));
            b.Blade(Surf.Accent, nT, (V(2.72f, 3.0f, -5.25f), V(2.72f, 3.0f, -7.25f), .12f), (V(2.98f, 3.5f, -6.0f), V(2.98f, 3.5f, -7.6f), .05f));
            b.Blade(Surf.Dark, nT, (V(1.3f, -.4f, -3.8f), V(1.3f, -.4f, -6.2f), .16f), (V(2.0f, -1.5f, -5.4f), V(2.0f, -1.5f, -6.6f), .06f));
            b.At(V(1.0f, .08f, -6.2f), () => ShipParts.SlotThruster(b, 1.65f, 1.0f, 1.5f)); ship.Socket("engine", V(1.0f, .08f, -7.7f), -Vector3.UnitZ, .8f);
        });
        b.Both(() => b.With(hull.FrameAt(1, .42f, 2.6f, .035f), () => ShipParts.Marking(b, $"{seed % 90 + 10}", .36f)));
        ship.NavLights(V(span - .1f, -droop, ztip + 3.2f), .1f); ship.Socket("cockpit", V(0, .9f, 2.2f), Vector3.UnitZ, 1);
        return ship;
    }

    // One big idea: a claw. Two outrigger blades run past the engines and forward around the cargo, shielding it.
    private ShipModel Runner(ulong seed, Rng rng, Palette paint)
    {
        var ship = new ShipModel(new(Key, ShipClass.Freighter, seed), "No Questions", paint, 15); var b = ship.Mesh;
        var st = Sleek with { Panel = 6.5f, PlateHeight = .2f, Gap = .08f, BayDepth = .8f, Bay = .12f, Vent = .1f };
        float ox = rng.Range(21f, 25f), of = rng.Range(34f, 52f), nose = rng.Range(60, 70);

        var hull = Hull.FromStations(
            [-44, 3.5f, 6.5f, 7.5f, 4.6f, 9.5f, 0, 6.5f, -4.2f, 3, -5.4f],
            [-26, 4, 8.6f, 8.6f, 6.0f, 11, 0, 7.5f, -5, 3.4f, -6.4f],
            [12, 3.4f, 7.4f, 7.2f, 5.2f, 9.6f, 0, 6.4f, -4.4f, 3, -5.6f],
            [38, 2.2f, 4.6f, 5.2f, 3.0f, 7.4f, -.4f, 4.6f, -3.4f, 2.2f, -4.2f],
            [nose, .3f, -.6f, .7f, -.8f, 1.1f, -1.4f, .7f, -2f, .3f, -2.2f]);
        ship.ReserveDecks(hull, -2.8f, 7.6f, -42, 46, .8f);
        DressAll(b, hull, rng.Fork("hull"), st, hull.Z0, nose, new() { [Hull.Top] = st with { Main = Surf.Accent, AltChance = 0, Panel = 9 }, [2] = st with { Bay = .7f } });
        hull.Cap(b, false, Surf.Dark, Surf.Mech, (.08f, .4f), (.12f, -1.2f)); hull.Cap(b, true, Surf.Metal, Surf.Dark, (.2f, .1f));
        ship.WindowRows(hull, rng.Fork("win"), .28f, -40, 44, 1.7f, .55f, .55f);

        // Low bridge blister with slit glazing
        var bridge = Hull.FromStations([-8, 2.4f, 10.2f, 4.2f, 9, 5.4f, 6], [4, 2.2f, 10.8f, 3.8f, 9.4f, 5, 6], [14, 1.6f, 9.2f, 2.8f, 8.2f, 4, 6], [21, .5f, 6.6f, 1, 6.4f, 2, 5.4f]);
        DressAll(b, bridge, rng.Fork("bridge"), st with { Panel = 4 }, -8, 14); Canopy(b, Hull.FromStations([14, 1.6f, 9.2f, 2.8f, 8.2f, 4, 6], [21, .5f, 6.6f, 1, 6.4f, 2, 5.4f]), .5f, Surf.Dark);
        bridge.Cap(b, false, Surf.Hull, Surf.Mech, (.12f, .3f), (.16f, -.5f)); EndDetail(b, rng.Fork("bb"), V(0, 8, -8), 6, 2.4f, .9f);

        var outer = Hull.FromStations(
            [-60, .6f, 3.5f, 2.2f, 2.4f, 3.0f, -.5f, 2f, -3, .6f, -3.8f],
            [-44, 1.4f, 6.6f, 3.6f, 4.6f, 4.8f, -.4f, 3.2f, -4.8f, 1.2f, -6.2f],
            [-12, 1.2f, 5.6f, 3.2f, 3.8f, 4.4f, -.4f, 2.9f, -4.2f, 1f, -5.4f],
            [16, .9f, 3.6f, 2.4f, 2.4f, 3.4f, -.6f, 2.2f, -3.2f, .8f, -4],
            [of, .06f, -1.2f, .16f, -1.4f, .24f, -1.8f, .16f, -2.2f, .06f, -2.4f]);
        ulong os = rng.Fork("outer").NextU64(); var pr = rng.Fork("pods").NextU64();
        b.Both(() =>
        {
            b.At(V(ox, -1, 0), () =>
            {
                DressAll(b, outer, new Rng(os), st, -44, 16, new() { [2] = st with { Bay = .5f } }); DressAll(b, outer, new Rng(os + 1), st with { Main = Surf.Accent, AltChance = 0, Bay = 0, Vent = 0 }, 16, of); DressAll(b, outer, new Rng(os + 2), st with { Main = Surf.Dark, Bay = 0 }, -60, -44);
                outer.Cap(b, false, Surf.Dark, Surf.Dark, (.2f, .3f)); b.At(V(0, -.3f, -59.4f), () => ShipParts.SlotThruster(b, 3.4f, 3.6f, 3.4f, 2)); ship.Socket("engine", V(0, -.3f, -62.8f), -Vector3.UnitZ, 1.7f); outer.Cap(b, true, Surf.Metal, Surf.Metal, (.2f, .05f));
                foreach (float z in new[] { 6f, -30f }) { float y = outer.Section(z)[0].Y; b.At(V(0, y - .1f, z), () => ShipParts.Turret(b, 3.2f, 2, Surf.Dark, .12f)); ship.Socket("turret", V(0, y + 1, z), Vector3.UnitZ, 3.2f); }
            });
            // Bridging wing, raked forward like the fighters'
            b.Blade(Surf.Hull, Vector3.UnitY, (V(6, .4f, 2), V(6, .4f, -42), 3.6f), (V(ox - 2, -.8f, 14), V(ox - 2, -.8f, -40), 2.4f));
            b.Beam(Surf.Accent, V(8.5f, 1.6f, 1), V(ox - 3.2f, .55f, 12), 1.6f, 1.3f, .2f);
            // Armoured cargo cells above and below the wing
            float cx = (9.5f + ox - 3.5f) / 2, cw = ox - 14.5f; var r = new Rng(pr);
            for (int i = 0; i < 3; i++)
                foreach (float s in new[] { 1f, -1f })
                {
                    float z = -31 + i * 13.2f; b.Tint = r.Range(.8f, 1.15f); bool dark = r.Chance(.35f);
                    b.With(Matrix4x4.CreateScale(1, s, 1) * Matrix4x4.CreateTranslation(cx, s > 0 ? 1.3f : -1.6f, z), () =>
                    {
                        var c = Hull.FromStations([-6, cw * .3f, 3.4f, cw * .46f, 2.4f, cw * .5f, 0], [-4.6f, cw * .34f, 4.2f, cw * .5f, 3, cw * .52f, 0], [4.6f, cw * .34f, 4.2f, cw * .5f, 3, cw * .52f, 0], [6, cw * .3f, 3.4f, cw * .46f, 2.4f, cw * .5f, 0]);
                        foreach (int band in new[] { Hull.Top, 0, 1 }) { void Side() { foreach (var q in c.Area(band, -6, 6).SplitZ(-4.6f, 4.6f)) q.Step(b, Surf.Dark, .12f, 0).Step(b, dark ? Surf.Dark : Surf.Hull, .2f, .2f).Fill(b, dark ? Surf.Dark : Surf.Hull); } if (band < 0) Side(); else b.Both(Side); }
                        c.Cap(b, false, Surf.Dark, Surf.Mech, (.15f, .1f)); c.Cap(b, true, Surf.Dark, Surf.Mech, (.15f, .1f));
                        b.Block(Surf.Accent, V(0, 4.2f, 0), cw * .5f, .35f, 1.4f, .1f); ship.Socket("cargo", V(0, 4.4f, 0), Vector3.UnitY, cw);
                    });
                    b.Tint = 1;
                }
            // Thrusters: two stacked inboard, one buried in each outrigger root
            b.At(V(5.0f, .6f, -43), () => ShipParts.SlotThruster(b, 7.4f, 6.4f, 7, 5)); ship.Socket("engine", V(5, .6f, -50), -Vector3.UnitZ, 3.5f);
            b.At(V(13.8f, -.2f, -39.5f), () => ShipParts.SlotThruster(b, 6.5f, 3.6f, 6, 4)); ship.Socket("engine", V(13.8f, -.2f, -45.5f), -Vector3.UnitZ, 2.4f);
            // Raked dorsal and ventral fins
            var n = Vector3.Normalize(V(1, -.35f, 0));
            b.Blade(Surf.Hull, n, (V(ox, 3.6f, -28), V(ox, 3.6f, -50), 1.3f), (V(ox + 5, 17, -50), V(ox + 5, 17, -62), .4f)); b.Blade(Surf.Accent, n, (V(ox + 5.05f, 17.2f, -49.8f), V(ox + 5.05f, 17.2f, -62.3f), .55f), (V(ox + 6.2f, 20.4f, -54), V(ox + 6.2f, 20.4f, -65), .2f));
            b.Blade(Surf.Dark, Vector3.Normalize(V(1, .4f, 0)), (V(ox, -5, -34), V(ox, -5, -50), 1), (V(ox + 3, -12.5f, -48), V(ox + 3, -12.5f, -56), .3f));
        });
        b.With(Matrix4x4.CreateTranslation(0, 8.3f, -27), () => Greebles.Patch(b, rng.Fork("spine"), 5.4f, 26, 2.4f));
        FlankMarking(b, hull, $"K-{seed % 90 + 10}", 30, 1.2f, 1.7f, .26f);
        ship.NavLights(V(ox + 6.2f, 20.4f, -59.5f), .5f);
        return ship;
    }

    // One big idea: a stacked blade. Upper and lower hulls clamp a lit machinery deck, and the upper one overbites.
    private ShipModel Dreadnought(ulong seed, Rng rng, Palette paint)
    {
        var ship = new ShipModel(new(Key, ShipClass.Warship, seed), "Last Word", paint, 42); var b = ship.Mesh;
        var st = Sleek with { Panel = 17, PlateHeight = .55f, Gap = .22f, BayDepth = 2.2f, Bay = .16f, Vent = .06f, Split = .55f };
        float nose = rng.Range(200, 235), low = rng.Range(140, 170), beam = rng.Range(42, 50);

        var upper = Hull.FromStations(
            [-150, 14, 22, beam * .62f, 15, beam * .8f, 6, beam * .72f, 3.5f],
            [-120, 17, 27, beam * .72f, 18, beam, 6.5f, beam * .86f, 3.5f],
            [-20, 13, 22, beam * .55f, 15, beam * .78f, 6, beam * .66f, 3.5f],
            [90, 7, 14, beam * .3f, 10, beam * .45f, 4.6f, beam * .36f, 3],
            [nose, .5f, 1.2f, 1.2f, .8f, 1.9f, -.6f, 1.2f, -1.6f]);
        var lower = Hull.FromStations(
            [-142, beam * .56f, -4, beam * .68f, -7, beam * .5f, -16, 9, -21],
            [-110, beam * .7f, -4, beam * .84f, -7.5f, beam * .6f, -20, 11, -27],
            [-10, beam * .5f, -4, beam * .62f, -7, beam * .42f, -17, 8, -23],
            [70, beam * .27f, -3.6f, beam * .34f, -5.6f, beam * .22f, -12, 4, -15.5f],
            [low, .6f, -4, 1.4f, -4.8f, .9f, -7, .4f, -8]);
        var core = Hull.FromStations([-146, beam * .5f, 4.5f, beam * .52f, 4.4f, beam * .52f, -5], [-115, beam * .74f, 4.5f, beam * .76f, 4.4f, beam * .76f, -5], [-15, beam * .5f, 4.5f, beam * .52f, 4.4f, beam * .52f, -5], [80, beam * .26f, 4, beam * .28f, 3.9f, beam * .28f, -4.6f], [low * .9f, 2, 2, 2.2f, 1.9f, 2.2f, -5]);

        ship.ReserveDecks(core, -4.4f, 3, -140, 110, 1.5f); ship.ReserveDecks(upper, 5.5f, 24, -145, 110, 2); ship.ReserveDecks(lower, -20, -7, -138, 80, 2);
        DressAll(b, upper, rng.Fork("upper"), st, upper.Z0, nose, new() { [0] = st with { Panel = 21, AltChance = .1f }, [Hull.Top] = st with { Bay = .4f } });
        DressAll(b, lower, rng.Fork("lower"), st with { AltChance = .12f }, lower.Z0, low);
        // The filling: solid machinery, broken by hangar mouths
        ulong ms = rng.Fork("mid").NextU64(); float hz = rng.Range(-52, -30);
        b.Both(() =>
        {
            var r = new Rng(ms); float z = -146;
            while (z < low * .8f)
            {
                bool hangar = z < hz && z + 11 >= hz; float l = hangar ? 34 : 11; var c = core.Area(1, z, z + l); z += l;
                if (!hangar) { Dressing.MachineBay(b, r, c, 3, Surf.Dark); continue; }
                core.Occupy(c); var lip = c.Step(b, Surf.Accent, 1.0f, 1.2f).Step(b, Surf.Dark, .8f, -9); lip.Fill(b, Surf.Mech);
                for (int i = 0; i < 5; i++) b.With(lip.Frame(.12f, (i + .5f) / 5), () => b.Block(Surf.LightWhite, V(0, 6, 0), .5f, .4f, 3.6f));
                for (int i = 0; i < 6; i++) b.With(lip.Frame(.5f, i / 5f), () => b.Block(Surf.Metal, V(0, 0, 0), 7, 5, .7f, .2f));
                ship.Socket("hangar", core.P(1, .5f, z - l / 2), Vector3.UnitX, 30);
            }
        });
        foreach (var h in new[] { upper, lower }) { h.Cap(b, false, Surf.Dark, Surf.Mech, (.06f, 1.2f), (.12f, -3)); h.Cap(b, true, Surf.Metal, Surf.Dark, (.2f, .5f)); }
        core.Cap(b, false, Surf.Dark, Surf.Mech, (.05f, 0)); core.Cap(b, true, Surf.Dark, Surf.Dark, (.05f, 0));
        ship.WindowRows(upper, rng.Fork("wu"), .8f, -140, 90, 2, .8f, .4f); ship.WindowRows(lower, rng.Fork("wl"), .8f, -130, 60, 2, .8f, .35f);

        // Prow colours and a spinal gun in the overbite
        b.Both(() => { foreach (float z in new[] { 128f, 137f, 146f }) foreach (int band in new[] { 0, 1 }) upper.Area(band, z, z + 4.5f).Step(b, Surf.Accent, .2f, .8f).Fill(b, Surf.Accent); });
        b.Cylinder(Surf.Metal, V(0, -1.4f, low * .8f), V(0, -1.4f, low + 22), 1.5f, 16); b.Cylinder(Surf.Dark, V(0, -1.4f, low + 16), V(0, -1.4f, low + 25), 2.1f, 16); ship.Socket("spinal_weapon", V(0, -1.4f, low + 25), Vector3.UnitZ, 2);

        // Terraced citadel raked forward, with swept command wings
        Hull[] tiers =
        [
            Hull.FromStations([-128, 13, 37, 20, 32, 24, 20], [-86, 12, 38, 19, 33, 22, 20], [-52, 6, 27, 11, 24, 15, 16]),
            Hull.FromStations([-122, 8, 50, 12.5f, 45, 15, 34], [-92, 8, 52, 12, 46.5f, 14, 34], [-76, 4, 41, 7, 39, 10, 32]),
            Hull.FromStations([-117, 4.6f, 65, 7, 61, 8.5f, 48], [-101, 5, 67, 8, 62, 8.5f, 48], [-91, 3.6f, 60, 6, 57.5f, 7.5f, 48]),
        ];
        for (int i = 0; i < 3; i++)
        {
            var t = tiers[i]; int first = ship.Decks.Count; float lowY = new[] { 26f, 38, 52 }[i], hiY = new[] { 37f, 51, 66 }[i];
            DressAll(b, t, rng.Fork("tier" + i), st with { Panel = 9 - i * 1.5f, PlateHeight = .35f, Gap = .15f, BayDepth = 1.1f, Bay = .25f }, t.Z0, t.Z1);
            t.Cap(b, false, Surf.Hull, Surf.Mech, (.1f, .6f), (.15f, -1)); t.Cap(b, true, Surf.Hull, Surf.Hull, (.1f, .4f));
            EndDetail(b, rng.Fork("tb" + i), V(0, (lowY + hiY) / 2, t.Z0), t.Section(t.Z0)[0].X * 2, (hiY - lowY) * .8f, 1.8f);
            ship.ReserveDecks(t, lowY, hiY, t.Z0 + 1, t.Z1 - 1, 1); ship.WindowRows(t, rng.Fork("tw" + i), .5f, t.Z0 + 2, t.Z1 - 2, 1.9f, .8f, .8f, d => d >= first);
        }
        for (int i = -3; i <= 3; i++) b.With(Shapes.Frame(V(i * 1.75f, 56.4f, -90.5f), V(0, -1, 0), V(0, 0, 1), V(-1, 0, 0)), () => ShipParts.Window(b, 1.55f, 1.3f, .35f));
        b.Both(() =>
        {
            b.Blade(Surf.Hull, Vector3.UnitY, (V(5, 61.5f, -99), V(5, 61.5f, -114), 2.4f), (V(24, 66, -88), V(24, 66, -97), .9f)); b.Blade(Surf.Accent, Vector3.UnitY, (V(24.1f, 66, -87.6f), V(24.1f, 66, -97.4f), 1.2f), (V(28, 67, -80), V(28, 67, -89), .4f));
            b.At(V(5, 66, -112), () => ShipParts.Mast(b, 17));
        });
        b.Blade(Surf.Hull, Vector3.UnitX, (V(0, 64, -103), V(0, 64, -117), 2.2f), (V(0, 84, -118), V(0, 84, -126), .7f));

        // Main battery on the spine, secondaries along the shoulders
        foreach (var (z, s) in new[] { (-32f, 13f), (2f, 12f), (34f, 10.5f) }) { float y = upper.Section(z)[0].Y; b.At(V(0, y - .5f, z), () => { b.Cylinder(Surf.Dark, V(0, -3, 0), V(0, .8f, 0), s * .68f, 24); b.At(V(0, .6f, 0), () => ShipParts.Turret(b, s, 3, Surf.Dark)); }); ship.Socket("turret", V(0, y + 3, z), Vector3.UnitZ, s); }
        b.Both(() =>
        {
            for (int i = 0; i < 6; i++) { float z = -112 + i * 26; b.With(upper.FrameAt(0, .62f, z, .4f), () => ShipParts.Turret(b, 5.5f, 2, Surf.Hull, .2f)); ship.Socket("turret", upper.P(0, .62f, z), Vector3.UnitY, 5.5f); }
            for (int i = 0; i < 4; i++) { float z = -96 + i * 30; b.With(lower.FrameAt(1, .55f, z, .4f), () => ShipParts.Turret(b, 4.6f, 2, Surf.Dark, .2f)); ship.Socket("point_defence", lower.P(1, .55f, z), Vector3.UnitX, 4.6f); }
        });
        // Ventral keel blade
        b.Blade(Surf.Hull, Vector3.UnitX, (V(0, -22, -70), V(0, -22, -136), 7), (V(0, -48, -104), V(0, -48, -142), 2)); b.Blade(Surf.Accent, Vector3.UnitX, (V(0, -48.2f, -103.6f), V(0, -48.2f, -142.4f), 2.6f), (V(0, -53, -112), V(0, -53, -146), 1));

        // Swept nacelles
        ulong ns = rng.Fork("nac").NextU64(); float nx = beam + 21;
        b.Both(() =>
        {
            b.Blade(Surf.Hull, Vector3.UnitY, (V(beam * .72f, 3, -84), V(beam * .72f, 3, -138), 7.5f), (V(nx - 3, -3, -104), V(nx - 3, -3, -150), 5));
            b.At(V(nx, -4, 0), () =>
            {
                var n = Hull.FromStations([-166, 5, 8.5f, 8.5f, 5.5f, 10, -.5f, 8, -6.5f, 4.5f, -9], [-146, 6, 10.5f, 9.8f, 7, 11.6f, -.5f, 9.2f, -7.8f, 5.4f, -10.8f], [-104, 4.6f, 8.6f, 8, 5.6f, 9.6f, -.5f, 7.6f, -6.4f, 4.2f, -8.8f], [-34, .4f, 0, .9f, -.6f, 1.4f, -1.6f, .9f, -2.6f, .4f, -3]);
                DressAll(b, n, new Rng(ns), st with { Panel = 14 }, n.Z0, n.Z1, new() { [2] = st with { Bay = .5f } }); n.Cap(b, false, Surf.Dark, Surf.Mech, (.06f, .8f), (.12f, -2)); n.Cap(b, true, Surf.Metal, Surf.Dark, (.2f, .3f));
                b.At(V(0, -.2f, -164), () => ShipParts.SlotThruster(b, 15, 13.5f, 15, 5)); ship.Socket("engine", V(0, 0, -179), -Vector3.UnitZ, 7);
            });
        });
        foreach (var (x, y, w, h) in new[] { (0f, 11f, 19f, 13f), (21f, 10f, 15f, 9f), (-21f, 10f, 15f, 9f), (11.5f, -11.5f, 17f, 10f), (-11.5f, -11.5f, 17f, 10f) }) { b.At(V(x, y, -143), () => ShipParts.SlotThruster(b, w, h, 20, 5)); ship.Socket("engine", V(x, y, -163), -Vector3.UnitZ, h / 2); }
        FlankMarking(b, upper, $"K-{seed % 90 + 10}", 62, 9.5f, 4.6f, .8f);
        ship.NavLights(V(nx + 11, -4, -140), 1.8f);
        return ship;
    }
}
