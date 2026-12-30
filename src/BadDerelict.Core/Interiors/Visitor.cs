using System.Numerics;
using BadDerelict.Core.Geometry;

namespace BadDerelict.Core.Interiors;

/// <summary>
/// Parks a finished dropship on a mothership's dock and merges its rooms, markers and moving parts, so that everything that can walk,
/// draw or export a ship handles the pair without knowing. What belongs to the visitor is called dropship_something.
/// </summary>
public static class Visitor
{
    public const string Name = "dropship";
    private const float Cell = .4f;

    /// <param name="shell">The same craft at <see cref="ShipRecipe.Shell"/>, from which its collision is made.</param>
    public static void Park(ShipModel host, ShipModel craft, ShipModel shell)
    {
        var m = host.Interior!; var v = craft.Interior!; var dock = m.Dock!; var need = DropshipPlan.Size;
        if (dock.Size.X < need.X || dock.Size.Y < need.Y || dock.Size.Z < need.Z) throw new ArgumentException(FormattableString.Invariant($"A dropship is {need.Z} x {need.X} x {need.Y} m and does not fit a hangar made for {dock.Size.Z} x {dock.Size.X} x {dock.Size.Y} m."));
        var at = Shapes.Frame(dock.Ground, Vector3.Cross(Vector3.UnitY, dock.Forward), Vector3.UnitY, dock.Forward); int rooms = m.Rooms.Count, doors = m.Doors.Count, openings = host.Openings.Count;
        Vector3 P(Vector3 p) => Vector3.Transform(p, at); Vector3 D(Vector3 d) => Vector3.TransformNormal(d, at); Box B(Box q) => Box.Of(P(q.Min), P(q.Max)); Box Turned(Box q) => Box.Of(D(q.Min), D(q.Max));

        foreach (var r in v.Rooms) { var n = new Room(r.Id + rooms, r.Kind, B(r.Box)) { Name = $"{Name}_{r.Name}", Visiting = true }; n.Mesh.With(at, () => n.Mesh.Append(r.Mesh)); n.Furniture.AddRange(r.Furniture.Select(B)); m.Rooms.Add(n); }
        m.Doors.AddRange(v.Doors.Select(d => d with { Id = d.Id + doors, A = d.A + rooms, B = d.B + rooms, Position = P(d.Position), Normal = D(d.Normal) }));
        m.Lights.AddRange(v.Lights.Select(l => l with { Room = l.Room + rooms, Position = P(l.Position) }));
        m.Slots.AddRange(v.Slots.Select(s => s with { Room = s.Room + rooms, Position = P(s.Position), Forward = D(s.Forward), Name = $"{Name}_{s.Name}" }));
        host.Openings.AddRange(craft.Openings.Select(o => o with { Position = P(o.Position), Normal = D(o.Normal) }));
        m.Windows.AddRange(v.Windows.Select(w => w with { Opening = w.Opening + openings, Room = w.Room + rooms, Tunnel = B(w.Tunnel) }));
        m.Ramps.AddRange(v.Ramps.Select(r => r with { Group = $"{Name}_{r.Group}", Top = P(r.Top), Foot = P(r.Foot) }));
        m.Solids.AddRange(v.Solids.Select(B));
        foreach (var o in v.Movers)
        {
            var n = new Mover($"{Name}_{o.Name}", o.Kind, $"{Name}_{o.Group}", P(o.Pivot)) { Rooms = [.. o.Rooms.Select(i => i + rooms)], Slide = D(o.Slide), Axis = D(o.Axis), Angle = o.Angle, Stops = o.Stops };
            n.Mesh.With(at with { Translation = Vector3.Zero }, () => n.Mesh.Append(o.Mesh)); n.Solids.AddRange(o.Solids.Select(Turned)); m.Movers.Add(n);
        }
        // The hull is a mover too: a game can fly it away
        var hull = new Mover($"{Name}_hull", "craft", Name, dock.Ground) { Rooms = [dock.Room] }; hull.Mesh.With(at with { Translation = Vector3.Zero }, () => hull.Mesh.Append(craft.Mesh)); hull.Solids.AddRange(Hull(shell).Select(Turned)); m.Movers.Add(hull);
        m.DockTaken = true; m.RampsOpen = 1;
    }

    /// <summary>Boxes that fill the space between skin and cabin, in the craft's own frame. Wings and engines count, the way in does not.</summary>
    private static List<Box> Hull(ShipModel shell)
    {
        var m = shell.Interior!; var (lo, hi) = shell.Bounds(); var found = new List<Box>(); var free = m.Rooms.Select(r => r.Box.Grow(.05f)).Concat(m.Windows.Where(w => w.IsRamp).Select(w => w.Tunnel.Grow(.02f))).Concat(m.Ramps.Select(r => r.Area.Grow(.1f))).ToList();
        int nx = (int)MathF.Ceiling((hi.X - lo.X) / Cell), ny = (int)MathF.Ceiling((hi.Y - lo.Y) / Cell), nz = (int)MathF.Ceiling((hi.Z - lo.Z) / Cell); Box At(int x, int y, int z) => new(lo + new Vector3(x, y, z) * Cell, lo + new Vector3(x + 1, y + 1, z + 1) * Cell);
        for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++)
        {
            int from = -1; for (int z = 0; z <= nz; z++)
            {
                bool full = z < nz && At(x, y, z) is var c && !free.Any(f => f.Overlaps(c)) && shell.Mesh.AnyInside(c); // long runs along the craft become one box
                if (full && from < 0) from = z; else if (!full && from >= 0) { found.Add(new(At(x, y, from).Min, At(x, y, z - 1).Max)); from = -1; }
            }
        }
        return found;
    }
}
