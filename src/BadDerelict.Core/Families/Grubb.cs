using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

/// <summary>
/// Grubb &amp; Daughters: working ships. Function hangs on the outside, nothing is hidden,
/// everything is thick, and asymmetry happens because that's where the crane fitted.
/// </summary>
public sealed partial class Grubb : Family
{
    public override string Key => "grubb";
    public override string Name => "Grubb & Daughters Haulage Yards";

    private static Palette Paint(Rng r)
    {
        uint hull = r.Pick(0xB9862Eu, 0xA84E24u, 0x9A9C90u, 0x5F7A72u);
        uint accent = hull switch { 0x9A9C90 => 0xC2571Au, 0x5F7A72 => 0xD9A32Bu, _ => 0xC9C3B2u };
        return new(new(Palette.Hex(hull), .1f, .55f, TexSet.Plating), new(Palette.Hex(accent), .1f, .55f, TexSet.Plating),
            new(new(.045f, .046f, .05f), .5f, .55f, TexSet.Plating), new(1f, .48f, .16f), new(3.2f, 2.0f, .95f));
    }

    private static readonly Style Rugged = new() { Panel = 4, Plate = 3, Flat = .6f, Bay = .35f, Vent = .15f, Hatch = .25f, PlateHeight = .16f, Gap = .07f, BayDepth = .7f, AltChance = .06f, TintSpread = .1f };

    public override ShipModel Build(ShipClass cls, ulong seed)
    {
        if (cls is ShipClass.Dropship or ShipClass.Vehicle) return Build(new ShipRecipe(Key, cls, seed));
        var rng = new Rng(seed).Fork(Key + cls);
        var paint = Paint(new Rng(seed).Fork(Key + "paint")) /* per fleet, not per ship */;
        return cls switch { ShipClass.Fighter => Gunship(seed, rng, paint), ShipClass.Freighter => Hauler(seed, rng, paint), _ => Breaker(seed, rng, paint) };
    }

    // One big idea: a forklift. Two armoured arms reach past a low glass cab, one oversized engine shoves from behind.
    private ShipModel Gunship(ulong seed, Rng rng, Palette paint)
    {
        var ship = new ShipModel(new(Key, ShipClass.Fighter, seed), "Mule", paint, 5); var b = ship.Mesh;
        var st = Rugged with { Panel = 1.5f, PlateHeight = .05f, Gap = .022f, BayDepth = .2f, Hatch = .1f };
        float arm = rng.Range(3.0f, 3.5f), reach = rng.Range(5.8f, 7.4f), er = rng.Range(1.45f, 1.7f);

        var body = Hull.FromStations(
            [-5.2f, 1.1f, 1.9f, 1.8f, 1.3f, 2.0f, -.5f, 1.1f, -1.3f],
            [-3.0f, 1.3f, 2.3f, 2.2f, 1.5f, 2.4f, -.7f, 1.3f, -1.5f],
            [0.4f, 1.2f, 2.1f, 2.0f, 1.2f, 2.3f, -.8f, 1.4f, -1.6f],
            [1.6f, 1.1f, 1.1f, 1.7f, .5f, 2.0f, -.8f, 1.3f, -1.6f],
            [4.2f, .8f, -.3f, 1.2f, -.55f, 1.35f, -1.1f, .9f, -1.5f]);
        DressAll(b, body, rng.Fork("body"), st, body.Z0, body.Z1, new() { [Hull.Top] = st with { Bay = 1.2f }, [1] = st with { Bay = .8f } });
        body.Cap(b, false, Surf.Dark, Surf.Mech, (.06f, .1f), (.12f, -.25f));
        body.Cap(b, true, Surf.Dark, Surf.Dark, (.1f, .12f), (.4f, .2f));
        // Chin sensor cluster
        b.At(V(0, -1.05f, 4.35f), () => { b.Cylinder(Surf.Mech, V(-.35f, 0, 0), V(-.35f, 0, .3f), .22f); b.Cylinder(Surf.LightWhite, V(-.35f, 0, .3f), V(-.35f, 0, .33f), .16f); b.Cylinder(Surf.Mech, V(.3f, 0, 0), V(.3f, 0, .22f), .3f); b.Cylinder(Surf.Glass, V(.3f, 0, .22f), V(.3f, 0, .26f), .24f); });

        // Greenhouse cab, stepped in front of the body
        var cab = Hull.FromStations(
            [0.2f, .75f, 2.25f, 1.15f, 1.7f, 1.35f, .3f],
            [1.5f, .75f, 2.2f, 1.15f, 1.65f, 1.35f, .3f],
            [2.7f, .7f, 1.65f, 1.05f, 1.1f, 1.2f, -.1f],
            [3.9f, .55f, .25f, .8f, -.1f, .95f, -.6f]);
        Canopy(b, cab, .16f, Surf.Dark);
        cab.Cap(b, true, Surf.Dark, Surf.Dark, (.2f, .05f));

        // Arms
        var pod = Hull.FromStations(
            [-3.4f, .35f, .55f, .6f, .3f, .6f, -.5f, .35f, -.75f],
            [-2.6f, .5f, .85f, .8f, .5f, .8f, -.7f, .45f, -1.0f],
            [2.4f, .5f, .8f, .78f, .5f, .78f, -.7f, .45f, -.95f],
            [3.2f, .36f, .5f, .55f, .3f, .55f, -.55f, .35f, -.7f],
            [reach, .3f, .38f, .45f, .22f, .45f, -.4f, .3f, -.5f]);
        var podStyle = st with { Main = Surf.Accent, Bay = .15f, Vent = 0 };
        ulong podSeed = rng.Fork("pod").NextU64();
        b.Both(() => b.At(V(arm, -.35f, 0), () =>
        {
            DressAll(b, pod, new Rng(podSeed), podStyle, -3.4f, 3.2f);
            DressAll(b, pod, new Rng(podSeed + 1), st with { Main = Surf.Dark, Bay = 0, Vent = .8f }, 3.2f, reach);
            pod.Cap(b, false, Surf.Dark, Surf.Dark, (.2f, 0), (.25f, -.15f));
            pod.Cap(b, true, Surf.Metal, Surf.Dark, (.12f, .08f), (.3f, .08f), (.32f, -.3f));
            // Twin autocannon through the claw
            foreach (float y in new[] { -.18f, .16f }) { b.Cylinder(Surf.Metal, V(0, y, reach - .3f), V(0, y, reach + 1.3f), .085f); b.Cylinder(Surf.Dark, V(0, y, reach + 1.1f), V(0, y, reach + 1.5f), .13f); }
            ship.Socket("weapon", V(0, 0, reach + 1.5f), Vector3.UnitZ, .3f);
            // Ammo drum and shoulder strut
            b.Cylinder(Surf.Mech, V(.2f, .75f, -.9f), V(.2f, .75f, .7f), .42f, 16);
            foreach (float z in new[] { -.6f, .4f }) b.Beam(Surf.Accent, V(.2f, .75f, z - .08f), V(.2f, .75f, z + .08f), .95f, .95f, .25f);
            b.At(V(.1f, 0, -3.5f), () => ShipParts.Bell(b, .42f, .7f, 16));
            ship.Socket("engine", V(.1f, 0, -4.2f), -Vector3.UnitZ, .42f);
            // Skid
            b.Beam(Surf.Dark, V(0, -1.55f, -1.8f), V(0, -1.5f, 2.2f), .28f, .12f);
            foreach (float z in new[] { -1.2f, 1.5f }) b.Beam(Surf.Metal, V(0, -.8f, z), V(0, -1.55f, z + .2f), .14f, .14f);
        }));
        b.Both(() =>
        {
            foreach (float z in new[] { -2.2f, .4f }) b.Beam(Surf.Dark, V(1.6f, .1f, z), V(arm - .4f, -.1f, z), .5f, .95f, .2f);
            b.Cylinder(Surf.Metal, V(1.9f, .75f, -.9f), V(arm - .2f, .25f, -.9f), .12f);
            b.Pipe(Surf.Metal, [V(1.9f, -.3f, -1.4f), V(2.4f, -.75f, -1.4f), V(arm - .5f, -.75f, -1.4f)], .07f);
        });

        // The engine: a caged turbine that is plainly too big
        b.At(V(0, .45f, -4.6f), () =>
        {
            b.SmoothDegrees = 35;
            b.Lathe(i => i is 2 or 6 ? Surf.Accent : i is 3 or 5 ? Surf.Dark : Surf.Metal, [new(er * .7f, -2.4f), new(er * 1.05f, -2.3f), new(er * 1.12f, -2.0f), new(er * 1.12f, -1.5f), new(er * 1.0f, -1.45f), new(er * 1.0f, -.7f), new(er * 1.15f, -.65f), new(er * 1.15f, .3f), new(er * .8f, .6f)], 24);
            for (int i = 0; i < 12; i++) b.With(Matrix4x4.CreateRotationZ(MathF.Tau * i / 12), () => { b.Block(i % 3 == 0 ? Surf.Accent : Surf.Mech, V(0, er * .96f, -1.08f), er * .3f, er * .15f, .75f, .04f); });
            b.At(V(0, 0, -2.3f), () => ShipParts.Bell(b, er, 1.7f));
            ship.Socket("engine", V(0, 0, -4), -Vector3.UnitZ, er);
        });
        b.At(V(0, 2.2f, -2.2f), () => { b.Block(Surf.Mech, Vector3.Zero, 1.5f, .5f, 2.2f, .12f); Greebles.Patch(b, rng.Fork("top"), 1.9f, 2.6f, .8f); });
        b.At(V(-.8f, 2.3f, -3.2f), () => ShipParts.Mast(b, 1.8f));
        // Down-swept radiators
        b.Both(() => b.Blade(Surf.Dark, Vector3.Normalize(V(.6f, 1, 0)), (V(1.7f, -.9f, -2.2f), V(1.7f, -.9f, -5.0f), .16f), (V(3.6f, -2.3f, -3.9f), V(3.6f, -2.3f, -5.8f), .08f)));
        b.Both(() => b.At(V(arm, -.35f, 0), () => b.With(pod.FrameAt(1, .5f, -.2f, .06f), () => ShipParts.Marking(b, $"{seed % 90 + 10}", .75f, Surf.Dark))));
        ship.NavLights(V(arm + .85f, .1f, 1.8f), .14f);
        ship.Socket("cockpit", V(0, 1.1f, 1.6f), Vector3.UnitZ, 1);
        return ship;
    }

    // One big idea: hammerhead. A wide command module drags a bare spine full of containers, pushed by a lump of engine.
    private ShipModel Hauler(ulong seed, Rng rng, Palette paint)
    {
        var ship = new ShipModel(new(Key, ShipClass.Freighter, seed), "Overtime", paint, 14); var b = ship.Mesh;
        var st = Rugged with { Panel = 4.2f, BayDepth = .6f };
        int bays = rng.Int(3, 4); float bayLen = 13, front = bays * bayLen / 2, back = -front;

        // Spine with service deck
        ShipParts.Truss(b, V(0, 0, back - 2), V(0, 0, front + 2), 4.6f, .32f);
        b.Beam(Surf.Dark, V(0, 0, back - 2), V(0, 0, front + 2), 2.6f, 2.6f, .25f);
        foreach (float x in new[] { -.9f, -.3f, .5f }) b.Cylinder(x > 0 ? Surf.Accent : Surf.Metal, V(x, 2.75f, back - 4), V(x, 2.75f, front + 3), .22f, 8);

        // Containers, clamped two per side; an empty slot now and then because somebody got paid
        var cr = rng.Fork("cargo");
        for (int i = 0; i < bays; i++)
        {
            float z = back + (i + .5f) * bayLen;
            foreach (float zz in new[] { z - bayLen / 2 + .3f, z + bayLen / 2 - .3f })
            {
                b.Beam(Surf.Hull, V(-9.6f, 0, zz), V(9.6f, 0, zz), .55f, 1.3f);
                b.Both(() => { b.Beam(Surf.Hull, V(9.4f, -4.4f, zz), V(9.4f, 4.4f, zz), .55f, .6f); b.Beam(Surf.Metal, V(2.2f, 2, zz), V(9.2f, 4.1f, zz), .3f, .3f); b.Beam(Surf.Metal, V(2.2f, -2, zz), V(9.2f, -4.1f, zz), .3f, .3f); });
            }
            foreach (float sx in new[] { -1f, 1f })
                foreach (float y in new[] { -2.15f, 2.15f })
                {
                    if (cr.Chance(.12f)) continue;
                    b.Tint = cr.Range(.75f, 1.2f);
                    b.At(V(sx * 5.95f, y, z), () => ShipParts.Container(b, cr.Pick(Surf.Accent, Surf.Hull, Surf.Hull, Surf.Metal, Surf.Dark), 6.0f, 3.9f, 11.6f));
                    b.Tint = 1;
                    ship.Socket("cargo", V(sx * 9, y, z), V(sx, 0, 0), 4);
                }
        }

        // Hammerhead
        float hz = front + 1.5f, hw = rng.Range(13.5f, 16f);
        var head = Hull.FromStations(
            [hz, 6, 5.1f, hw - 3.5f, 4.5f, hw - 2.5f, .8f, hw - 3, -3.3f, 6, -4.6f],
            [hz + 5, 7.5f, 5.2f, hw - 1.5f, 4.6f, hw, 1.0f, hw - 1f, -3.4f, 7f, -4.8f],
            [hz + 15, 7.5f, 5.1f, hw - 1.5f, 4.3f, hw, .8f, hw - 1f, -3.4f, 7f, -4.8f],
            [hz + 20, 6.5f, 2.2f, hw - 3f, 1.6f, hw - 1.6f, 0f, hw - 2.6f, -2.8f, 6f, -4.0f]);
        ship.ReserveDecks(head, -2.2f, 5, hz, hz + 20);
        DressAll(b, head, rng.Fork("head"), st, head.Z0, head.Z1, new() { [Hull.Bottom] = st with { Bay = 1.6f }, [1] = st with { Bay = 0, Vent = 0 }, [2] = st with { Bay = .1f } });
        head.Cap(b, false, Surf.Dark, Surf.Mech, (.08f, .3f), (.14f, -.5f));
        head.Cap(b, true, Surf.Hull, Surf.Mech, (.1f, .5f), (.2f, .5f), (.24f, -.8f));
        b.At(V(0, -.6f, hz + 19.4f), () => b.With(Matrix4x4.CreateRotationX(MathF.PI / 2), () => Greebles.Patch(b, rng.Fork("nose"), 14, 2.6f, 1.2f)));
        ship.WindowRows(head, rng.Fork("win"), .24f, hz, hz + 20, 1.5f, .8f, .8f);
        // Bumper teeth and working lights
        for (int i = -2; i <= 2; i++) b.Beam(Surf.Accent, V(i * 4.2f, -2.9f, hz + 18.5f), V(i * 4.2f, -2.2f, hz + 22), 1.1f, 1.5f, .25f);
        b.Both(() => { foreach (float x in new[] { 5.5f, 6.7f }) { b.Cylinder(Surf.Dark, V(x, 1.35f, hz + 19.5f), V(x, 1.3f, hz + 20.7f), .5f); b.Cylinder(Surf.LightWhite, V(x, 1.3f, hz + 20.7f), V(x, 1.3f, hz + 20.75f), .38f); } });

        // Offset bridge
        float side = rng.Chance(.5f) ? 1 : -1, bx = side * 6.5f;
        b.At(V(bx, 0, 0), () =>
        {
            var tower = Hull.FromStations([hz + 1.5f, 4.0f, 11.2f, 4.9f, 10.4f, 5.3f, 8.0f, 4.8f, 3.2f], [hz + 10.5f, 4.4f, 11.4f, 5.3f, 10.6f, 5.7f, 7.8f, 5.0f, 3.2f], [hz + 14, 4.0f, 10.7f, 4.9f, 10.2f, 5.4f, 7.5f, 4.8f, 3.2f]);
            DressAll(b, tower, rng.Fork("tower"), st with { Panel = 2.6f, PlateHeight = .1f, BayDepth = .35f }, tower.Z0, tower.Z1);
            tower.Cap(b, false, Surf.Hull, Surf.Mech, (.12f, .2f), (.16f, -.3f)); tower.Cap(b, true, Surf.Hull, Surf.Hull, (.05f, .15f)); EndDetail(b, rng.Fork("towerback"), V(0, 7.8f, hz + 1.6f), 7.4f, 4.8f, .7f);
            // Wrap-round bridge glazing
            for (int i = -3; i <= 3; i++) b.With(Shapes.Frame(V(i * 1.25f, 9.0f, hz + 14.12f), V(0, -1, 0), V(0, 0, 1), V(-1, 0, 0)), () => ShipParts.Window(b, 1.1f, 1.3f, .15f));
            b.Both(() => { for (int i = 0; i < 5; i++) b.With(tower.FrameAt(1, .55f, hz + 11.6f - i * 1.7f, .05f), () => { ShipParts.Window(b, 1.3f, 1.1f, .15f); ship.Openings.Add(new(-1, b.ToShip(Vector3.Zero), b.DirToShip(Vector3.UnitY), 1.3f, 1.1f)); }); });
            b.Block(Surf.Accent, V(0, 11.2f, hz + 6.5f), 7, .5f, 7, .2f);
            b.At(V(-1.2f, 11.6f, hz + 3.4f), () => ShipParts.Mast(b, 7)); b.At(V(1.3f, 11.6f, hz + 6), () => ShipParts.Dish(b, 1.7f));
        });
        b.At(V(-bx, 4.9f, hz + 6.5f), () => { b.Block(Surf.Mech, Vector3.Zero, 7, .8f, 7, .2f); Greebles.Patch(b, rng.Fork("roof"), 7.5f, 8, 2.6f); });
        b.Both(() => { b.Cylinder(Surf.Dark, V(hw - .6f, -.6f, hz + 8.5f), V(hw + 1.1f, -.6f, hz + 8.5f), 1.7f, 20); b.Cylinder(Surf.Accent, V(hw + 1.1f, -.6f, hz + 8.5f), V(hw + 1.4f, -.6f, hz + 8.5f), 1.35f, 20); ship.Socket("docking", V(hw + 1.4f, -.6f, hz + 8.5f), Vector3.UnitX, 1.35f); });

        // Tanks cradled in the waist, plumbed into the drive
        float tz = back - 7;
        b.Both(() =>
        {
            foreach (float y in new[] { -4.2f, 4.2f })
            {
                b.Tank(Surf.Accent, V(5.4f, y, tz - 6.5f), V(5.4f, y, tz + 6.2f), 3.7f, 24);
                foreach (float z in new[] { tz - 2.6f, tz + 2.4f }) b.At(V(5.4f, y, z), () => b.ArcBand(Surf.Dark, 3.75f, .35f, .8f, 0, 360, 24));
                b.Pipe(Surf.Metal, [V(5.4f, y, tz + 6), V(5.4f, y, tz + 6.8f), V(2, y * .5f, tz + 6.8f)], .3f);
            }
            b.Beam(Surf.Dark, V(1, 0, tz), V(5, 0, tz), 1.5f, 3);
        });
        b.Beam(Surf.Dark, V(0, 0, tz - 8), V(0, 0, tz + 7), 5, 5, .2f);

        // Drive block
        float e1 = tz - 5.5f, e0 = e1 - 23;
        var drive = Hull.FromStations(
            [e0, 5.5f, 6.8f, 9.5f, 4.8f, 10.5f, 0, 9.0f, -5.6f, 5.0f, -7.0f],
            [e0 + 5, 6.5f, 8.6f, 11.2f, 6.2f, 12.2f, .3f, 10.5f, -6.6f, 5.8f, -8.4f],
            [e0 + 16, 6.5f, 8.6f, 11.2f, 6.2f, 12.2f, .3f, 10.5f, -6.6f, 5.8f, -8.4f],
            [e1, 4.5f, 6.0f, 8.0f, 4.4f, 8.8f, 0, 7.6f, -4.8f, 4.2f, -6.0f]);
        DressAll(b, drive, rng.Fork("drive"), st, e0, e1, new() { [0] = st with { Vent = 1.5f }, [2] = st with { Bay = 1.4f, Panel = 5.5f }, [Hull.Top] = st with { Bay = 1.5f } });
        drive.Cap(b, false, Surf.Dark, Surf.Mech, (.05f, .5f), (.12f, -1.2f)); drive.Cap(b, true, Surf.Dark, Surf.Mech, (.1f, .3f), (.15f, -.5f));
        EndDetail(b, rng.Fork("stern"), V(0, .8f, e0 + .7f), 16, 11, 1.4f);
        b.At(V(0, 0, e0 + 1), () =>
        {
            foreach (var (x, y, r) in new[] { (0f, 0f, 4.1f), (6.4f, 1.6f, 2.3f), (-6.4f, 1.6f, 2.3f), (5.0f, -4.4f, 1.4f), (-5.0f, -4.4f, 1.4f), (0f, 5.5f, .9f) })
            {
                b.Cylinder(Surf.Mech, V(x, y, -1.2f), V(x, y, 1), r * .85f, 20);
                b.At(V(x, y, -1), () => ShipParts.Bell(b, r, r * 1.75f)); ship.Socket("engine", V(x, y, -1 - r * 1.75f), -Vector3.UnitZ, r);
            }
        });
        paint.WithWalls(0xB3A27C, 0x4A4238, 0x6A3420);
        ship.InteriorPlan = () => { var m = new Interiors.Planner(ship, new Rng(seed).Fork("plan"), [head, drive], .8f, .75f).Hammerhead(hz, bx, e0 + 4, e1 - 5.6f); m.LampColor = V(1, .8f, .55f); return m; };
        // Tall radiator sails, the ship's flag
        b.Both(() =>
        {
            var n = Vector3.Normalize(V(1, -.42f, 0));
            b.Blade(Surf.Dark, n, (V(5.5f, 7.5f, e0 + 18), V(5.5f, 7.5f, e0 + 4), .7f), (V(9.8f, 17.5f, e0 + 13), V(9.8f, 17.5f, e0 + 1), .4f));
            for (int i = 0; i < 7; i++) { float t = (i + .5f) / 7, z0 = float.Lerp(e0 + 17, e0 + 5, t), z1 = float.Lerp(e0 + 12.4f, e0 + 1.8f, t); b.Beam(i % 3 == 2 ? Surf.Accent : Surf.Metal, V(5.9f, 8.2f, z0), V(9.6f, 17.0f, z1), 1.05f, .5f, .1f); }
            b.Beam(Surf.Hull, V(9.8f, 17.5f, e0 + .5f), V(9.8f, 17.5f, e0 + 13.6f), .9f, .9f, .25f);
        });
        b.Pipe(Surf.Metal, [V(2.8f, 5, tz), V(2.8f, 9.4f, e1 - 2), V(2.8f, 9.4f, e0 + 6), V(2.8f, 7, e0 + 1)], .45f, 8);
        b.Pipe(Surf.Metal, [V(4.0f, 5, tz), V(4.0f, 9.3f, e1 - 3), V(4.0f, 9.3f, e0 + 9)], .3f, 8);
        FlankMarking(b, drive, $"G-{seed % 90 + 10}", e0 + 10.5f, 3.6f, 2.6f, .2f);
        b.Both(() => { foreach (float z in new[] { hz + 3f, e0 + 14 }) b.With((z > 0 ? head : drive).FrameAt(0, .75f, z, .15f), () => ShipParts.RcsBlock(b, 1.5f)); });
        ship.NavLights(V(hw + .1f, 1.0f, hz + 5.5f), .5f);
        return ship;
    }

    // One big idea: jaws. Two slab prows grip an exposed mass driver; armour hangs off the frame on struts.
    private ShipModel Breaker(ulong seed, Rng rng, Palette paint)
    {
        var ship = new ShipModel(new(Key, ShipClass.Warship, seed), "Severance Package", paint, 34); var b = ship.Mesh;
        var st = Rugged with { Panel = 11, PlateHeight = .45f, Gap = .2f, BayDepth = 1.7f, Bay = .5f, Hatch = .1f, AltChance = .2f };
        float gap = rng.Range(9.5f, 12.5f), jaw = rng.Range(118, 134);

        var core = Hull.FromStations(
            [-92, 12, 17, 22, 12, 24, 0, 19, -13, 10, -17],
            [-70, 14, 21, 25, 14, 27, 0, 22, -15, 11, -20],
            [-10, 14, 19, 24, 12, 26, -1, 21, -14, 11, -19],
            [28, 11, 13, 19, 9, 21, -1, 17, -11, 9, -15],
            [38, 8, 8, 13, 6, 15, -1, 12, -8, 7, -10]);
        ship.ReserveDecks(core, -13, 17, -88, 34, 1.5f);
        DressAll(b, core, rng.Fork("core"), st, core.Z0, core.Z1, new() { [2] = st with { Bay = 1.6f, Panel = 13 }, [1] = st with { Bay = .7f }, [Hull.Top] = st with { Bay = 1.2f } });
        core.Cap(b, false, Surf.Dark, Surf.Mech, (.05f, 1.5f), (.12f, -3)); core.Cap(b, true, Surf.Dark, Surf.Mech, (.1f, 1), (.2f, -1));
        ship.WindowRows(core, rng.Fork("win"), .6f, -86, 26, 1.7f, .9f, .45f);

        // Jaws, built once and mirrored about the centreline
        var j = Hull.FromStations(
            [2, 4, 12, 7, 9, 8, 0, 7, -10, 4, -13],
            [22, 5.5f, 15, 9.5f, 11, 10.5f, 0, 9, -12, 5, -16],
            [70, 5, 13.5f, 8.5f, 10, 9.5f, -.5f, 8, -11, 4.5f, -14.5f],
            [jaw - 22, 4.5f, 11, 7.5f, 8, 8.2f, -1, 7, -9.5f, 4, -12.5f],
            [jaw, 1.6f, 3.5f, 2.6f, 2, 3f, -2.5f, 2.4f, -7, 1.4f, -9]);
        float jx = gap + 9.5f; ulong js = rng.Fork("jaw").NextU64();
        b.Both(() => b.At(V(jx, 0, 0), () =>
        {
            DressAll(b, j, new Rng(js), st with { Bay = .25f }, 2, jaw - 22, new() { [1] = st with { Bay = .1f, Panel = 14 } });
            DressAll(b, j, new Rng(js + 1), st with { Bay = 0, Vent = 0, Hatch = 0, AltChance = 0, Main = Surf.Accent, PlateHeight = .8f }, jaw - 22, jaw);
            j.Cap(b, false, Surf.Dark, Surf.Mech, (.1f, .5f)); j.Cap(b, true, Surf.Metal, Surf.Dark, (.2f, .8f), (.5f, .8f));
            // Stand-off armour skirt
            for (int i = 0; i < 4; i++)
            {
                float z0 = 14 + i * 21, z1 = z0 + 19, x = 13.2f - i * .45f, drop = i * .7f;
                foreach (float z in new[] { z0 + 4, z1 - 4 }) foreach (float y in new[] { -4f, 5f }) b.Beam(Surf.Metal, V(8, y * .8f, z), V(x, y, z), .9f, .9f);
                b.With(Matrix4x4.CreateRotationZ(-.06f), () =>
                {
                    Vector2[] o = [new(x - .8f, 9 - drop), new(x + .2f, 9.4f - drop), new(x + 1.5f, 5 - drop), new(x + 1.5f, -5 + drop), new(x + .2f, -9.6f + drop), new(x - .8f, -9.2f + drop)];
                    b.Extrude(i % 2 == 1 ? Surf.Accent : Surf.Hull, o, z0, z1);
                    for (int k = 0; k < 3; k++) b.Beam(Surf.Dark, V(x + 1.45f, 0, z0 + 3 + k * 6.4f), V(x + 1.45f, 0, z0 + 3.9f + k * 6.4f), .7f, 9 - drop, .1f);
                    for (int k = 0; k < 2; k++) b.Block(Surf.Mech, V(x - .2f, 9.0f - drop, z0 + 5 + k * 8), 1.2f, 1.0f, 4, .2f);
                });
            }
        }));

        // Mass driver
        float mz = jaw - 14;
        b.Cylinder(Surf.Dark, V(0, 0, 30), V(0, 0, mz), 2.6f, 16);
        foreach (float a in new[] { 0f, 90, 180, 270 }) { float r = a * MathF.PI / 180; var p = V(MathF.Sin(r) * 3.6f, MathF.Cos(r) * 3.6f, 0); b.Beam(Surf.Metal, p + V(0, 0, 32), p + V(0, 0, mz - 2), .9f, .9f); }
        int coils = (int)((mz - 40) / 9);
        for (int i = 0; i < coils; i++) b.At(V(0, 0, 40 + i * 9), () => { b.ArcBand(i % 3 == 1 ? Surf.Accent : Surf.Mech, 4.6f, 2.0f, 3.2f, 0, 360, 16); b.ArcBand(Surf.GlowSoft, 4.75f, 1.9f, .5f, 0, 360, 16); b.Both(() => b.Beam(Surf.Dark, V(5, 0, 0), V(gap + 2, 0, 0), 2, 3.4f)); });
        b.At(V(0, 0, mz), () => { b.Lathe(i => i > 3 ? Surf.Glow : Surf.Metal, [new(2.4f, -3), new(4.2f, -2), new(4.4f, 2), new(2.2f, 2.4f), new(1.9f, -.6f), new(0, -.8f)], 20); });
        ship.Socket("spinal_weapon", V(0, 0, mz + 2.5f), Vector3.UnitZ, 4);

        // Stepped citadel, off-centre
        float side = rng.Chance(.5f) ? 1 : -1;
        b.At(V(side * 5, 0, 0), () =>
        {
            var t1 = Hull.FromStations([-74, 9, 31, 12, 28, 13, 17], [-38, 10, 32, 13, 29, 14, 17], [-26, 8, 27, 11, 25, 13, 16]);
            var t2 = Hull.FromStations([-68, 5, 43, 7, 41, 8, 30], [-50, 6, 45, 8.5f, 42.5f, 9, 30], [-44, 5, 42, 7.5f, 40, 8.5f, 30]);
            foreach (var t in new[] { t1, t2 })
            {
                DressAll(b, t, rng.Fork("cit" + t.Z0), st with { Panel = 7, PlateHeight = .3f, BayDepth = 1f, Bay = .8f }, t.Z0, t.Z1);
                t.Cap(b, false, Surf.Hull, Surf.Mech, (.1f, .5f), (.15f, -.7f)); t.Cap(b, true, Surf.Hull, Surf.Hull, (.08f, .4f));
                EndDetail(b, rng.Fork("citback" + t.Z0), V(0, (t.Section(t.Z0)[0].Y + t.Section(t.Z0)[^1].Y) / 2, t.Z0 + .2f), t.Section(t.Z0)[0].X * 2, 9, 1.4f);
            }
            ship.ReserveDecks(t1, 18, 28, -73, -27, .8f); ship.ReserveDecks(t2, 31, 42, -67, -45, .8f);
            ship.WindowRows(t1, rng.Fork("w1"), .4f, -72, -28, 1.5f, .9f, .85f, d => ship.Decks[d].FloorY is > 17.5f and < 28);
            ship.WindowRows(t2, rng.Fork("w2"), .4f, -67, -45, 1.5f, .9f, .85f, d => ship.Decks[d].FloorY > 30);
            for (int i = -4; i <= 4; i++) b.With(Shapes.Frame(V(i * 1.5f, 39.2f, -43.5f), V(0, -1, 0), V(0, 0, 1), V(-1, 0, 0)), () => ShipParts.Window(b, 1.3f, 1.4f, .3f));
            b.At(V(-3, 44, -58), () => ShipParts.Mast(b, 22)); b.At(V(3.5f, 43.5f, -56), () => ShipParts.Dish(b, 5));
            b.At(V(0, 31.8f, -33), () => ShipParts.Turret(b, 8, 2, Surf.Accent));
            ship.Socket("turret", V(0, 34, -33), Vector3.UnitZ, 8);
        });
        b.At(V(-side * 13, 20, -50), () => { Greebles.Patch(b, rng.Fork("deckgear"), 15, 44, 5); });

        // Guns: superfiring line forward, flank batteries
        foreach (var (z, y) in new[] { (-8f, 19.2f), (12f, 16.4f) }) { b.At(V(0, y, z), () => { b.Cylinder(Surf.Dark, V(0, -4, 0), V(0, .4f, 0), 6.4f, 20); ShipParts.Turret(b, 10, 3, Surf.Accent); }); ship.Socket("turret", V(0, y + 2, z), Vector3.UnitZ, 10); }
        b.Both(() =>
        {
            foreach (float z in new[] { 34f, 62f }) { b.At(V(jx, j.Section(z)[0].Y - .2f, z), () => ShipParts.Turret(b, 6.5f, 2, Surf.Hull)); ship.Socket("turret", V(jx, 15, z), Vector3.UnitZ, 6.5f); }
            for (int i = 0; i < 5; i++) { float z = -78 + i * 14; b.With(core.FrameAt(0, .7f, z, .4f), () => ShipParts.Turret(b, 4, 2, Surf.Hull, .25f)); ship.Socket("point_defence", core.P(0, .7f, z), Vector3.UnitX, 4); }
        });

        // Drive section with outboard engine pods
        ulong ps = rng.Fork("pods").NextU64();
        b.Both(() => b.At(V(33, -2, 0), () =>
        {
            var p = Hull.FromStations([-116, 5, 9, 8.5f, 6, 9, -6, 5, -9], [-106, 6.5f, 11.5f, 10.5f, 8, 11, -8, 6.5f, -11.5f], [-72, 6.5f, 11.5f, 10.5f, 8, 11, -8, 6.5f, -11.5f], [-56, 3, 6, 6, 4, 6.5f, -4, 3.5f, -6]);
            DressAll(b, p, new Rng(ps), st with { Bay = .8f, Vent = .6f }, p.Z0, p.Z1);
            p.Cap(b, false, Surf.Dark, Surf.Mech, (.06f, 1), (.14f, -2)); p.Cap(b, true, Surf.Metal, Surf.Dark, (.15f, 1), (.2f, -2));
            b.At(V(0, 0, -115), () => ShipParts.Bell(b, 7.6f, 14)); ship.Socket("engine", V(0, 0, -129), -Vector3.UnitZ, 7.6f);
            foreach (float z in new[] { -100f, -76f }) { b.Beam(Surf.Dark, V(-16, 0, z), V(-7, 0, z), 8, 9, .2f); b.Pipe(Surf.Metal, [V(-14, 9, z + 5), V(-10, 13.5f, z + 5), V(-4, 13.5f, z + 5), V(0, 10.5f, z + 5)], 1.0f, 8); }
        }));
        EndDetail(b, rng.Fork("stern"), V(0, 0, -90.4f), 36, 26, 2.6f);
        foreach (var (x, y, r) in new[] { (9.5f, 6f, 6.6f), (-9.5f, 6f, 6.6f), (0f, -8.5f, 5.4f) }) { b.At(V(x, y, -92), () => { b.Cylinder(Surf.Mech, V(0, 0, -3), V(0, 0, 3), r * .85f, 24); b.At(V(0, 0, -2.5f), () => ShipParts.Bell(b, r, r * 1.8f)); }); ship.Socket("engine", V(x, y, -93 - r * 1.8f), -Vector3.UnitZ, r); }
        FlankMarking(b, core, $"G-{seed % 90 + 10}", -14, 5, 9, .7f);
        ship.NavLights(V(45, 4, -80), 1.4f);
        return ship;
    }
}
