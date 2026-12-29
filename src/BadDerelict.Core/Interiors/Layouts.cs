using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;

namespace BadDerelict.Core.Interiors;

/// <summary>One method per kind of ship. Each starts from the hull's own numbers and works outward from its shafts.</summary>
public sealed partial class Planner
{
    private const float corrOut = NarrowX + Gap + CorrW;
    private static readonly Vector3 X = Vector3.UnitX, Z = Vector3.UnitZ;

    /// <summary>The longest stretch of a deck that still fits both corridors.</summary>
    private (float a, float e) Fit(float y, float a, float e)
    {
        while (a < e - 8 && Half(y, y + Head, a, a + 2) < corrOut) a += 1; while (e > a + 8 && Half(y, y + Head, e - 2, e) < corrOut) e -= 1;
        return (a, e);
    }

    private InteriorModel Finish(Room bridge) { m.Start = new(bridge.Box.Centre.X, bridge.Floor, bridge.Box.Min.Z + 2); Windows(); return m; }

    /// <summary>Long-haul bulk carrier: working halls the length of the keel, three crew decks on top, bridge in the brow.</summary>
    public InteriorModel Freighter(float bow, float low, float[] crew)
    {
        // Working level: engine room | aft strip | two holds | forward strip | loading bay
        float mezz = low + 2 * Pitch, tall = 9, eng0 = -90, s0 = -61.8f, h0 = s0 + Strip + Gap, s1 = bow - rng.Range(46, 50), h1 = s1 - Gap, bay0 = s1 + Strip + Gap, bay1 = bow - 17, mid = (h0 + h1) / 2 + rng.Range(-6, 6);
        float wE = Half(low, low + tall, eng0, s0 - Gap), wH = MathF.Min(Half(low, low + tall, h0, h1), 13), wB = MathF.Min(Half(low, low + tall, bay0, bay1), 12.5f);
        var engine = Add("engine room", -wE, wE, low, tall, eng0, s0 - Gap);
        var holdA = Add("cargo hold", -wH, wH, low, tall, h0, mid - Gap / 2); var holdB = Add("cargo hold", -wH, wH, low, tall, mid + Gap / 2, h1);
        var bay = Add("loading bay", -wB, wB, low, tall, bay0, bay1);
        var z = Z;
        Connect(holdA, holdB, new(0, low, mid), z, 4.4f, 4.2f, true);
        foreach (float sx in new[] { -1f, 1f }) Connect(holdA, holdB, new(sx * (wH - .75f), mezz, mid), z, 1.0f, 2.05f, false);

        var aft = Shafts(s0, low, crew.Where(y => Fits(y, s0)).Max()); var fwd = Shafts(s1, low, crew.Max());
        // Aft strip: lobby below, gallery above
        var lob0 = Add("lobby", -4, 9, low, Head, s0, s0 + Strip); ShaftDoors(aft, lob0, low, false);
        Connect(engine, lob0, new(2, low, s0 - Gap / 2), z, 1.8f); Connect(lob0, holdA, new(2, low, h0 - Gap / 2), z, 1.8f);
        var gal0 = Add("lobby", -4, 4, mezz, Head, s0, s0 + Strip); ShaftDoors(aft, gal0, mezz, false);
        Connect(engine, gal0, new(1, mezz, s0 - Gap / 2), z); Connect(gal0, holdA, new(1, mezz, h0 - Gap / 2), z);
        // Forward strip: foot lobby and a drive-through for cargo
        var lob1 = Add("lobby", -4, -.4f, low, Head, s1, s1 + Strip); ShaftDoors(fwd, lob1, low, false);
        Connect(holdB, lob1, new(-2.2f, low, h1 + Gap / 2), z); Connect(lob1, bay, new(-2.2f, low, bay0 - Gap / 2), z);
        var pass = Add("cargo passage", -.2f, 9, low, 5.4f, s1, s1 + Strip); Connect(holdB, pass, new(4.4f, low, h1 + Gap / 2), z, 5, 4.2f); Connect(pass, bay, new(4.4f, low, bay0 - Gap / 2), z, 5, 4.2f);
        var gal1 = Add("lobby", -4, 4, mezz, Head, s1, s1 + Strip); ShaftDoors(fwd, gal1, mezz, false); Connect(holdB, gal1, new(1, mezz, h1 + Gap / 2), z);

        // Crew decks, top one ending in the bridge
        for (int i = 0; i < crew.Length; i++)
        {
            bool top = i == crew.Length - 1; float y = crew[i]; var (a, e) = Fit(y, i == 0 ? -93 : bow - (top ? rng.Range(60, 68) : rng.Range(74, 86)), top ? bow - 8.2f : bow - 12);
            CrewDeck("deck" + i, top ? Role.Officers : i == 0 ? Role.Work : Role.Living, y, a, e, new[] { aft, fwd }.Where(s => s.Stops.Any(q => MathF.Abs(q.y - y) < .1f) && s.Z > a).ToList(), top ? bow + 5.4f : null);
        }
        var bridge = m.Rooms.First(r => r.Kind == "bridge"); Viewport(bridge, bow + 6.9f, 7.6f);
        return Finish(bridge);

        bool Fits(float y, float sz) => Half(y, y + Head, sz - 10, sz + Strip + 10) >= corrOut;
    }

    /// <summary>
    /// Heavy lifter: all the people in the head, two long holds down the spine, engine room in the drive block.
    /// </summary>
    /// <param name="spine0">Stern end of the spine, where it leaves the drive block.</param>
    /// <param name="head0">Stern face of the head.</param>
    /// <param name="roofFront">Front of the bridge house on the head's roof.</param>
    public InteriorModel Lifter(float drive0, float spine0, float head0, float bow, float roofFront)
    {
        const float low = -6.6f, tall = 9, mezz = low + 2 * Pitch; float s0 = spine0 - 9, h0 = s0 + Strip + Gap, s1 = head0 + 3.2f, h1 = s1 - Gap, mid = (h0 + h1) / 2 + rng.Range(-6, 6), bay0 = s1 + Strip + Gap, bay1 = MathF.Min(bow - 12, bay0 + 17);
        float wE = MathF.Min(Half(low, low + tall, drive0 + 4, s0 - Gap), 13), wH = Half(low, low + tall, h0, h1), wB = MathF.Min(Half(low, low + tall, bay0, bay1), 12);
        var engine = Add("engine room", -wE, wE, low, tall, drive0 + 4, s0 - Gap); var holdA = Add("cargo hold", -wH, wH, low, tall, h0, mid - Gap / 2); var holdB = Add("cargo hold", -wH, wH, low, tall, mid + Gap / 2, h1); var bay = Add("loading bay", -wB, wB, low, tall, bay0, bay1);
        Connect(holdA, holdB, new(0, low, mid), Z, 4.4f, 4.2f); foreach (float sx in new[] { -1f, 1f }) Connect(holdA, holdB, new(sx * (wH - .75f), mezz, mid), Z, 1, 2.05f, false);

        float[] crew = [3, 6.2f, 9.4f]; const float top = 12.6f; var aft = Shafts(s0, low, mezz); var fwd = Shafts(s1, low, top);
        var lob0 = Add("lobby", -4, wH, low, Head, s0, s0 + Strip); ShaftDoors(aft, lob0, low, false); Connect(engine, lob0, new(2, low, s0 - Gap / 2), Z, 1.8f); Connect(lob0, holdA, new(2, low, h0 - Gap / 2), Z, 1.8f);
        var gal0 = Add("lobby", -4, 4, mezz, Head, s0, s0 + Strip); ShaftDoors(aft, gal0, mezz, false); Connect(engine, gal0, new(1, mezz, s0 - Gap / 2), Z); Connect(gal0, holdA, new(1, mezz, h0 - Gap / 2), Z);
        var lob1 = Add("lobby", -4, -.4f, low, Head, s1, s1 + Strip); ShaftDoors(fwd, lob1, low, false); Connect(holdB, lob1, new(-2.2f, low, h1 + Gap / 2), Z); Connect(lob1, bay, new(-2.2f, low, bay0 - Gap / 2), Z);
        var pass = Add("cargo passage", -.2f, 9, low, 5.4f, s1, s1 + Strip); Connect(holdB, pass, new(4.4f, low, h1 + Gap / 2), Z, 5, 4.2f); Connect(pass, bay, new(4.4f, low, bay0 - Gap / 2), Z, 5, 4.2f);
        var gal1 = Add("lobby", -4, 4, mezz, Head, s1, s1 + Strip); ShaftDoors(fwd, gal1, mezz, false); Connect(holdB, gal1, new(1, mezz, h1 + Gap / 2), Z);

        for (int i = 0; i < crew.Length; i++) { var (a, e) = Fit(crew[i], head0 + 1.2f, bow - 6); CrewDeck("deck" + i, new[] { Role.Work, Role.Officers, Role.Living }[i], crew[i], a, e, [fwd]); }
        var bridge = Add("bridge", -4, 6.2f, top, Head, s1, roofFront - 1); ShaftDoors(fwd, bridge, top, false); Viewport(bridge, roofFront + .5f, 4.4f);
        return Finish(bridge);
    }

    /// <summary>
    /// Small hauler: two short decks in a wide head, a bridge tower beside the stairs, and one long walk aft to the engine.
    /// </summary>
    /// <param name="head">Stern face of the hammerhead.</param>
    /// <param name="tower">Sideways position of the bridge tower.</param>
    public InteriorModel Hammerhead(float head, float tower, float engine0, float engine1)
    {
        const float low = -2.2f; float cz0 = head + 1.2f, cz1 = cz0 + CorrW, s = cz1 + Gap, sx = tower - 4.4f, lobX0 = sx + ShaftW + Gap, lobX1 = lobX0 + CorrW, top = low + 3 * Pitch;
        var shaft = Shafts(s, low, top, sx); Room first = null!;
        for (int deck = 0; deck < 2; deck++)
        {
            float y = low + deck * Pitch, e = head + (deck == 0 ? 15.6f : 13.8f), w = Half(y, y + Head, cz0, cz1); var r = rng.Fork("deck" + deck);
            var cross = Add("corridor", -w, w, y, Head, cz0, cz1); if (deck == 0) first = cross;
            var lobby = Add("corridor", lobX0, lobX1, y, Head, s, s + Strip); ShaftDoors(shaft, lobby, y, false); Connect(cross, lobby, new((lobX0 + lobX1) / 2, y, cz1 + Gap / 2), Z, 1.5f, 2.3f, false);
            var rooms = new List<Room>(); float hull = Half(y, y + Head, s, e);
            foreach (var (a, b) in new[] { (-hull, sx - Gap), (lobX1 + Gap, hull) })
            {
                if (b - a < 2.6f) continue; var cuts = Divide(r, a, b, 5, 7.5f);
                for (int k = 0; k + 1 < cuts.Count; k++)
                {
                    float x0 = cuts[k] + (k > 0 ? Gap : 0), x1 = cuts[k + 1]; var q = Add("?", x0, x1, y, Head, s, e); rooms.Add(q);
                    // The corridor is shorter than the room row where the head tapers
                    float d0 = MathF.Max(x0, -w) + .9f, d1 = MathF.Min(x1, w) - .9f; Connect(cross, q, new(r.Range(MathF.Min(d0, d1), d1), y, cz1 + Gap / 2), Z);
                }
            }
            string[] kinds = deck == 0 ? ["suit room", "workshop", "life support", "storage", "machinery"] : ["mess hall", "crew cabin", "washroom", "crew cabin", "lounge"];
            for (int k = 0; k < rooms.Count; k++) rooms[k].Kind = kinds[k % kinds.Length];
        }
        // The tower: captain below, bridge above
        var cabin = Add("captain", lobX0, tower + 4.4f, low + 2 * Pitch, Head, s, s + Strip); ShaftDoors(shaft, cabin, cabin.Floor, false);
        var bridge = Add("bridge", lobX0, tower + 4.4f, top, Head, s - .4f, head + 12.8f); ShaftDoors(shaft, bridge, top, false); Viewport(bridge, head + 14.4f, 2.6f);
        // A tube through the truss is the only way aft
        float wE = MathF.Min(Half(low, low + 8, engine0, engine1), 11); var eng = Add("engine room", -wE, wE, low, 8, engine0, engine1);
        var tube = Add("corridor", -.9f, .9f, low, Head, engine1 + Gap, cz0 - Gap); tube.Exposed = true; Connect(eng, tube, new(0, low, engine1 + Gap / 2), Z); Connect(tube, first, new(0, low, cz0 - Gap / 2), Z);
        return Finish(bridge);
    }

    private static (float eng0, float eng1, float hang0, float hang1) Halls(float z0, float z1, float s) { float h = s + Strip + Gap; return (MathF.Max(z0 + 5, s - Gap - 30), s - Gap, h, MathF.Min(z1 - 5, h + 54)); }

    private const float DoorH = 5.6f;
    private static (float z, float width) Launch(float hang0, float hang1) => ((hang0 + hang1) / 2 + 3, MathF.Min(34, hang1 - hang0 - 12));

    /// <summary>
    /// The roomiest <see cref="Warship"/> layout these hulls can hold: the top crew deck on a grid of deck heights, how many crew decks, how tall a hangar, and the band of space its launch openings need outside.
    /// Null when they are too small, and then the ship should not offer an interior.
    /// </summary>
    public (float roof, int decks, int hall, Box launch)? FitWarship(float z0, float z1, float s, float grid, float highest)
    {
        var (eng0, eng1, hang0, hang1) = Halls(z0, z1, s); if (eng1 - eng0 < 16 || hang1 - hang0 < 32) return null;
        foreach (var (decks, hall) in new[] { (3, 4), (3, 3), (2, 4), (2, 3) })
            for (float y = grid + Pitch * MathF.Floor((highest - grid) / Pitch); y > highest - 5 * Pitch; y -= Pitch)
            {
                float low = y - (decks - 1 + hall) * Pitch, tall = hall * Pitch - .6f;
                if (Enumerable.Range(0, decks).All(i => Half(y - i * Pitch, y - i * Pitch + Head, s - 14, hang1) > corrOut + 2.8f) && Half(low, low + tall, hang0, hang1) > 13 && Half(low, low + tall, eng0, eng1) > 9.5f)
                {
                    var (dz, dw) = Launch(hang0, hang1); return (y, decks, hall, new(new(-99, low, dz - dw / 2), new(99, low + DoorH + .3f, dz + dw / 2)));
                }
            }
        return null;
    }

    /// <summary>
    /// The inhabited heart of a warship: a fighter hangar open to both flanks, three crew decks over it and
    /// a command tower rising into the citadel. The rest of the ship is guns, engines and armour.
    /// </summary>
    /// <param name="z0">Stern end of the armour slab the decks live in.</param>
    /// <param name="z1">Bow end of that slab.</param>
    /// <param name="s">Stern end of the main shaft, which runs from hangar to bridge.</param>
    /// <param name="belt">Height of the citadel's window belt.</param>
    /// <param name="front">Bow wall of the bridge.</param>
    /// <param name="right">Port wall of the rooms in the command tower.</param>
    /// <param name="foot">Height where the citadel stands on the slab.</param>
    /// <param name="face">Outside of the citadel, where the viewport ends.</param>
    /// <param name="roof">Highest floor that still fits under the slab's roof.</param>
    /// <param name="decks">Crew decks under the citadel, two or three.</param>
    /// <param name="hall">Height of hangar and engine room, in deck pitches: three or four.</param>
    /// <param name="doors">Launch openings: 0 for both flanks, or the sign of the only side with free space outside.</param>
    public InteriorModel Warship(float z0, float z1, float s, float belt, float front, float right, float face, float foot, float roof, int decks = 3, int hall = 4, int doors = 0)
    {
        float top = belt - 1.5f, deck = top; while (deck > roof) deck -= Pitch;
        var crew = Enumerable.Range(0, decks).Select(i => deck - (decks - 1 - i) * Pitch).ToArray(); float low = crew[0] - hall * Pitch, mezz = low + 2 * Pitch, tall = hall * Pitch - .6f;
        var (eng0, eng1, hang0, hang1) = Halls(z0, z1, s);
        float wH = MathF.Min(Half(low, low + tall, hang0, hang1), 27), wE = MathF.Min(Half(low, low + tall, eng0, eng1), 15);
        var hangar = Add("hangar", -wH, wH, low, tall, hang0, hang1); var engine = Add("engine room", -wE, wE, low, tall, eng0, eng1);
        var main = Shafts(s, low, top); var crewOnly = Shafts(hang1 - Strip - 6, crew[0], crew[^1]);
        var lob = Add("lobby", -4, 9, low, Head, s, s + Strip); ShaftDoors(main, lob, low, false); Connect(engine, lob, new(2, low, s - Gap / 2), Z, 1.8f); Connect(lob, hangar, new(2, low, hang0 - Gap / 2), Z, 1.8f);
        var gal = Add("lobby", -4, 4, mezz, Head, s, s + Strip); ShaftDoors(main, gal, mezz, false); Connect(engine, gal, new(1, mezz, s - Gap / 2), Z); Connect(gal, hangar, new(1, mezz, hang0 - Gap / 2), Z);
        var (dz, dw) = Launch(hang0, hang1); foreach (float side in new[] { -1f, 1f }) if (doors * side >= 0) LaunchDoor(hangar, side, dz, dw, DoorH);

        for (int i = 0; i < decks; i++)
        {
            float y = crew[i]; var (a, e) = Fit(y, MathF.Max(z0 + 4, s - rng.Range(20, 34)), z1 - 4); float w = Half(y, y + Head, a, e);
            CrewDeck("deck" + i, new[] { Role.Barracks, Role.Living, Role.Officers }[i + 3 - decks], y, a, e, [main, crewOnly], null, Math.Clamp(w - 8.6f - CorrW - 2 * Gap, NarrowX, 12.5f));
        }
        // Command tower: one room beside the shaft on every level between the top deck and the bridge
        string[] tower = ["war room", "server room", "briefing", "armoury", "storage", "storage"]; int n = 0;
        for (float y = top - Pitch; y > deck + 1; y -= Pitch)
        {
            // Levels below the citadel's foot are still inside the slab, which narrows towards its ridge
            float w = y + Head < foot ? Half(y, y + Head, s, s + Strip) : y < foot ? Half(y, foot - lid, s, s + Strip) : 99; if (w < -1) continue;
            var q = Add(tower[Math.Min(n++, tower.Length - 1)], -4, MathF.Min(right, w), y, Head, s, s + Strip); ShaftDoors(main, q, y, false);
        }
        var bridge = Add("bridge", -4, right, top, Head, s, front); ShaftDoors(main, bridge, top, false); Viewport(bridge, face + .5f, (right + 4) / 2 - .7f);
        return Finish(bridge);
    }
}
