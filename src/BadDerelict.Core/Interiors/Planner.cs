using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;

namespace BadDerelict.Core.Interiors;

/// <summary>
/// Lays out rooms inside a ship's hulls. This file holds the shared vocabulary: rooms, doors, shafts,
/// crew decks and windows. Layouts.cs combines them per kind of ship. Only decides where things are;
/// <see cref="RoomBuilder"/> and <see cref="Furnisher"/> make them real.
/// </summary>
/// <param name="shell">Sideways distance kept between rooms and the outer skin. Must exceed the hull style's BayDepth, or panel recesses open into cabins.</param>
/// <param name="lid">The same, above ceilings.</param>
public sealed partial class Planner(ShipModel ship, Rng rng, IReadOnlyList<Hull> hulls, float shell = 1.45f, float lid = 1.2f)
{
    public const float Head = ShipModel.DeckHeadroom, Pitch = ShipModel.DeckPitch, Gap = .2f;
    private const float NarrowX = 6.6f, CorrW = 1.8f, Cross = 1.8f, ShaftX = -6.6f, ShaftW = 2.4f, StairLen = 4.7f, LiftLen = 2.3f, Strip = StairLen + Gap + LiftLen;

    private readonly InteriorModel m = new();
    private sealed record Shaft(float X, float Z, List<(float y, Room stair, Room lift)> Stops);

    private Room Add(string kind, float x0, float x1, float y, float h, float z0, float z1)
    {
        var r = new Room(m.Rooms.Count, kind, new(new(x0, y, z0), new(x1, y + h, z1))); m.Rooms.Add(r); return r;
    }

    /// <summary>Half width usable between two heights over a stretch of ship, inside the armour. Takes the union of all hulls.</summary>
    private float Half(float y0, float y1, float z0, float z1)
    {
        float w = 99;
        for (float z = z0; z <= z1 + .01f; z += MathF.Max(.5f, (z1 - z0) / 12))
            for (int i = 0; i <= 4; i++) { float y = float.Lerp(y0 - .3f, y1 + lid, i / 4f); w = MathF.Min(w, hulls.Max(h => z > h.Z0 + 1 && z < h.Z1 - 1 ? h.HalfWidthAt(z, y) : 0)); }
        return w - shell;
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

    /// <summary>Stairs and a lift side by side, stopping wherever a level gets doors.</summary>
    private Shaft Shafts(float z, float low, float top, float x = ShaftX)
    {
        var st = Add("stairs", x, x + ShaftW, low, top + Head - low, z, z + StairLen); var li = Add("lift", x + .1f, x + ShaftW, low, top + Head - low, z + StairLen + Gap, z + Strip);
        var s = new Shaft(x, z, []);
        for (float y = low; y <= top + .1f; y += Pitch) s.Stops.Add((y, st, li));
        return s;
    }

    /// <summary>Doors from a shaft at one level, towards -X or +X.</summary>
    private void ShaftDoors(Shaft s, Room to, float y, bool minusX)
    {
        var q = s.Stops.First(p => MathF.Abs(p.y - y) < .1f); float x = minusX ? s.X - Gap / 2 : s.X + ShaftW + Gap / 2; var n = minusX ? -Vector3.UnitX : Vector3.UnitX;
        Connect(q.stair, to, new(x, y, s.Z + .62f), n, 1.0f, 2.1f); Connect(q.lift, to, new(x, y, s.Z + StairLen + Gap + LiftLen / 2), n, 1.2f, 2.1f);
    }

    private enum Role { Work, Living, Officers, Barracks }

    /// <summary>
    /// One crew deck: twin corridors with cross passages, rooms between them and along the hull.
    /// </summary>
    /// <param name="innerX">Half width between the corridors. Wide ships push them outward so rooms still reach the windows.</param>
    /// <param name="bridgeEnd">When set, the deck ends in a bridge reaching this far forward.</param>
    private void CrewDeck(string name, Role role, float y, float a, float e, List<Shaft> shafts, float? bridgeEnd = null, float innerX = NarrowX)
    {
        if (innerX < NarrowX + 2) innerX = NarrowX; // no room for a lobby you could stand in, so put the shaft right on the corridor
        float corrIn = innerX + Gap, corrOut = corrIn + CorrW, outerX = corrOut + Gap; bool wide = innerX > NarrowX + .1f;
        var r = rng.Fork(name); var x = Vector3.UnitX;
        var port = Add("corridor", -corrOut, -corrIn, y, Head, a, e); var star = Add("corridor", corrIn, corrOut, y, Head, a, e);
        foreach (var s in shafts)
        {
            if (!wide) { ShaftDoors(s, port, y, true); continue; }
            var lobby = Add("lobby", -innerX, s.X - Gap, y, Head, s.Z, s.Z + Strip); ShaftDoors(s, lobby, y, true); Connect(port, lobby, new(-(innerX + corrIn) / 2, y, s.Z + Strip / 2), x, 1.5f, 2.3f, false);
        }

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
                var c = Add("corridor", -innerX, innerX, y, Head, z0, z1); float zc = (z0 + z1) / 2;
                Connect(port, c, new(-(innerX + corrIn) / 2, y, zc), x, 1.5f, 2.3f, false); Connect(c, star, new((innerX + corrIn) / 2, y, zc), x, 1.5f, 2.3f, false);
            }
            else { var q = Add("?", s.X + ShaftW + Gap, innerX, y, Head, z0, z1); inner.Add(q); Connect(q, star, new(corrIn - Gap / 2, y, (z0 + z1) / 2 + r.Range(-2, 2)), x); }
            if (i + 1 == fixedAt.Count) break;
            float b0 = z1 + Gap, b1 = fixedAt[i + 1].z0 - Gap; if (b1 - b0 < 2.4f) continue;
            var cuts = Divide(r, b0, b1, 6, 10);
            for (int k = 0; k + 1 < cuts.Count; k++)
            {
                float c0 = cuts[k] + (k > 0 ? Gap : 0), c1 = cuts[k + 1];
                if (r.Chance(wide ? .15f : .42f)) { var q = Add("?", -innerX, innerX, y, Head, c0, c1); inner.Add(q); Connect(port, q, new(-(corrIn - Gap / 2), y, DoorZ(r, c0, c1)), x); Connect(q, star, new(corrIn - Gap / 2, y, DoorZ(r, c0, c1)), x); }
                else
                {
                    float sx = r.Range(-1.4f, 1.4f); var p = Add("?", -innerX, sx - Gap / 2, y, Head, c0, c1); var q = Add("?", sx + Gap / 2, innerX, y, Head, c0, c1); inner.Add(p); inner.Add(q);
                    Connect(port, p, new(-(corrIn - Gap / 2), y, DoorZ(r, c0, c1)), x); Connect(q, star, new(corrIn - Gap / 2, y, DoorZ(r, c0, c1)), x);
                }
            }
        }
        foreach (float side in new[] { -1f, 1f })
        {
            var cuts = Divide(r, a, e, 5.5f, 9);
            for (int k = 0; k + 1 < cuts.Count; k++)
            {
                float c0 = cuts[k] + (k > 0 ? Gap : 0), c1 = cuts[k + 1], w = Half(y, y + Head, c0, c1); if (w - outerX < 2.5f) continue;
                var q = Add("?", side > 0 ? outerX : -w, side > 0 ? w : -outerX, y, Head, c0, c1); outer.Add(q); var corr = side > 0 ? star : port; var at = new Vector3(side * (outerX - Gap / 2), y, DoorZ(r, c0, c1));
                Connect(corr, q, at, x * side);
            }
        }
        if (bridgeEnd is { } be)
        {
            float w = MathF.Min(11, Half(y, y + Head, e + Gap, be)); var br = Add("bridge", -w, w, y, Head, e + Gap, be);
            Connect(port, br, new(-(corrIn + corrOut) / 2, y, e + Gap / 2), Vector3.UnitZ, 1.3f); Connect(star, br, new((corrIn + corrOut) / 2, y, e + Gap / 2), Vector3.UnitZ, 1.3f);
        }
        Assign(r, role, inner, outer);
    }

    private static float DoorZ(Rng r, float a, float b) => r.Range(a + 1.1f, b - 1.1f);

    /// <summary>Required rooms first, each in the free room whose area suits it best, then filler.</summary>
    private static void Assign(Rng r, Role role, List<Room> inner, List<Room> outer)
    {
        (string kind, float area, bool window)[] need = role switch
        {
            Role.Officers => [("captain", 45, true), ("briefing", 60, false), ("server room", 40, false), ("officer cabin", 40, true), ("officer cabin", 40, true), ("washroom", 30, false), ("observation", 50, true)],
            Role.Work => [("workshop", 80, false), ("life support", 80, false), ("hydroponics", 90, false), ("suit room", 40, false), ("workshop", 50, true), ("washroom", 30, false), ("armoury", 35, false), ("cargo office", 40, true)],
            Role.Barracks => [("barracks", 90, false), ("barracks", 90, false), ("armoury", 70, false), ("suit room", 60, false), ("washroom", 50, false), ("gym", 90, false), ("briefing", 70, false), ("workshop", 90, false), ("brig", 40, false), ("server room", 60, false)],
            _ => [("mess hall", 100, false), ("galley", 45, false), ("med bay", 60, false), ("washroom", 40, false), ("lounge", 60, true), ("gym", 50, false), ("washroom", 35, false)],
        };
        string[] fillOut = role switch { Role.Officers => ["officer cabin", "officer cabin", "storage", "lounge", "observation"], Role.Work => ["storage", "crew cabin", "workshop", "cargo office", "crew cabin", "life support"], Role.Barracks => ["barracks", "barracks", "storage", "lounge", "armoury"], _ => ["crew cabin", "crew cabin", "crew cabin", "lounge"] };
        string[] fillIn = role switch { Role.Officers => ["storage", "server room", "machinery", "briefing"], Role.Work => ["storage", "machinery", "machinery", "hydroponics", "workshop", "life support"], Role.Barracks => ["machinery", "storage", "life support", "workshop"], _ => ["storage", "machinery", "lounge", "gym", "washroom"] };
        // Near the top of a hull there may be no room outside the corridors; somebody still has to sleep.
        if (outer.Count < 2) fillIn = [.. fillIn, .. fillOut, .. fillOut];
        foreach (var (kind, area, window) in need)
        {
            var from = window && outer.Any(q => q.Kind == "?") ? outer : inner;
            var pick = from.Where(q => q.Kind == "?").MinBy(q => MathF.Abs(q.Area - area) + r.Range(0, 12)); pick?.Kind = kind;
        }
        foreach (var q in outer.Where(q => q.Kind == "?")) q.Kind = r.Pick(fillOut);
        foreach (var q in inner.Where(q => q.Kind == "?")) q.Kind = r.Pick(fillIn);
    }

    /// <summary>Matches the hull's painted windows to the rooms behind them and opens a tunnel.</summary>
    private void Windows()
    {
        for (int i = 0; i < ship.Openings.Count; i++)
        {
            var o = ship.Openings[i]; float side = MathF.Sign(o.Normal.X), hw = o.Width * .47f, hh = o.Height * .45f * MathF.Sqrt(1 - o.Normal.Y * o.Normal.Y);
            foreach (var r in m.Rooms)
            {
                if (r.IsPassage || r.Height > 3 || o.Position.Y - hh < r.Floor + .5f || o.Position.Y + hh > r.Floor + Head - .2f || o.Position.Z - hw < r.Box.Min.Z + .15f || o.Position.Z + hw > r.Box.Max.Z - .15f) continue;
                var wall = side > 0 ? r.Walls[1] : r.Walls[0]; float wx = wall.Origin.X, d = (o.Position.X - wx) * side; if (d < .3f || d > 7.5f) continue;
                float u = wall.UOf(o.Position); if (!wall.Free(u - hw, u + hw, .12f)) continue;
                // Hung cargo and pipes hide some windows; a hole with a view of a bracket is worse than no hole.
                if (new[] { -.5f, 0, .5f }.Count(a => ship.Mesh.IsClear(o.Position + new Vector3(side * 1.9f, 0, a * hw), Vector3.Normalize(new(side, 0, a)), 60)) < 2) break;
                wall.Holes.Add(new(u - hw, u + hw, o.Position.Y - hh - r.Floor, o.Position.Y + hh - r.Floor, true));
                m.Windows.Add(new(i, r.Id, Box.Of(new(wx, o.Position.Y - hh, o.Position.Z - hw), new(o.Position.X, o.Position.Y + hh, o.Position.Z + hw)), MathF.Abs(o.Normal.Y) > .2f && o.Height < .9f ? 1.1f : .6f)); break;
            }
        }
    }

    /// <summary>One wide window across a room's bow wall, reaching the skin at <paramref name="outside"/>.</summary>
    private void Viewport(Room room, float outside, float half)
    {
        var f = room.Walls[3]; const float v0 = .85f, v1 = 2.2f; float um = f.Length / 2, x = room.Box.Centre.X;
        f.Holes.Add(new(um - half, um + half, v0, v1, true));
        ship.Openings.Add(new(-1, new(x, room.Floor + (v0 + v1) / 2, outside), Vector3.UnitZ, half * 2, v1 - v0));
        m.Windows.Add(new(ship.Openings.Count - 1, room.Id, new(new(x - half, room.Floor + v0, room.Box.Max.Z), new(x + half, room.Floor + v1, outside))));
    }

    /// <summary>Launch opening through the hull's flank, closed by a see-through field.</summary>
    private void LaunchDoor(Room hall, float side, float z, float width, float height)
    {
        var w = hall.Walls[side > 0 ? 1 : 0]; float x = w.Origin.X, y0 = hall.Floor + .15f, y1 = y0 + height, near = 99, far = 0;
        for (int i = 0; i <= 6; i++) foreach (float q in new[] { z - width / 2, z, z + width / 2 }) { float hw = hulls.Max(h => q > h.Z0 && q < h.Z1 ? h.HalfWidthAt(q, float.Lerp(y0, y1, i / 6f)) : 0); near = MathF.Min(near, hw); far = MathF.Max(far, hw); }
        float u = w.UOf(new(x, y0, z)); w.Holes.Add(new(u - width / 2, u + width / 2, .15f, .15f + height, true));
        ship.Openings.Add(new(-1, new(side * near, (y0 + y1) / 2, z), Vector3.UnitX * side, width, height));
        m.Windows.Add(new(ship.Openings.Count - 1, hall.Id, Box.Of(new(x, y0, z - width / 2), new(side * near, y1, z + width / 2)), far - near + 7, true)); // also clears skirts and fittings that hang across the opening
    }
}
