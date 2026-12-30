using System.Numerics;
using BadDerelict.Core.Geometry;

namespace BadDerelict.Core.Interiors;

/// <summary>How a yard shapes its escape pods. All of them hold the same cabin.</summary>
/// <param name="Section">Cross-section around the middle of the cabin, counter-clockwise. It has to enclose <see cref="EscapePod.CabinHalf"/> with some wall to spare.</param>
/// <param name="Nose">Rings from the end of the cabin to the front window: distance, and size of the section there.</param>
/// <param name="Extra">Ornaments, drawn with z pointing out of the ship from the hatch, and y = 0 in the middle of the cabin.</param>
public sealed record PodShape(Vector2[] Section, (float At, float Size)[] Nose, bool Round, Action<MeshBuilder> Extra)
{
    /// <summary>Square with its corners cut off.</summary>
    public static Vector2[] Octagon(float half, float cut) { float c = half - cut; return [new(half, -c), new(half, c), new(c, half), new(-c, half), new(-half, c), new(-half, -c), new(-c, -half), new(c, -half)]; }
    /// <summary>Something between a circle and a square.</summary>
    public static Vector2[] Cushion(float half, float exponent, int n) => [.. Enumerable.Range(0, n).Select(i => { float a = MathF.Tau * (i + .5f) / n, c = MathF.Cos(a), s = MathF.Sin(a); return half * new Vector2(MathF.Sign(c) * MathF.Pow(MathF.Abs(c), 2 / exponent), MathF.Sign(s) * MathF.Pow(MathF.Abs(s), 2 / exponent)); })];
}

/// <summary>
/// A capsule in a berth in the ship's flank. The cabin is a room, the shell around it a <see cref="Mover"/>, and the cabin travels along when
/// that moves. Two doors, one behind the other, open together: the ship keeps one and the pod takes the other.
/// </summary>
/// <param name="Out">Direction of launch, port or starboard.</param>
/// <param name="Skin">How far the ship's flank is from the hatch.</param>
public sealed record EscapePod(Room Room, Mover Shell, Vector3 Out, float Skin, PodShape Shape)
{
    public const float Deep = 2.3f, CabinHalf = 1.2f, Tall = 2.5f, Flight = 45;
    public const int Seats = 4;
}

public sealed partial class Planner
{
    /// <summary>One pod at each end of the corridors on two decks. Either flank alone has seats for the whole crew.</summary>
    private void Pods(PodShape shape, Hulls.Hull house, params Room[] corridors)
    {
        int n = 0; foreach (var c in corridors) foreach (float side in new[] { 1f, -1f })
        {
            float x = side > 0 ? c.Box.Max.X : -c.Box.Min.X, z = c.Box.Centre.Z, y = c.Floor, skin = 0; string name = $"escape_pod_{++n}";
            for (int i = 0; i <= 6; i++) for (int k = -2; k <= 2; k++) skin = MathF.Max(skin, house.HalfWidthAt(z + k * .8f, y - .3f + i * .5f));
            var r = Named(name, "escape pod", side * (x + Gap), side * (x + Gap + EscapePod.Deep), y, EscapePod.Tall, z - EscapePod.CabinHalf, z + EscapePod.CabinHalf);
            Connect(c, r, new(side * (x + Gap / 2), y, z), X * side, 1.56f, 2.3f);
            var shell = new Mover(name, "escape_pod", name, new(side * (x + Gap), y + EscapePod.Tall / 2, z)) { Slide = X * side * EscapePod.Flight };
            m.Pods.Add(new(r, shell, X * side, skin - x - Gap, shape));

            // Front window, at the end of the nose
            float end = x + Gap + shape.Nose[^1].At, v0 = 1.2f, v1 = 1.95f, w = .5f; var f = r.Walls[side > 0 ? 1 : 0]; float u = f.UOf(new(0, 0, z)); f.Holes.Add(new(u - w, u + w, v0, v1, true));
            ship.Openings.Add(new(-1, new(side * end, y + (v0 + v1) / 2, z), X * side, w * 2, v1 - v0)); m.Windows.Add(new(ship.Openings.Count - 1, r.Id, Box.Of(new(f.Origin.X, y + v0, z - w), new(side * end, y + v1, z + w)), 1.5f) { IsPod = true });
        }
    }
}

public sealed partial class RoomBuilder
{
    /// <summary>Whatever becomes solid while the pod's cabin is built belongs to the pod.</summary>
    private void Aboard(Room r, Action build)
    {
        int n = m.Solids.Count; build(); if (m.PodOf(r) is not { } pod || m.Solids.Count == n) return;
        var at = -pod.Shell.Pivot; pod.Shell.Solids.AddRange(m.Solids.Skip(n).Select(q => new Box(q.Min + at, q.Max + at))); m.Solids.RemoveRange(n, m.Solids.Count - n);
    }

    /// <summary>What has to go from the hull for a berth and the way out of it.</summary>
    private static Box Berth(EscapePod p) { var o = p.Shell.Pivot; float h = Reach(p) + .13f; return Box.Of(o - V(p.Out.X * .13f, h, h), o + V(p.Out.X * (MathF.Max(p.Skin, p.Shape.Nose[^1].At) + 1.2f), h, h)); }
    private static float Reach(EscapePod p) => p.Shape.Section.Max(q => MathF.Max(MathF.Abs(q.X), MathF.Abs(q.Y))) + .06f;

    private void Pod(EscapePod p)
    {
        var q = p.Shell.Mesh; var s = p.Shape; q.MinSize = ship.Mesh.MinSize * .5f; var axis = Shapes.Frame(Vector3.Zero, Vector3.Cross(Vector3.UnitY, p.Out), Vector3.UnitY, p.Out); m.Movers.Add(p.Shell);
        const float doorHalf = .78f, doorTop = 2.3f - EscapePod.Tall / 2, low = -EscapePod.Tall / 2, w0 = 1.2f + low, w1 = 1.95f + low;
        Vector2 Edge(Vector2 a, float hw, float y0, float y1) { float c = (y0 + y1) / 2, h = (y1 - y0) / 2, k = 1 / MathF.Max(MathF.Abs(a.X) / hw, MathF.Abs(a.Y) / h); return new(a.X * k, c + a.Y * k); } // same direction, on a rectangle
        q.With(axis, () =>
        {
            var sec = s.Section; q.SmoothDegrees = s.Round ? 50 : 20;
            // From behind: hatch frame, glowing ring of the motors, flank, nose
            Loft(q, Surf.Dark, sec, a => Edge(a, doorHalf, low, doorTop), -.02f, a => a * .84f, -.02f); Loft(q, Surf.Glow, sec, a => a * .84f, -.02f, a => a * .92f, -.02f); Loft(q, Surf.Dark, sec, a => a * .92f, -.02f, a => a, .12f);
            (float at, float k)[] body = [(.12f, 1), (.5f, 1), (.5f, .975f), (.6f, .975f), (.6f, 1), (1.5f, 1), (1.5f, .975f), (1.6f, .975f), (1.6f, 1), (EscapePod.Deep + .06f, 1)];
            for (int i = 0; i + 1 < body.Length; i++) { var (a, e) = (body[i], body[i + 1]); Loft(q, i % 4 != 0 ? Surf.Dark : i == 4 ? Surf.Accent : Surf.Hull, sec, v => v * a.k, a.at, v => v * e.k, e.at); }
            var last = (At: EscapePod.Deep + .06f, Size: 1f);
            foreach (var n in s.Nose[..^1]) { var a = last; Loft(q, Surf.Hull, sec, v => v * a.Size, a.At, v => v * n.Size, n.At); last = n; }
            Loft(q, Surf.Hull, sec, v => v * last.Size, last.At, v => Edge(v, .56f, w0 - .06f, w1 + .06f), s.Nose[^1].At); q.SmoothDegrees = 28;
            float z = s.Nose[^1].At, mid = (w0 + w1) / 2; foreach (float e in new[] { -1f, 1f }) { q.Beam(Surf.Dark, V(e * .56f, mid, z - .2f), V(e * .56f, mid, z + .06f), .13f, w1 - w0 + .24f, .1f); q.Beam(Surf.Dark, V(0, mid + e * ((w1 - w0) / 2 + .06f), z - .2f), V(0, mid + e * ((w1 - w0) / 2 + .06f), z + .06f), 1.2f, .13f, .1f); }
            s.Extra(q);
        });

        // The berth stays behind: a square collar with a hole for the pod, a lining, and a wall at the end
        var hull = ship.Mesh; hull.Tint = 1; float r = Reach(p), o = r + .2f, lip = p.Skin + .14f; var hole = s.Section.Select(a => a * (r / (r - .06f))).ToArray();
        hull.With(axis * Matrix4x4.CreateTranslation(p.Shell.Pivot), () =>
        {
            Loft(hull, Surf.Mech, hole, a => a, lip, a => a, -.08f); Loft(hull, Surf.Accent, hole, a => Edge(a, o, -o, o), lip, a => a, lip); Loft(hull, Surf.Mech, hole, a => a, -.08f, a => Edge(a, doorHalf, low, doorTop), -.08f);
            foreach (float e in new[] { -1f, 1f }) { hull.Beam(Surf.Hull, V(e * (o - .05f), 0, -.05f), V(e * (o - .05f), 0, lip + .05f), .12f, 2 * o + .02f, .1f); hull.Beam(Surf.Hull, V(0, e * (o - .05f), -.05f), V(0, e * (o - .05f), lip + .05f), 2 * o, .12f, .1f); }
            foreach (float x in new[] { -1f, 1f }) foreach (float y in new[] { -1f, 1f }) hull.Beam(y > 0 ? Surf.LightWhite : Surf.LightRed, V(x * (o - .24f), y * (o - .24f), lip), V(x * (o - .24f), y * (o - .24f), lip + .05f), .14f, .14f, 0);
        });
        ship.Socket("escape_pod", p.Shell.Pivot + p.Out * lip, p.Out, r * 2);
    }

    /// <summary>Skin between two rings that follow the same section. Seen from outside when the second lies further along z.</summary>
    private static void Loft(MeshBuilder b, Surf s, Vector2[] section, Func<Vector2, Vector2> from, float z0, Func<Vector2, Vector2> to, float z1)
    {
        // Rings of a square need its corners, so long edges are cut into pieces that end there
        Vector2[] ring = section.Length > 12 ? section : [.. section.SelectMany((p, i) => { var n = section[(i + 1) % section.Length]; return new[] { p, (p + n) / 2 }; })];
        for (int i = 0; i < ring.Length; i++) { Vector2 p = ring[i], n = ring[(i + 1) % ring.Length], a = from(p), c = from(n), d = to(n), e = to(p); b.Quad(s, new(a, z0), new(c, z0), new(d, z1), new(e, z1)); }
    }
}

public sealed partial class Furnisher
{
    /// <summary>Four crash seats, knee to knee, and the lever that everybody hopes not to need.</summary>
    private void EscapePodCabin()
    {
        room.KeepClear.Clear(); // knees reach in front of the hatch, but broad shoulders still pass above them
        int half = EscapePod.Seats / 2; for (int i = 0; i < EscapePod.Seats; i++) { var w = room.Walls[2 + i / half]; if (!CrashSeat(w, w.Length / 2 + (i % half - .5f) * 1.04f, i + 1, false)) throw new InvalidOperationException($"Seat {i + 1} does not fit {room.Name}"); }
        var front = room.Walls.First(w => w.Holes.Any(h => h.IsWindow)); var frame = Shapes.Frame(front.Point(front.Length / 2 + .86f, 1.35f, .05f), front.U, Vector3.UnitY, front.Normal);
        b.With(frame, () => { b.Beam(Surf.Accent, V(0, 0, 0), V(0, 0, .05f), .26f, .42f); b.Beam(Surf.Dark, V(0, 0, .05f), V(0, 0, .07f), .1f, .3f); b.Beam(Surf.LightRed, V(0, .1f, .06f), V(0, .1f, .16f), .06f, .06f); b.Beam(Surf.LightRed, V(-.09f, .1f, .16f), V(.09f, .1f, .161f), .05f, .05f); });
        m.Slots.Add(new(room.Id, "launch_lever", Vector3.Transform(V(0, .1f, .16f), frame), front.Normal));
    }
}
