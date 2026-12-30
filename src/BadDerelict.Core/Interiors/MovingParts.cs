using System.Numerics;
using BadDerelict.Core.Geometry;

namespace BadDerelict.Core.Interiors;

/// <summary>Door leaves and hangar doors of crewed ships. Everything here ends up as a <see cref="Mover"/>, never in a room's mesh.</summary>
public sealed partial class RoomBuilder
{
    /// <summary>Sliding leaves inside the gap between two rooms: a pair for wide doors, one pocket door for narrow ones.</summary>
    private void Leaves(Door d)
    {
        var (a, o) = (m.Rooms[d.A], m.Rooms[d.B]); var along = MathF.Abs(d.Normal.X) > .5f ? Vector3.UnitZ : Vector3.UnitX; string group = $"door_{a.Name}_{o.Name}";
        bool pair = d.Width > 1.5f; float w = pair ? d.Width / 2 : d.Width;
        // A single leaf goes where the wall is longer
        var wall = a.Walls.Where(q => MathF.Abs(Vector3.Dot(q.Normal, d.Normal)) > .9f).MinBy(q => MathF.Abs(Vector3.Dot(d.Position - q.Origin, q.Normal)))!; float free = Vector3.Dot(wall.Origin + wall.U * wall.Length / 2 - d.Position, along) >= 0 ? 1 : -1;
        foreach (float s in pair ? new[] { -1f, 1f } : [free])
        {
            var v = new Mover(pair ? $"{group}_{(s < 0 ? "a" : "b")}" : group, "door", group, d.Position - (m.PodOf(o) is null ? Vector3.Zero : d.Normal * .05f) + (pair ? along * s * w / 2 : Vector3.Zero)) { Rooms = [d.A, d.B], Slide = along * s * (w - .06f) }; v.Mesh.MinSize = a.Mesh.MinSize;
            v.Mesh.With(Shapes.Frame(Vector3.Zero, along, Vector3.UnitY, Vector3.Cross(along, Vector3.UnitY)), () =>
            {
                var q = v.Mesh; float h = d.Height; q.Beam(Surf.Hull, V(0, h / 2, -.035f), V(0, h / 2, .035f), w - .01f, h - .01f, 0);
                foreach (float z in new[] { -.04f, .04f })
                {
                    q.Beam(Surf.Accent, V(0, h * .5f, z - .008f), V(0, h * .5f, z + .008f), w - .1f, .2f, 0); q.Beam(Surf.Dark, V(0, .16f, z - .006f), V(0, .16f, z + .006f), w - .06f, .2f, 0);
                    q.Beam(Surf.Trim, V(0, h * .76f, z - .008f), V(0, h * .76f, z + .008f), w * .62f, h * .26f, 0);
                }
            });
            v.Solids.Add(Box.Of(-along * w / 2 - d.Normal * .05f, along * w / 2 + d.Normal * .05f + V(0, d.Height, 0))); m.Movers.Add(v); if (m.PodOf(o) is not { } pod) continue;
            // The pod's own hatch, right behind the ship's
            var hatch = new Mover($"{o.Name}_hatch_{(s < 0 ? "a" : "b")}", "door", group, v.Pivot + d.Normal * .05f) { Rooms = v.Rooms, Slide = v.Slide, Carrier = pod.Shell }; hatch.Mesh.Append(v.Mesh); hatch.Solids.AddRange(v.Solids); m.Movers.Add(hatch);
        }
    }

    /// <summary>Two halves that open like a jaw, outward, so the hull needs no room to swallow them. Also makes the tunnel solid enough to stand in.</summary>
    private void HangarDoors(CutWindow c, Wall wall)
    {
        var t = c.Tunnel; var n = -wall.Normal; var along = Vector3.Cross(Vector3.UnitY, n); float w = MathF.Abs(Vector3.Dot(t.Size, along)), h = t.Size.Y; bool x = MathF.Abs(n.X) > .5f;
        var face = t.Centre with { Y = t.Min.Y } + n * (MathF.Abs(Vector3.Dot(t.Size, n)) / 2 + .02f); var side = x ? Vector3.UnitZ : Vector3.UnitX; const float thick = .4f;
        m.Solids.Add(new(t.Min - V(0, .3f, 0), t.Max with { Y = t.Min.Y })); m.Solids.Add(new(t.Min with { Y = t.Max.Y }, t.Max + V(0, .3f, 0)));
        m.Solids.Add(new(t.Min - side * .3f, x ? t.Max with { Z = t.Min.Z } : t.Max with { X = t.Min.X })); m.Solids.Add(new(x ? t.Min with { Z = t.Max.Z } : t.Min with { X = t.Max.X }, t.Max + side * .3f));
        foreach (bool top in new[] { true, false })
        {
            float dir = top ? -1 : 1, l = h / 2 - .02f;
            var v = new Mover(top ? "hangar_door_upper" : "hangar_door_lower", "hangar_door", "hangar_door", face + V(0, top ? h : 0, 0)) { Rooms = [c.Room], Axis = Vector3.Normalize(Vector3.Cross(V(0, dir, 0), n)), Angle = top ? 100 : 96 }; v.Mesh.MinSize = ship.Mesh.MinSize * .5f;
            var q = v.Mesh; q.With(Shapes.Frame(Vector3.Zero, along, Vector3.UnitY, n), () =>
            {
                q.Beam(Surf.Hull, V(0, dir * l / 2, .06f), V(0, dir * l / 2, thick - .1f), w - .06f, l, 0);
                int ribs = Math.Max(3, (int)(w / 1.9f)); for (int i = 0; i <= ribs; i++) { float u = (w - .5f) * ((float)i / ribs - .5f); foreach (float z in new[] { .03f, thick - .06f }) q.Beam(Surf.Dark, V(u, dir * l / 2, z - .04f), V(u, dir * l / 2, z + .06f), .3f, l - .1f); }
                // Warning stripes along the seam, inside and out
                foreach (float z in new[] { .02f, thick - .06f }) for (int i = 0; i < (int)(w / .7f); i++) q.Beam(i % 2 == 0 ? Surf.Accent : Surf.Dark, V(-w / 2 + .35f + i * .7f, dir * (l - .22f), z), V(-w / 2 + .35f + i * .7f, dir * (l - .22f), z + .07f), .7f, .4f, 0);
                foreach (float u in new[] { -w * .3f, w * .3f }) q.Cylinder(Surf.Metal, V(u - .7f, 0, thick / 2), V(u + .7f, 0, thick / 2), .2f, 12);
            });
            v.Solids.Add(Box.Of(-along * w / 2, along * w / 2 + V(0, dir * l, 0) + n * thick)); m.Movers.Add(v);
        }
    }

    /// <summary>room_kind_number, counted in the order things were placed. Required stations are placed first, so their names exist on every seed.</summary>
    private void NameSlots()
    {
        var seen = new Dictionary<string, int>();
        for (int i = 0; i < m.Slots.Count; i++) { var s = m.Slots[i]; string key = $"{m.Rooms[s.Room].Name}_{s.Kind}"; m.Slots[i] = s with { Name = $"{key}_{seen[key] = seen.GetValueOrDefault(key) + 1}" }; }
    }
}
