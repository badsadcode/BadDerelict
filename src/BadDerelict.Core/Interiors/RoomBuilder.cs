using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Interiors;

/// <summary>Turns planned rooms into geometry, collision and lights, and cuts the hull to fit around them.</summary>
public sealed partial class RoomBuilder(ShipModel ship, InteriorModel m, Rng rng)
{
    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    public void Build()
    {
        foreach (var r in m.Rooms) r.Mesh.MinSize = ship.Mesh.MinSize * .4f;
        foreach (var r in m.Rooms) Aboard(r, () => { b = r.Mesh; room = r; rr = rng.Fork("room" + r.Id); Shell(); });
        foreach (var d in m.Doors) Threshold(d);
        foreach (var w in m.Windows) Aboard(m.Rooms[w.Room], () => Window(w));
        if (m.Crew > 0) foreach (var d in m.Doors.Where(d => d.HasLeaf)) Leaves(d);
        var f = new Furnisher(m, rng, Vector3.Normalize(ship.Palette[Surf.Glow].Emissive)); foreach (var r in m.Rooms) Aboard(r, () => f.Furnish(r));
        if (m.Named) NameSlots();
        // The hull was modelled solid and its slabs overlap; carve out everything we now occupy.
        // Opened windows lose their painted pane and frame; both were fitted to the sloping armour, not to the hole.
        foreach (var w in m.Windows.Where(w => !w.IsPod))
        {
            var n = ship.Openings[w.Opening].Normal; var o = Outward(w, n).Grow(.45f);
            if (!Side(w)) { ship.Mesh.Remove(Surf.Window, new(o.Min - V(6, 0, 1), o.Max + V(6, 0, 0))); continue; }
            // The old frame stood out along the slope, so on leaning armour it sits higher or lower than the hole
            var lean = V(0, n.Y, 0); o = new(Vector3.Min(o.Min, o.Min + lean), Vector3.Max(o.Max, o.Max + lean)); ship.Mesh.Remove(Surf.Window, o); ship.Mesh.Remove(Surf.Dark, o);
        }
        ship.Mesh.Subtract([.. m.Rooms.Select(r => r.Box.Grow(.12f)), .. m.Windows.Select(w => Outward(w, ship.Openings[w.Opening].Normal)), .. m.Pods.Select(Berth)]);
        foreach (var w in m.Windows.Where(w => !w.IsPod && Side(w))) Sleeve(w);
        foreach (var p in m.Pods) Pod(p);
        foreach (var r in m.Rooms.Where(r => r.Exposed)) Casing(r);
        bool Side(CutWindow w) => MathF.Abs(ship.Openings[w.Opening].Normal.Z) < .9f;
    }

    /// <summary>Level frame around a window hole, deep enough to cover the gap wherever the armour slopes away from it.</summary>
    private void Sleeve(CutWindow w)
    {
        float t = w.IsField ? .7f : w.Snug ? .09f : .16f; var q = w.Tunnel; float s = MathF.Sign(ship.Openings[w.Opening].Normal.X), x = s > 0 ? q.Max.X : q.Min.X, x0 = x - s * (w.Snug ? q.Size.X - .12f : .75f), x1 = x + s * w.Reach, y = q.Centre.Y, z = q.Centre.Z; var mesh = ship.Mesh; mesh.Tint = 1;
        foreach (float e in new[] { -1f, 1f }) { float yy = y + e * (q.Size.Y + t) / 2, zz = z + e * (q.Size.Z + t) / 2; mesh.Beam(Surf.Dark, V(x0, yy, z), V(x1, yy, z), q.Size.Z + t * 2, t); mesh.Beam(Surf.Dark, V(x0, y, zz), V(x1 - s * .01f, y, zz), t, q.Size.Y); }
        if (!w.IsField) return;
        // Runway lights along the upper lip; the lower one is mostly buried in the armour that slopes out below it
        for (float a = q.Min.Z + 1; a < q.Max.Z; a += 2.4f) mesh.Beam(Surf.LightWhite, V(x1 - s * .1f, q.Max.Y + t / 2, a), V(x1 + s * .06f, q.Max.Y + t / 2, a), .7f, .14f, 0);
    }

    /// <summary>Plated tube around a room that has no hull over it.</summary>
    private void Casing(Room r)
    {
        var q = r.Box.Grow(.3f); var c = q.Centre; float z0 = r.Box.Min.Z, z1 = r.Box.Max.Z; var o = ship.Mesh; int n = Math.Max(1, (int)((z1 - z0) / 4.5f)); var cr = rng.Fork("casing");
        for (int i = 0; i < n; i++)
        {
            float a = float.Lerp(z0, z1, (float)i / n), e = float.Lerp(z0, z1, (i + 1f) / n); o.Tint = cr.Range(.85f, 1.12f); var s = i % 5 == 2 ? Surf.Accent : Surf.Hull;
            foreach (float k in new[] { -1f, 1f }) { o.Beam(s, V(c.X + k * (q.Size.X / 2 - .07f), c.Y, a), V(c.X + k * (q.Size.X / 2 - .07f), c.Y, e), .14f, q.Size.Y, 0); o.Beam(s, V(c.X, c.Y + k * (q.Size.Y / 2 - .07f), a), V(c.X, c.Y + k * (q.Size.Y / 2 - .07f), e), q.Size.X, .14f, 0); }
            foreach (float k in new[] { -1f, 1f }) { o.Beam(Surf.Dark, V(c.X + k * q.Size.X / 2, c.Y, a - .15f), V(c.X + k * q.Size.X / 2, c.Y, a + .15f), .2f, q.Size.Y + .2f, .05f); o.Beam(Surf.Dark, V(c.X, c.Y + k * q.Size.Y / 2, a - .15f), V(c.X, c.Y + k * q.Size.Y / 2, a + .15f), q.Size.X + .2f, .2f, .05f); }
        }
        o.Tint = 1;
    }

    private static Box Outward(CutWindow w, Vector3 n) { var t = w.Tunnel; float d = w.Reach + 1.3f; return n.Z < -.9f ? new(t.Min - V(0, 0, w.Reach), t.Max) : n.Z > .9f ? new(t.Min, t.Max + V(0, 0, w.Lean > 0 ? w.Reach : 4)) : n.X > 0 ? new(t.Min, t.Max + V(d, 0, 0)) : new(t.Min - V(d, 0, 0), t.Max); }

    private MeshBuilder b = null!; private Room room = null!; private Rng rr = null!;

    /// <summary>Quad wound to face the given direction, whatever order the corners come in.</summary>
    private static void Face(MeshBuilder b, Surf s, Vector3 p, Vector3 q, Vector3 r, Vector3 t, Vector3 toward)
    {
        if (Vector3.Dot(Vector3.Cross(q - p, r - p), toward) >= 0) b.Quad(s, p, q, r, t); else b.Quad(s, t, r, q, p);
    }

    private void Shell()
    {
        var (lo, hi) = (room.Box.Min, room.Box.Max); bool big = room.Height > 3.5f, pass = room.IsPassage || room.Kind == "cargo passage";
        Face(b, Surf.Floor, lo, V(lo.X, lo.Y, hi.Z), V(hi.X, lo.Y, hi.Z), V(hi.X, lo.Y, lo.Z), Vector3.UnitY);
        Face(b, Surf.WallDark, V(lo.X, hi.Y, lo.Z), V(lo.X, hi.Y, hi.Z), hi, V(hi.X, hi.Y, lo.Z), -Vector3.UnitY);
        m.Solids.Add(new(lo - V(.1f, .25f, .1f), V(hi.X + .1f, lo.Y, hi.Z + .1f))); m.Solids.Add(new(V(lo.X - .1f, hi.Y, lo.Z - .1f), hi + V(.1f, .2f, .1f)));
        foreach (var w in room.Walls) { WallBase(w); if (room.Kind is "stairs" or "lift") continue; if (big) BigWall(w); else Panels(w, pass); }
        if (room.Kind is not ("stairs" or "lift")) { if (big) HallCeiling(); else if (room.Kind == "corridor") CorridorCeiling(); else Ceiling(); }
    }

    /// <summary>Flat wall with its holes left out, plus matching collision.</summary>
    private void WallBase(Wall w)
    {
        var us = w.Holes.SelectMany(h => new[] { h.U0, h.U1 }).Append(0).Append(w.Length).Distinct().Order().ToArray(); var vs = w.Holes.SelectMany(h => new[] { h.V0, h.V1 }).Append(0).Append(w.Height).Distinct().Order().ToArray();
        bool Gate(float u, float v) => m.Windows.Any(c => c.IsGate && c.Room == room.Id && c.Tunnel.Grow(.05f).Contains(w.Point(u, v)));
        for (int i = 0; i + 1 < us.Length; i++)
            for (int j = 0; j + 1 < vs.Length; j++)
            {
                float u = (us[i] + us[i + 1]) / 2, v = (vs[j] + vs[j + 1]) / 2; bool hole = w.Holes.Any(h => u > h.U0 && u < h.U1 && v > h.V0 && v < h.V1), window = hole && w.Holes.Any(h => h.IsWindow && u > h.U0 && u < h.U1 && v > h.V0 && v < h.V1);
                if (!hole) Face(b, Surf.WallDark, w.Point(us[i], vs[j]), w.Point(us[i + 1], vs[j]), w.Point(us[i + 1], vs[j + 1]), w.Point(us[i], vs[j + 1]), w.Normal);
                if (!hole || window && !Gate(u, v)) m.Solids.Add(Box.Of(w.Point(us[i], vs[j]), w.Point(us[i + 1], vs[j + 1], -.1f)));
            }
    }

    /// <summary>Standard wall dressing. In the wall frame x is up, y into the room, z along the wall.</summary>
    private void Panels(Wall w, bool plain) => b.With(w.Frame, () =>
    {
        float top = w.Height, u = 0;
        var stops = w.Holes.SelectMany(h => new[] { h.U0 - .14f, h.U1 + .14f }).Append(0).Append(w.Length).Where(q => q >= 0 && q <= w.Length).Distinct().Order().ToArray();
        for (int i = 0; i + 1 < stops.Length; i++)
        {
            float a = stops[i], e = stops[i + 1], l = e - a; if (l < .12f) continue;
            var hole = w.Holes.FirstOrDefault(h => (a + e) / 2 > h.U0 - .15f && (a + e) / 2 < h.U1 + .15f);
            if (hole != default)
            {
                if (!hole.IsWindow) { if (top - hole.V1 > .3f) b.Block(Surf.WallDark, V((hole.V1 + .16f + top) / 2, 0, (a + e) / 2), top - hole.V1 - .2f, .05f, l - .04f, .02f); continue; }
                b.Block(Surf.Wall, V(hole.V0 / 2, 0, (a + e) / 2), hole.V0 - .2f, .05f, l - .05f, .02f); continue;
            }
            b.Block(Surf.WallDark, V(.06f, 0, (a + e) / 2), .12f, .06f, l, .02f); b.Block(Surf.WallDark, V(top - .14f, 0, (a + e) / 2), .28f, .2f, l, .12f);
            int n = Math.Max(1, (int)MathF.Round(l / rr.Range(1.3f, 1.8f))); float p = l / n;
            for (int k = 0; k < n; k++)
            {
                float z = a + (k + .5f) * p, pw = p - .05f; b.Tint = rr.Range(.88f, 1.08f);
                b.Block(Surf.WallDark, V(.55f, 0, z), .8f, .045f, pw, .025f); b.Block(k % 4 == 0 && rr.Chance(.5f) ? Surf.Accent : Surf.Trim, V(1.02f, 0, z), .07f, .06f, pw, .015f);
                float roll = rr.Next();
                if (plain && roll < .16f && pw > .8f)
                {
                    // Service hatch left open: pipes and boxes behind the panel line
                    b.Block(Surf.Dark, V(1.66f, 0, z), 1.1f, .02f, pw); b.With(Matrix4x4.CreateTranslation(1.66f, .02f, z), () => Greebles.Patch(b, rr, 1.05f, pw * .92f, .11f, .9f, 3));
                }
                else if (roll < .24f) { b.Block(Surf.Wall, V(1.66f, 0, z), 1.12f, .04f, pw, .025f); for (int q = 0; q < 5; q++) b.Block(Surf.Dark, V(1.95f + (q - 2) * .07f, .038f, z), .035f, .012f, pw * .6f); }
                else if (roll < .29f && pw > .9f) { b.Block(Surf.Wall, V(1.66f, 0, z), 1.12f, .04f, pw, .025f); b.Block(Surf.Dark, V(1.55f, .04f, z), .34f, .05f, .5f, .02f); b.Block(Surf.Screen, V(1.55f, .09f, z), .26f, .004f, .42f); m.Slots.Add(new(room.Id, "wall_panel", w.Point(z, 1.55f, .1f), w.Normal)); }
                else b.Block(Surf.Wall, V(1.66f, 0, z), 1.12f, .04f, pw, .025f);
            }
            b.Tint = 1; u = e;
        }
        foreach (var h in w.Holes.Where(h => h.IsWindow))
        {
            // Raised surround
            float zm = (h.U0 + h.U1) / 2, l = h.U1 - h.U0; foreach (float x in new[] { h.V0 - .05f, h.V1 + .05f }) b.Block(Surf.Trim, V(x, 0, zm), .1f, .09f, l + .2f, .03f);
            foreach (float z in new[] { h.U0 - .05f, h.U1 + .05f }) b.Block(Surf.Trim, V((h.V0 + h.V1) / 2, 0, z), h.V1 - h.V0, .09f, .1f, .03f);
        }
    });

    private void BigWall(Wall w) => b.With(w.Frame, () =>
    {
        int n = Math.Max(1, (int)MathF.Round(w.Length / 4.2f)); float p = w.Length / n;
        for (int i = 0; i <= n; i++) { float z = Math.Clamp(i * p, .2f, w.Length - .2f); if (w.Free(z - .2f, z + .2f, .1f)) b.Block(Surf.Trim, V(w.Height / 2, 0, z), w.Height, .28f, .4f, .08f); }
        for (int i = 0; i < n; i++)
            for (int j = 0; j < (int)(w.Height / 2.1f); j++)
            {
                float z = (i + .5f) * p, h = w.Height / (int)(w.Height / 2.1f), x = (j + .5f) * h, l = p - .5f; if (!w.Free(z - l / 2, z + l / 2, .1f, x - h / 2, x + h / 2)) continue;
                b.Tint = rr.Range(.8f, 1.1f);
                if (rr.Chance(.2f)) { b.Block(Surf.Dark, V(x, 0, z), h - .1f, .03f, l); b.With(Matrix4x4.CreateTranslation(x, .03f, z), () => Greebles.Patch(b, rr, h * .9f, l * .95f, .22f, .9f, 3)); }
                else { b.Block(j == 0 ? Surf.WallDark : Surf.Wall, V(x, 0, z), h - .1f, .08f, l, .05f); if (j == 1 && rr.Chance(.3f)) b.Block(Surf.Accent, V(x, .08f, z), .25f, .01f, l * .9f); }
                b.Tint = 1;
            }
    });

    private (Vector3 color, float power) Mood() => room.Kind switch
    {
        "bridge" => (V(.62f, .82f, 1), 2.6f), "cockpit" => (V(.62f, .82f, 1), 1.8f), "troop bay" => (m.LampColor, 5), "escape pod" => (V(1, .62f, .38f), 3), "med bay" or "washroom" => (V(.85f, .97f, 1), 13), "galley" => (V(1, .95f, .85f), 12), "server room" => (V(.45f, .7f, 1), 6), "hydroponics" => (V(1, .55f, .95f), 8),
        "engine room" => (V(1, .72f, .42f), 85), "cargo hold" or "loading bay" => (V(1, .88f, .68f), 95), "machinery" or "life support" or "workshop" => (V(1, .8f, .55f), 10), "lounge" or "captain" or "observation" => (V(1, .74f, .48f), 8), "hangar" => (V(.86f, .93f, 1), 120), "war room" => (V(.45f, .65f, 1), 4), "brig" => (V(1, .5f, .4f), 7), "corridor" or "lobby" or "stairs" or "barracks" => (m.LampColor, 9), _ => (m.LampColor, 9),
    };

    private void Lamp(Vector3 p, float w, float l, float range, float scale = 1)
    {
        // This ship is overdue an inspection: a few lamps are dead, a few are thinking about it.
        bool dead = rr.Chance(.07f), flick = !dead && rr.Chance(.07f); var (c, i) = Mood(); if (room.Kind is "cockpit" or "troop bay" or "escape pod") dead = false; // the only lamp there is
        b.With(Shapes.Frame(p, Vector3.UnitX, -Vector3.UnitY, -Vector3.UnitZ), () => { b.Block(Surf.Trim, Vector3.Zero, w + .14f, .07f, l + .14f, .03f); b.Block(dead ? Surf.Dark : Surf.Lamp, V(0, .07f, 0), w, .015f, l); });
        if (!dead) m.Lights.Add(new(room.Id, p - V(0, .22f, 0), c, i * scale, range, flick));
    }

    private void Ceiling()
    {
        var s = room.Box.Size; float y = room.Box.Max.Y; var c = room.Box.Centre; int nx = Math.Max(1, (int)MathF.Round(s.X / 4)), nz = Math.Max(1, (int)MathF.Round(s.Z / 4)); float scale = MathF.Min(1, 2.2f / MathF.Sqrt(nx * nz) * .85f);
        if (room.Kind == "bridge") nx = Math.Max(2, nx - 2); // a dim bridge keeps the view
        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) Lamp(V(room.Box.Min.X + s.X * (i + .5f) / nx, y, room.Box.Min.Z + s.Z * (j + .5f) / nz), .35f, MathF.Min(1.5f, s.Z / nz * .5f), 9, scale);
        for (int j = 0; j <= nz; j++) { float z = Math.Clamp(room.Box.Min.Z + s.Z * j / nz, room.Box.Min.Z + .15f, room.Box.Max.Z - .15f); b.Beam(Surf.Trim, V(room.Box.Min.X, y - .06f, z), V(room.Box.Max.X, y - .06f, z), .22f, .12f, .15f); }
        if (room.Kind is "machinery" or "life support" or "workshop" or "storage") for (int i = 0; i < 4; i++) { float x = c.X + (i - 1.5f) * .32f + .8f; b.Cylinder(i % 3 == 0 ? Surf.Accent : Surf.Metal, V(x, y - .28f, room.Box.Min.Z + .02f), V(x, y - .28f, room.Box.Max.Z - .02f), .07f, 8); }
    }

    private void CorridorCeiling()
    {
        var (lo, hi) = (room.Box.Min, room.Box.Max); bool alongZ = hi.Z - lo.Z > hi.X - lo.X; float len = alongZ ? hi.Z - lo.Z : hi.X - lo.X, w = alongZ ? hi.X - lo.X : hi.Z - lo.Z; int n = Math.Max(1, (int)MathF.Round(len / 3.6f)); float p = len / n; var c = room.Box.Centre;
        var frame = alongZ ? Shapes.Frame(V(c.X, lo.Y, lo.Z), Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ) : Shapes.Frame(V(lo.X, lo.Y, c.Z), -Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX);
        for (int i = 0; i < n; i++) { var q = Vector3.Transform(V(0, room.Height, (i + .5f) * p), frame); Lamp(q, alongZ ? .3f : 1.3f, alongZ ? 1.3f : .3f, 6.5f, .62f); }
        b.With(frame, () =>
        {
            // Portal ribs with braced corners, cable trays between them
            for (int i = 0; i <= n; i++)
            {
                float z = Math.Clamp(i * p, .12f, len - .12f); b.Beam(Surf.Trim, V(0, room.Height - .07f, z - .11f), V(0, room.Height - .07f, z + .11f), w, .14f, .1f);
                foreach (float s in new[] { -1f, 1f }) b.Extrude(Surf.Trim, s > 0 ? [new(w / 2 - .42f, room.Height - .1f), new(w / 2, room.Height - .1f), new(w / 2, room.Height - .52f)] : [new(-w / 2, room.Height - .1f), new(-w / 2 + .42f, room.Height - .1f), new(-w / 2, room.Height - .52f)], z - .09f, z + .09f);
            }
            foreach (var (x, r, s) in new[] { (-.62f, .06f, Surf.Metal), (-.46f, .045f, Surf.Accent), (.5f, .07f, Surf.Metal), (.66f, .04f, Surf.Dark) }) b.Cylinder(s, V(x * w / 1.8f, room.Height - .24f, .02f), V(x * w / 1.8f, room.Height - .24f, len - .02f), r, 7);
            foreach (float s in new[] { -1f, 1f }) b.Block(Surf.Trim, V(s * (w / 2 - .16f), 0, len / 2), .05f, .012f, len - .1f);
        });
    }

    private void HallCeiling()
    {
        var s = room.Box.Size; float y = room.Box.Max.Y; int nx = Math.Max(1, (int)MathF.Round(s.X / 9)), nz = Math.Max(1, (int)MathF.Round(s.Z / 9)); float scale = room.Height > 7 ? .8f : .25f;
        for (int j = 0; j <= nz * 2; j++) { float z = Math.Clamp(room.Box.Min.Z + s.Z * j / (nz * 2), room.Box.Min.Z + .3f, room.Box.Max.Z - .3f); b.Beam(Surf.Trim, V(room.Box.Min.X, y - .2f, z), V(room.Box.Max.X, y - .2f, z), .35f, .4f, .15f); }
        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) Lamp(V(room.Box.Min.X + s.X * (i + .5f) / nx, y - .3f, room.Box.Min.Z + s.Z * (j + .5f) / nz), 1.0f, 2.2f, 20, scale);
    }

    private void Threshold(Door d)
    {
        var a = m.Rooms[d.A]; b = a.Mesh; var wa = a.Walls.First(w => Vector3.Dot(w.Normal, d.Normal) < -.9f || Vector3.Dot(w.Normal, d.Normal) > .9f && MathF.Abs(Vector3.Dot(d.Position - w.Origin, w.Normal)) < .2f);
        // Wall of A nearest the door
        wa = a.Walls.Where(w => MathF.Abs(Vector3.Dot(w.Normal, d.Normal)) > .9f).MinBy(w => MathF.Abs(Vector3.Dot(d.Position - w.Origin, w.Normal)))!;
        float u = wa.UOf(d.Position), v = d.Position.Y - a.Floor; Lining(b, wa, new(u - d.Width / 2, u + d.Width / 2, v, v + d.Height, false), Planner.Gap, Surf.Trim);
        m.Solids.Add(Box.Of(d.Position - wa.U * d.Width / 2 - wa.Normal * .11f, d.Position + wa.U * d.Width / 2 + wa.Normal * .11f - V(0, .25f, 0)));
        foreach (var r in new[] { a, m.Rooms[d.B] })
        {
            var w = r.Walls.Where(q => MathF.Abs(Vector3.Dot(q.Normal, d.Normal)) > .9f).MinBy(q => MathF.Abs(Vector3.Dot(d.Position - q.Origin, q.Normal)))!; float uu = w.UOf(d.Position), vv = d.Position.Y - r.Floor; float t = d.Width > 2 ? .35f : .13f;
            r.Mesh.With(w.Frame, () =>
            {
                r.Mesh.Block(d.HasLeaf ? Surf.Accent : Surf.Trim, V(vv + d.Height + t / 2, 0, uu), t, .1f, d.Width + t * 2, .035f);
                foreach (float s in new[] { -1f, 1f }) r.Mesh.Block(Surf.Trim, V(vv + d.Height / 2, 0, uu + s * (d.Width / 2 + t / 2)), d.Height, .1f, t, .035f);
                if (!d.HasLeaf) return;
                r.Mesh.Block(Surf.Dark, V(vv + 1.15f, 0, uu + d.Width / 2 + t + .12f), .2f, .08f, .13f, .02f); r.Mesh.Block(Surf.LightGreen, V(vv + 1.2f, .08f, uu + d.Width / 2 + t + .12f), .025f, .006f, .07f);
            });
        }
    }

    /// <summary>Inside faces of a hole through a wall, going back by depth.</summary>
    private static void Lining(MeshBuilder b, Wall w, Hole h, float depth, Surf s)
    {
        Vector3 P(float u, float v, float d) => w.Point(u, v, -d); var up = Vector3.UnitY;
        Face(b, s, P(h.U0, h.V0, 0), P(h.U1, h.V0, 0), P(h.U1, h.V0, depth), P(h.U0, h.V0, depth), up); Face(b, s, P(h.U0, h.V1, 0), P(h.U1, h.V1, 0), P(h.U1, h.V1, depth), P(h.U0, h.V1, depth), -up);
        Face(b, s, P(h.U0, h.V0, 0), P(h.U0, h.V1, 0), P(h.U0, h.V1, depth), P(h.U0, h.V0, depth), w.U); Face(b, s, P(h.U1, h.V0, 0), P(h.U1, h.V1, 0), P(h.U1, h.V1, depth), P(h.U1, h.V0, depth), -w.U);
    }

    private void Window(CutWindow c)
    {
        var r = m.Rooms[c.Room]; b = r.Mesh; var o = ship.Openings[c.Opening]; var t = c.Tunnel;
        var w = r.Walls.MinBy(q => Vector3.Dot(q.Normal, o.Normal with { Y = 0 }))!; float u0 = w.UOf(t.Min), u1 = w.UOf(t.Max); if (u0 > u1) (u0, u1) = (u1, u0);
        float depth = MathF.Abs(Vector3.Dot(t.Max - t.Min, w.Normal)); var h = new Hole(u0, u1, t.Min.Y - r.Floor, t.Max.Y - r.Floor, true);
        if (c.Lean > 0) { Windscreen(c, w, h, depth); return; }
        Lining(b, w, h, depth, Surf.WallDark);
        if (c.IsGate) { if (c.IsRamp) TailRamp(c, w); else HangarDoors(c, w); return; }
        // Pane near the outside, visible from both sides
        float d = depth - .12f; Vector3 A = w.Point(u0, h.V0, -d), B = w.Point(u1, h.V0, -d), C = w.Point(u1, h.V1, -d), D = w.Point(u0, h.V1, -d); Face(b, Surf.Clear, A, B, C, D, w.Normal); Face(b, Surf.Clear, A, B, C, D, -w.Normal);
        if (u1 - u0 < 4 || c.IsField) return;
        int n = (int)((u1 - u0) / 2.4f); for (int i = 1; i < n; i++) { float u = u0 + (u1 - u0) * i / n; b.Beam(Surf.Dark, w.Point(u, (h.V0 + h.V1) / 2, -d + .1f), w.Point(u, (h.V0 + h.V1) / 2, -d - .2f), .1f, h.V1 - h.V0, .1f); }
    }
}
