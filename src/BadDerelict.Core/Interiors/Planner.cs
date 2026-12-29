using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;

namespace BadDerelict.Core.Interiors;

/// <summary>
/// Lays out a freighter inside its hulls: crew decks with a racetrack of corridors on top, tall
/// working spaces below, and vertical shafts joining them. Only decides where things are;
/// <see cref="RoomBuilder"/> and <see cref="Furnisher"/> make them real.
/// </summary>
public sealed class Planner(ShipModel ship, Rng rng, IReadOnlyList<Hull> hulls)
{
    public const float Head = ShipModel.DeckHeadroom, Pitch = ShipModel.DeckPitch, Gap = .2f, Shell = 1.45f;
    private const float InnerX = 6.6f, CorrIn = 6.8f, CorrOut = 8.6f, OuterX = 8.8f, Cross = 1.8f, ShaftX0 = -6.6f, ShaftX1 = -4.2f, StairLen = 4.7f, LiftLen = 2.3f, Strip = StairLen + Gap + LiftLen;

    private readonly InteriorModel m = new();
    private sealed record Shaft(float Z, List<(float y, Room stair, Room lift)> Stops);

    private Room Add(string kind, float x0, float x1, float y, float h, float z0, float z1)
    {
        var r = new Room(m.Rooms.Count, kind, new(new(x0, y, z0), new(x1, y + h, z1))); m.Rooms.Add(r); return r;
    }

    /// <summary>Half width usable between two heights over a stretch of ship, inside the armour. Takes the union of all hulls.</summary>
    private float Half(float y0, float y1, float z0, float z1)
    {
        float w = 99;
        for (float z = z0; z <= z1 + .01f; z += MathF.Max(.5f, (z1 - z0) / 12))
            for (int i = 0; i <= 4; i++) { float y = float.Lerp(y0 - .3f, y1 + .3f, i / 4f); w = MathF.Min(w, hulls.Max(h => z > h.Z0 + 1 && z < h.Z1 - 1 ? h.HalfWidthAt(z, y) : 0)); }
        return w - Shell;
    }

    private Door Connect(Room a, Room b, Vector3 at, Vector3 n, float w = 1.1f, float h = 2.1f, bool leaf = true)
    {
        var d = new Door(m.Doors.Count, a.Id, b.Id, at, n, w, h, leaf); m.Doors.Add(d);
        foreach (var r in new[] { a, b })
        {
            var wall = r.Walls.MinBy(q => MathF.Abs(MathF.Abs(Vector3.Dot(q.Normal, n)) - 1) * 1000 + MathF.Abs(Vector3.Dot(at - q.Origin, q.Normal)))!;
            float u = wall.UOf(at), v = at.Y - r.Floor;
            if (u - w / 2 < .05f || u + w / 2 > wall.Length - .05f || v < -.01f || v + h > r.Height) throw new InvalidOperationException($"Door {d.Id} does not fit {r.Kind} {r.Id}");
            wall.Holes.Add(new(u - w / 2, u + w / 2, v, v + h, false));
            var p = at + wall.Normal * Gap / 2; float reach = r.Kind == "corridor" ? .6f : 1.3f;
            r.KeepClear.Add(Box.Of(p - wall.U * (w / 2 + .15f), p + wall.U * (w / 2 + .15f) + wall.Normal * reach + Vector3.UnitY * h));
        }
        return d;
    }

    private static List<float> Divide(Rng r, float a, float b, float min, float max)
    {
        // Returns cut positions including both ends.
        int n = Math.Max(1, (int)MathF.Round((b - a) / r.Range(min, max))); while (n > 1 && (b - a) / n < min * .8f) n--;
        var w = Enumerable.Range(0, n).Select(_ => r.Range(.8f, 1.25f)).ToArray(); float s = w.Sum(), z = a; var l = new List<float> { a };
        for (int i = 0; i < n; i++) l.Add(i == n - 1 ? b : z += (b - a) * w[i] / s);
        return l;
    }

    public InteriorModel Freighter(float bow, float low, float[] crew)
    {
        // Working level: engine room | aft strip | two holds | forward strip | loading bay
        float mezz = low + 2 * Pitch, tall = 9, eng0 = -90, s0 = -61.8f, h0 = s0 + Strip + Gap, s1 = bow - rng.Range(46, 50), h1 = s1 - Gap, bay0 = s1 + Strip + Gap, bay1 = bow - 17, mid = (h0 + h1) / 2 + rng.Range(-6, 6);
        float wE = Half(low, low + tall, eng0, s0 - Gap), wH = MathF.Min(Half(low, low + tall, h0, h1), 13), wB = MathF.Min(Half(low, low + tall, bay0, bay1), 12.5f);
        var engine = Add("engine room", -wE, wE, low, tall, eng0, s0 - Gap);
        var holdA = Add("cargo hold", -wH, wH, low, tall, h0, mid - Gap / 2); var holdB = Add("cargo hold", -wH, wH, low, tall, mid + Gap / 2, h1);
        var bay = Add("loading bay", -wB, wB, low, tall, bay0, bay1);
        var z = Vector3.UnitZ; var x = Vector3.UnitX;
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
            bool top = i == crew.Length - 1; float y = crew[i], a = i == 0 ? -93 : bow - (top ? rng.Range(60, 68) : rng.Range(74, 86)), e = top ? bow - 8.2f : bow - 12;
            while (Half(y, y + Head, a, a + 2) < CorrOut) a += 1; while (Half(y, y + Head, e - 2, e) < CorrOut) e -= 1;
            CrewDeck(i, y, a, e, new[] { aft, fwd }.Where(s => s.Stops.Any(q => MathF.Abs(q.y - y) < .1f) && s.Z > a).ToList(), top ? bow + 5.4f : null);
        }
        var bridge = m.Rooms.First(r => r.Kind == "bridge"); m.Start = new(0, bridge.Floor, bridge.Box.Min.Z + 2); 
        Windows(bow, bridge);
        return m;

        bool Fits(float y, float sz) => Half(y, y + Head, sz - 10, sz + Strip + 10) >= CorrOut;
    }

    private Shaft Shafts(float z, float low, float top)
    {
        var st = Add("stairs", ShaftX0, ShaftX1, low, top + Head - low, z, z + StairLen); var li = Add("lift", ShaftX0 + .1f, ShaftX1, low, top + Head - low, z + StairLen + Gap, z + Strip);
        var s = new Shaft(z, []);
        for (float y = low; y <= top + .1f; y += Pitch) s.Stops.Add((y, st, li));
        return s;
    }

    /// <summary>Doors from a shaft at one level: towards the port corridor on crew decks, inboard on working levels.</summary>
    private void ShaftDoors(Shaft s, Room to, float y, bool corridor)
    {
        var q = s.Stops.First(p => MathF.Abs(p.y - y) < .1f); float x = corridor ? ShaftX0 - Gap / 2 : ShaftX1 + Gap / 2; var n = corridor ? -Vector3.UnitX : Vector3.UnitX;
        Connect(q.stair, to, new(x, y, s.Z + .62f), n, 1.0f, 2.1f); Connect(q.lift, to, new(x, y, s.Z + StairLen + Gap + LiftLen / 2), n, 1.2f, 2.1f);
    }

    private void CrewDeck(int index, float y, float a, float e, List<Shaft> shafts, float? bridgeEnd)
    {
        var r = rng.Fork("deck" + index); var x = Vector3.UnitX;
        var port = Add("corridor", -CorrOut, -CorrIn, y, Head, a, e); var star = Add("corridor", CorrIn, CorrOut, y, Head, a, e);
        foreach (var s in shafts) ShaftDoors(s, port, y, true);

        // Fixed intervals of the inner strip, stern to bow
        var fixedAt = new List<(float z0, float z1, Shaft? s)> { (a, a + Cross, null), (e - Cross, e, null) };
        foreach (var s in shafts) { fixedAt.Add((s.Z, s.Z + Strip, s)); if (s.Z + Strip + Cross + 8 < e) fixedAt.Add((s.Z + Strip + Gap, s.Z + Strip + Gap + Cross, null)); }
        fixedAt.Sort((p, q) => p.z0.CompareTo(q.z0));
        for (int i = 0; i + 1 < fixedAt.Count; i++) { float g0 = fixedAt[i].z1, g1 = fixedAt[i + 1].z0; if (g1 - g0 > 32) { float c = (g0 + g1) / 2 + r.Range(-4, 4); fixedAt.Insert(++i, (c, c + Cross, null)); } }
        var inner = new List<Room>(); var outer = new List<Room>();
        for (int i = 0; i < fixedAt.Count; i++)
        {
            var (z0, z1, s) = fixedAt[i];
            if (s is null)
            {
                var c = Add("corridor", -InnerX, InnerX, y, Head, z0, z1); float zc = (z0 + z1) / 2;
                Connect(port, c, new(-(InnerX + CorrIn) / 2, y, zc), x, 1.5f, 2.3f, false); Connect(c, star, new((InnerX + CorrIn) / 2, y, zc), x, 1.5f, 2.3f, false);
            }
            else { var q = Add("?", ShaftX1 + Gap, InnerX, y, Head, z0, z1); inner.Add(q); Connect(q, star, new(CorrIn - Gap / 2, y, (z0 + z1) / 2 + r.Range(-2, 2)), x); }
            if (i + 1 == fixedAt.Count) break;
            float b0 = z1 + Gap, b1 = fixedAt[i + 1].z0 - Gap; if (b1 - b0 < 2.4f) continue;
            var cuts = Divide(r, b0, b1, 6, 10);
            for (int k = 0; k + 1 < cuts.Count; k++)
            {
                float c0 = cuts[k] + (k > 0 ? Gap : 0), c1 = cuts[k + 1];
                if (r.Chance(.42f)) { var q = Add("?", -InnerX, InnerX, y, Head, c0, c1); inner.Add(q); Connect(port, q, new(-(CorrIn - Gap / 2), y, DoorZ(r, c0, c1)), x); Connect(q, star, new(CorrIn - Gap / 2, y, DoorZ(r, c0, c1)), x); }
                else
                {
                    float sx = r.Range(-1.4f, 1.4f); var p = Add("?", -InnerX, sx - Gap / 2, y, Head, c0, c1); var q = Add("?", sx + Gap / 2, InnerX, y, Head, c0, c1); inner.Add(p); inner.Add(q);
                    Connect(port, p, new(-(CorrIn - Gap / 2), y, DoorZ(r, c0, c1)), x); Connect(q, star, new(CorrIn - Gap / 2, y, DoorZ(r, c0, c1)), x);
                }
            }
        }
        foreach (float side in new[] { -1f, 1f })
        {
            var cuts = Divide(r, a, e, 5.5f, 9);
            for (int k = 0; k + 1 < cuts.Count; k++)
            {
                float c0 = cuts[k] + (k > 0 ? Gap : 0), c1 = cuts[k + 1], w = Half(y, y + Head, c0, c1); if (w - OuterX < 2.5f) continue;
                var q = Add("?", side > 0 ? OuterX : -w, side > 0 ? w : -OuterX, y, Head, c0, c1); outer.Add(q); var corr = side > 0 ? star : port; var at = new Vector3(side * (OuterX - Gap / 2), y, DoorZ(r, c0, c1));
                Connect(corr, q, at, x * side);
            }
        }
        if (bridgeEnd is { } be)
        {
            float w = MathF.Min(11, Half(y, y + Head, e + Gap, be)); var br = Add("bridge", -w, w, y, Head, e + Gap, be);
            Connect(port, br, new(-(CorrIn + CorrOut) / 2, y, e + Gap / 2), Vector3.UnitZ, 1.3f); Connect(star, br, new((CorrIn + CorrOut) / 2, y, e + Gap / 2), Vector3.UnitZ, 1.3f);
        }
        Assign(r, index, inner, outer, bridgeEnd != null);
    }

    private static float DoorZ(Rng r, float a, float b) => r.Range(a + 1.1f, b - 1.1f);

    /// <summary>Required rooms first, each in the free room whose area suits it best, then filler.</summary>
    private static void Assign(Rng r, int deck, List<Room> inner, List<Room> outer, bool top)
    {
        (string kind, float area, bool window)[] need = top ? [("captain", 45, true), ("briefing", 60, false), ("server room", 40, false), ("officer cabin", 40, true), ("officer cabin", 40, true), ("washroom", 30, false), ("observation", 50, true)]
            : deck == 0 ? [("workshop", 80, false), ("life support", 80, false), ("hydroponics", 90, false), ("suit room", 40, false), ("workshop", 50, true), ("washroom", 30, false), ("armoury", 35, false), ("cargo office", 40, true)]
            : [("mess hall", 100, false), ("galley", 45, false), ("med bay", 60, false), ("washroom", 40, false), ("lounge", 60, true), ("gym", 50, false), ("washroom", 35, false)];
        string[] fillOut = top ? ["officer cabin", "officer cabin", "storage", "lounge", "observation"] : deck == 0 ? ["storage", "crew cabin", "workshop", "cargo office", "crew cabin", "life support"] : ["crew cabin", "crew cabin", "crew cabin", "lounge"];
        string[] fillIn = top ? ["storage", "server room", "machinery", "briefing"] : deck == 0 ? ["storage", "machinery", "machinery", "hydroponics", "workshop", "life support"] : ["storage", "machinery", "lounge", "gym", "washroom"];
        foreach (var (kind, area, window) in need)
        {
            var pick = (window ? outer : inner).Where(q => q.Kind == "?").MinBy(q => MathF.Abs(q.Area - area) + r.Range(0, 12)); pick?.Kind = kind;
        }
        foreach (var q in outer.Where(q => q.Kind == "?")) q.Kind = r.Pick(fillOut);
        foreach (var q in inner.Where(q => q.Kind == "?")) q.Kind = r.Pick(fillIn);
    }

    /// <summary>Matches the hull's painted windows to the rooms behind them and opens a tunnel. The bridge gets one wide viewport.</summary>
    private void Windows(float bow, Room bridge)
    {
        for (int i = 0; i < ship.Openings.Count; i++)
        {
            var o = ship.Openings[i]; float side = MathF.Sign(o.Position.X), hw = o.Width * .47f, hh = o.Height * .45f * MathF.Sqrt(1 - o.Normal.Y * o.Normal.Y);
            foreach (var r in m.Rooms)
            {
                if (r.IsPassage || r.Height > 3 || o.Position.Y - hh < r.Floor + .5f || o.Position.Y + hh > r.Floor + Head - .2f || o.Position.Z - hw < r.Box.Min.Z + .15f || o.Position.Z + hw > r.Box.Max.Z - .15f) continue;
                var wall = side > 0 ? r.Walls[1] : r.Walls[0]; float wx = wall.Origin.X, d = (o.Position.X - wx) * side; if (d < .3f || d > 4.5f) continue;
                float u = wall.UOf(o.Position); if (!wall.Free(u - hw, u + hw, .12f)) continue;
                // Hung cargo and pipes hide some windows; a hole with a view of a bracket is worse than no hole.
                if (new[] { -.5f, 0, .5f }.Count(a => ship.Mesh.IsClear(o.Position + new Vector3(side * 1.9f, 0, a * hw), Vector3.Normalize(new(side, 0, a)), 60)) < 2) break;
                wall.Holes.Add(new(u - hw, u + hw, o.Position.Y - hh - r.Floor, o.Position.Y + hh - r.Floor, true));
                m.Windows.Add(new(i, r.Id, Box.Of(new(wx, o.Position.Y - hh, o.Position.Z - hw), new(o.Position.X, o.Position.Y + hh, o.Position.Z + hw)))); break;
            }
        }
        var f = bridge.Walls[3]; const float half = 7.6f; float v0 = .85f, v1 = 2.2f, um = f.Length / 2;
        f.Holes.Add(new(um - half, um + half, v0, v1, true));
        ship.Openings.Add(new(-1, new(0, bridge.Floor + (v0 + v1) / 2, bow + 6.9f), Vector3.UnitZ, half * 2, v1 - v0));
        m.Windows.Add(new(ship.Openings.Count - 1, bridge.Id, new(new(-half, bridge.Floor + v0, bridge.Box.Max.Z), new(half, bridge.Floor + v1, bow + 6.9f))));
    }
}
