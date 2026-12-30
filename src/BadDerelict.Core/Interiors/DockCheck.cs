using System.Numerics;
using BadDerelict.Core.Geometry;

namespace BadDerelict.Core.Interiors;

/// <summary>What <see cref="DockCheck"/> measured, in metres.</summary>
/// <param name="FlySide">Free space on each side of the craft all the way out, with the hangar doors open.</param>
/// <param name="FlyAbove">The same above it, while it hovers at <see cref="DockCheck.Hover"/>.</param>
/// <param name="WalkAround">Everything can still be reached on foot with the craft parked.</param>
/// <param name="BridgeToArmoury">Walk from the star map to the lockers, by the stairs.</param>
public sealed record DockReport(bool Ok, float FlySide, float FlyAbove, bool RampClear, bool WalkAround, float? BridgeToArmoury, float? ArmouryToHangar);

/// <summary>
/// Flies a box the size of the craft out of the hangar, through the real triangles of hull, room and open doors. Like <see cref="Walker"/>
/// it trusts nothing the planner believes.
/// </summary>
public static class DockCheck
{
    public const float Hover = .4f, Margin = .3f;

    public static DockReport? Run(ShipModel ship)
    {
        if (ship.Interior is not { Dock: { } dock } m) return null;
        var side = Vector3.Abs(Vector3.Cross(Vector3.UnitY, dock.Forward)); var parked = dock.Craft(Hover);
        var meshes = m.Movers.Where(v => v.Kind == "hangar_door").Select(v => v.Placed(1)).Append(ship.Mesh).Append(m.Rooms[dock.Room].Mesh).ToList();
        var way = Box.Of(Vector3.Min(parked.Min, parked.Min + dock.Forward * 150), Vector3.Max(parked.Max, parked.Max + dock.Forward * 150));
        bool Free(Box b) => !meshes.Any(q => q.AnyInside(b));
        float Room(Func<float, Box> grown) { float g = 0; while (g < 3 && Free(grown(g + .1f))) g += .1f; return MathF.Round(g, 1); }
        bool fits = Free(way); float beside = fits ? Room(g => new(way.Min - side * g, way.Max + side * g)) : 0, above = fits ? Room(g => new(way.Min, way.Max + new Vector3(0, g, 0))) : 0;
        bool ramp = !m.Solids.Any(s => s.Max.Y > dock.Ramp.Min.Y + .05f && s.Overlaps(dock.Ramp, .01f));
        // The dock marker itself is under the craft now
        bool walk = new[] { Body.Person, m.Body }.All(b => new Walker(m, b, m.DockTaken ? [] : [dock.Craft()]).Report() is { Leaks: 0, Unreachable.Count: 0, StairsOnlyUnreachable.Count: 0 } w && w.UnreachableSlots.All(q => q.StartsWith("dock ")));
        var feet = new Walker(m, m.Body); Vector3? Spot(string kind) => m.Slots.Where(s => s.Kind == kind).Select(s => (Vector3?)s.Position).FirstOrDefault();
        float? Way(string a, string b) => Spot(a) is { } p && Spot(b) is { } q && feet.Distance(p, q) is { } d ? MathF.Round(d, 1) : null; float? up = Way("star_map_place", "locker"), on = Way("locker", "ramp");
        return new(fits && beside >= Margin && above >= Margin && ramp && walk && up != null && on != null, beside, above, ramp, walk, up, on);
    }
}
