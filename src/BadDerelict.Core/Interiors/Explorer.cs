using System.Numerics;
using BadDerelict.Core.Vehicles;

namespace BadDerelict.Core.Interiors;

/// <summary>
/// Somebody walking around in a finished ship, one frame at a time: moves on foot with the rules of <see cref="Walker"/>, opens doors by
/// coming near, and rides lifts and ladders. Vehicles stand on a round piece of ground: one walks up to them, gets in and sits. Knows nothing about input or drawing, so the app and the tests use the same one.
/// </summary>
public sealed class Explorer
{
    public const float EyeHeight = 1.66f;
    private const float DoorReach = 1.9f, DoorSeconds = .35f, GateSeconds = 4, RampReach = 2.8f, RampSeconds = 1.6f, FlightSeconds = 9, WalkSpeed = 2.4f, ClimbSpeed = 1.8f, CarSpeed = 2.6f, BlinkSeconds = .3f, CarDoorReach = 2.2f, CarDoorSeconds = .9f;

    /// <summary>What happens during one part of a trip. Blink is for ships whose lift car is part of the scenery and cannot move.</summary>
    private enum Doing { Walk, Climb, CallCar, Ride, Blink }
    private readonly record struct Leg(Doing What, Vector3 To);
    /// <summary>All leaves of one door, which open together.</summary>
    private sealed record Leaves(string Group, Vector3 Centre, Lift? Lift, EscapePod? Pod);
    /// <summary>A place to get in or out of a lift.</summary>
    private readonly record struct Landing(Vector3 Door, Vector3 Outside);

    private readonly InteriorModel m; private readonly Walker walker;
    private readonly List<Leaves> doors; private readonly Dictionary<string, float> open = [];
    private readonly Dictionary<Lift, List<Landing>> landings; private readonly Mover? car;
    private readonly Queue<Leg> trip = new();
    private readonly List<Slot> seats, entries; private Slot? next; private (Slot Way, bool Out)? through; private Drive drive;
    private float eyeY, carHeight, blink; private bool jumped;

    public Vector3 Feet { get; private set; }
    /// <summary>Follows the feet smoothly, so stairs do not shake the view.</summary>
    public Vector3 Eye => Seat is { } s ? s.Position + new Vector3(0, InteriorModel.SeatedEye, 0) : Feet with { Y = eyeY + GroundHeight } + Drift(Pod);
    /// <summary>The escape pod being stood in.</summary>
    public EscapePod? Pod => m.PodOf(Room);
    /// <summary>Launches all escape pods, or calls them back. Whoever is inside one goes along; feet and collision stay in ship coordinates.</summary>
    public bool PodsWanted { get; set; }
    private bool PodsMoving => m.Pods.Any(p => MathF.Abs(open[p.Shell.Group] - (PodsWanted ? 1 : 0)) > 1e-4f);
    private Vector3 Drift(EscapePod? p) => p is null ? default : p.Shell.Slide * Ease(open[p.Shell.Group]);
    /// <summary>True for a step through a hatch that is closing or has nothing behind it.</summary>
    private bool PodIsShut(float x, float z) => m.Pods.Count > 0 && m.PodOf(m.RoomAt(new(x, Feet.Y + .3f, z))) is var there && there != Pod && (there ?? Pod) is { } p && (PodsWanted || open[p.Shell.Group] > 0);
    public Room? Room => m.IsVehicle ? Seat is null ? null : m.Rooms[0] : m.RoomAt(Feet + new Vector3(0, .3f, 0));

    /// <summary>The seat of a vehicle being sat in.</summary>
    public Slot? Seat { get; private set; }
    /// <summary>Set when the walker has been turned round: which way to look. Whoever moves the head takes it.</summary>
    public Vector3? Facing { get; set; }
    /// <summary>False while the ship is only looked at from afar, so that the doors of a vehicle do not open for nobody.</summary>
    public bool Present { get; set; } = true;
    /// <summary>Holds the doors of a vehicle open. They also open for anybody close by.</summary>
    public bool DoorsWanted { get; set; }
    /// <summary>Steering and suspension wanted; the running gear follows.</summary>
    public Drive DriveWanted { get; set; }
    /// <summary>Turns the wheels, as on a test stand.</summary>
    public bool Rolling { get; set; }
    /// <summary>Size of the ground a vehicle stands on.</summary>
    public static float GroundRadius(InteriorModel m) => 5 + m.Wheels.Max(w => MathF.Max(MathF.Abs(w.Centre.X), MathF.Abs(w.Centre.Z)));
    /// <summary>The body stays where it is, so when the suspension works it is the ground that comes and goes.</summary>
    public float GroundHeight { get; private set; }
    /// <summary>Riding or climbing; walking has to wait.</summary>
    public bool Travelling => trip.Count > 0;
    /// <summary>0 to 1: how dark the view should be while a jump is hidden.</summary>
    public float Blackout => trip.TryPeek(out var leg) && leg.What == Doing.Blink || jumped ? blink : 0;
    public bool GateWanted { get; set; }
    /// <summary>Holds ramps down. They also come down for anybody close by.</summary>
    public bool RampWanted { get; set; }
    /// <summary>Something other than the walker is moving.</summary>
    public bool Moving => Travelling || blink > 0 || BigPartsMoving || doors.Any(d => open[d.Group] is > 0 and < 1);
    public bool GateMoving => MathF.Abs(open["hangar_door"] - (GateWanted ? 1 : 0)) > 1e-4f;
    /// <summary>Hangar doors, ramps or escape pods, which change what the ship looks like from outside.</summary>
    public bool BigPartsMoving => m.IsVehicle && (Rolling || drive.Steer != DriveWanted.Steer || drive.Bounce != DriveWanted.Bounce || doors.Any(d => open[d.Group] is > 0 and < 1 || (open[d.Group] == 1) != Opens(d.Group))) || GateMoving || PodsMoving || m.Ramps.Any(r => MathF.Abs(open[r.Group] - (WantsDown(r) ? 1 : 0)) > 1e-4f);
    private bool WantsDown(Ramp r)
    {
        if (RampWanted) return true; var way = r.Foot - r.Top; var p = r.Top + way * Math.Clamp(Vector3.Dot(Feet - r.Top, way) / way.LengthSquared(), 0, 1);
        return MathF.Abs(p.Y - Feet.Y) < 1.5f && Vector2.Distance(new(p.X, p.Z), new(Feet.X, Feet.Z)) < RampReach;
    }
    /// <summary>True for a step onto a ramp that is still coming down.</summary>
    private bool RampIsUp(float x, float z) => m.Ramps.Any(r => open[r.Group] < .9f && r.Area is var a && x > a.Min.X && x < a.Max.X && z > a.Min.Z && z < a.Max.Z && Feet.Y > a.Min.Y - .3f && Feet.Y < a.Max.Y && !a.Contains(Feet + new Vector3(0, .1f, 0)));

    public Explorer(InteriorModel model)
    {
        m = model; seats = m.IsVehicle ? m.Slots.Where(s => s.Kind.EndsWith("_seat")).ToList() : []; entries = m.IsVehicle ? m.Slots.Where(s => s.Kind == "entry").ToList() : [];
        // Beside a vehicle, its shut doors and its wheels are in the way like everything else
        walker = new(m, null, !m.IsVehicle ? null : m.Movers.SelectMany(v => v.Solids.Select(q => new Box(q.Min + v.Pivot, q.Max + v.Pivot))).Append(new(new(-GroundRadius(m), -.2f, -GroundRadius(m)), new(GroundRadius(m), 0, GroundRadius(m))))); car = m.Movers.FirstOrDefault(v => v.Kind == "lift_car"); open["hangar_door"] = 0;
        landings = m.Lifts.ToDictionary(l => l, l => m.Doors.Where(d => d.A == l.Room || d.B == l.Room)
            .Select(d => new Landing(d.Position, d.Position + (d.A == l.Room ? d.Normal : -d.Normal) * .95f)).DistinctBy(d => MathF.Round(d.Door.Y, 1)).OrderBy(d => d.Door.Y).ToList());
        doors = m.Movers.Where(v => v.Kind == "door").GroupBy(v => v.Group)
            .Select(g => new Leaves(g.Key, g.Aggregate(Vector3.Zero, (sum, v) => sum + v.Pivot) / g.Count(), car is null ? null : m.Lifts.FirstOrDefault(l => g.First().Rooms.Contains(l.Room)), m.Pods.FirstOrDefault(p => g.First().Rooms.Contains(p.Room.Id)))).ToList();
        foreach (var d in doors) open[d.Group] = 0; foreach (var r in m.Ramps) open[r.Group] = 0; foreach (var p in m.Pods) open[p.Shell.Group] = 0;
        if (m.IsVehicle) { Place(entries[0].Position); Facing = entries[0].Forward; } else Place(m.Start);
    }

    /// <summary>How a moving part stands right now.</summary>
    public Matrix4x4 PoseOf(Mover v) => m.IsVehicle ? v.Kind == "ground" ? Matrix4x4.CreateTranslation(0, GroundHeight, 0) : InteriorModel.PoseOf(v, q => Ease(open.GetValueOrDefault(q.Group)), drive) : v == car ? Matrix4x4.CreateTranslation(v.Pivot + new Vector3(0, carHeight, 0)) : v.Pose(Ease(open.GetValueOrDefault(v.Group))) * Matrix4x4.CreateTranslation(v.Carrier is { } c ? c.Slide * Ease(open[c.Group]) : default);
    private static float Ease(float t) => t * t * (3 - 2 * t);

    /// <summary>Puts the walker down at the nearest spot with room to stand.</summary>
    private void Place(Vector3 p)
    {
        trip.Clear(); blink = 0; jumped = false;
        for (float r = 0; r < 3; r += .1f)
            for (int i = 0; i < (r == 0 ? 1 : 16); i++)
            {
                float a = MathF.Tau * i / 16, x = p.X + r * MathF.Cos(a), z = p.Z + r * MathF.Sin(a);
                if (walker.StepTo(x, z, p.Y) is { } y) { Feet = new(x, y, z); eyeY = y + EyeHeight; return; }
            }
        Feet = p; eyeY = p.Y + EyeHeight;
    }

    /// <summary>Goes straight to a room, just inside one of its doors, and tells which way to look. Null if it has no door.</summary>
    public Vector3? Visit(Room room)
    {
        // A lift is a place to pass through, and its car may be elsewhere
        if (m.Lifts.Any(l => l.Room == room.Id) || m.Doors.Where(d => d.A == room.Id || d.B == room.Id).MaxBy(d => d.Width) is not { } door) return null;
        var inward = door.B == room.Id ? door.Normal : -door.Normal; Place(door.Position + inward * .65f); return inward;
    }

    /// <summary>Moves on foot by a distance in x and z. Slides along whatever is in the way.</summary>
    public void Walk(Vector2 by)
    {
        if (Travelling || Seat != null) return;
        int n = Math.Max(1, (int)MathF.Ceiling(by.Length() / .08f)); var step = by / n;
        for (int i = 0; i < n; i++) if (!Try(step.X, step.Y) && !Try(step.X, 0) && !Try(0, step.Y)) return;
        bool Try(float dx, float dz)
        {
            if (dx == 0 && dz == 0) return false;
            float x = Feet.X + dx, z = Feet.Z + dz; if (walker.StepTo(x, z, Feet.Y) is not { } y || ShaftIsEmpty(x, z, y) || RampIsUp(x, z) || PodIsShut(x, z) || m.IsVehicle && x * x + z * z > MathF.Pow(GroundRadius(m) - .3f, 2)) return false;
            Feet = new(x, y, z); return true;
        }
    }

    /// <summary>True for a step into a lift shaft while the car is at another floor.</summary>
    private bool ShaftIsEmpty(float x, float z, float y) =>
        car != null && m.Lifts.Any(l => new Box(l.Shaft.Min, l.Shaft.Max).Contains(new(x, Math.Clamp(y + .1f, l.Shaft.Min.Y, l.Shaft.Max.Y), z)) && !CarIsAt(y));
    private bool CarIsAt(float y) => car is null || MathF.Abs(car.Pivot.Y + carHeight - y) < .15f;

    // ------------------------------------------------------------------ lifts and ladders

    /// <summary>What the keys do here, in words for the screen. Null if nothing.</summary>
    public string? Hint => Travelling ? null : Seat != null ? seats.Count > 1 ? "E  get out    Q  next seat" : "E  get out" : m.IsVehicle ? Entry() is null ? null : "E  get in"
        : Ride is { } r ? $"{r.What}:  {string.Join("    ", new[] { r.Up ? "E  up" : null, r.Down ? "Q  down" : null }.OfType<string>())}" : null;

    private Slot? Entry() => entries.Where(e => Near(e.Position, CarDoorReach)).MinBy(e => Vector3.Distance(e.Position, Feet));
    private bool Opens(string group) => DoorsWanted || (through?.Way ?? (Seat is null && Present ? Entry() : null)) is { } e && e.Name!["entry_".Length..].StartsWith(group);

    /// <summary>Sits down at once, in the driver's seat unless told otherwise.</summary>
    public void Sit(Slot? seat = null) { trip.Clear(); through = null; next = null; Seat = seat ?? seats[0]; Feet = Seat.Position; Facing = Seat.Forward; }

    /// <summary>Gets in or out (1), or changes seats (-1).</summary>
    private bool Board(int direction)
    {
        if (direction < 0 ? Seat is null || seats.Count < 2 : Seat is null && Entry() is null) return false;
        if (direction < 0) next = seats[(seats.IndexOf(Seat!) + 1) % seats.Count];
        else if (Seat is { } from) { var way = entries.MinBy(e => Flat(e.Position, from.Position))!; through = (way, true); next = null; }
        else { var way = Entry()!; through = (way, false); next = seats.MinBy(s => Flat(s.Position, way.Position))!; }
        trip.Enqueue(new(Doing.Blink, default)); return true;
        static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));
    }

    /// <summary>What can be ridden from here: "Lift" or "Ladder", and in which directions.</summary>
    public (string What, bool Up, bool Down)? Ride => Travelling ? null : Way(1) is var up && Way(-1) is var down && (up ?? down) is { } any ? (any.What, up != null, down != null) : null;

    /// <summary>Takes the lift or ladder within reach, one floor up (1) or down (-1).</summary>
    public bool Go(int direction)
    {
        if (Travelling) return false; if (m.IsVehicle) return Board(direction);
        if (Way(direction) is not { } way) return false;
        foreach (var leg in way.Legs) trip.Enqueue(leg); return true;
    }

    private (string What, Leg[] Legs)? Way(int direction)
    {
        foreach (var l in m.Ladders)
        {
            var top = (l.Foot + l.Facing * 1.3f) with { Y = l.TopY }; var end = l.Foot with { Y = l.TopY };
            if (direction > 0 && Near(l.Foot, 1)) return ("Ladder", [new(Doing.Walk, l.Foot), new(Doing.Climb, end), new(Doing.Walk, top)]);
            if (direction < 0 && Near(top, 1)) return ("Ladder", [new(Doing.Walk, top), new(Doing.Walk, end), new(Doing.Climb, l.Foot)]);
        }
        foreach (var (lift, stops) in landings)
        {
            bool inside = lift.Shaft.Contains(Feet + new Vector3(0, .1f, 0)); int here = stops.FindIndex(s => MathF.Abs(s.Door.Y - Feet.Y) < .5f && (inside || Near(s.Outside, 1.3f))), there = here + direction;
            if (here < 0 || there < 0 || there >= stops.Count) continue;
            if (car is null) return ("Lift", [new(Doing.Blink, stops[there].Outside)]);
            Vector3 In(int i) => lift.Shaft.Centre with { Y = stops[i].Door.Y };
            return ("Lift", [new(Doing.CallCar, In(here)), new(Doing.Walk, In(here)), new(Doing.Ride, In(there)), new(Doing.Walk, stops[there].Outside)]);
        }
        return null;
    }
    private bool Near(Vector3 p, float reach) => MathF.Abs(p.Y - Feet.Y) < .5f && Vector2.Distance(new(p.X, p.Z), new(Feet.X, Feet.Z)) < reach;

    // ------------------------------------------------------------------ time

    public void Advance(float seconds)
    {
        foreach (var d in doors)
        {
            // Lift doors stay shut until the car is behind them
            bool wanted = MathF.Abs(d.Centre.Y - Feet.Y) < 1 && Vector2.Distance(new(d.Centre.X, d.Centre.Z), new(Feet.X, Feet.Z)) < DoorReach && (d.Lift is null || CarIsAt(d.Centre.Y) && !(trip.TryPeek(out var now) && now.What == Doing.Ride)) && (d.Pod is null || !PodsWanted && open[d.Pod.Shell.Group] == 0);
            if (m.IsVehicle) wanted = Opens(d.Group);
            open[d.Group] = Toward(open[d.Group], wanted ? 1 : 0, seconds / (m.IsVehicle ? CarDoorSeconds : DoorSeconds));
        }
        if (m.IsVehicle)
        {
            drive = new(Toward(drive.Steer, DriveWanted.Steer, seconds * 1.8f), Toward(drive.Bounce, DriveWanted.Bounce, seconds * 2.5f), drive.Distance + (Rolling ? 2.5f * seconds : 0));
            GroundHeight = m.Movers.Where(v => v.Turns == Turns.Wheel).Min(v => PoseOf(v).Translation.Y - v.Wheel!.Radius);
        }
        open["hangar_door"] = Toward(open["hangar_door"], GateWanted ? 1 : 0, seconds / GateSeconds);
        foreach (var r in m.Ramps) open[r.Group] = Toward(open[r.Group], WantsDown(r) ? 1 : 0, seconds / RampSeconds);
        // A pod leaves once its hatch is shut
        foreach (var d in doors) if (d.Pod is { } p && open[d.Group] == 0) open[p.Shell.Group] = Toward(open[p.Shell.Group], PodsWanted ? 1 : 0, seconds / FlightSeconds);
        bool carried = Travel(seconds);
        eyeY = carried ? Feet.Y + EyeHeight : float.Lerp(eyeY, Feet.Y + EyeHeight, 1 - MathF.Exp(-seconds * 12));
    }

    /// <summary>Continues a trip. True while something carries the walker up or down.</summary>
    private bool Travel(float seconds)
    {
        if (jumped) { blink = Toward(blink, 0, seconds / BlinkSeconds); if (blink == 0) jumped = false; }
        if (!trip.TryPeek(out var leg)) return false;
        bool done = false;
        switch (leg.What)
        {
            case Doing.Blink:
                // The door first
                if (through is { } way && doors.Any(d => Opens(d.Group) && open[d.Group] < .95f)) return false;
                blink = Toward(blink, 1, seconds / BlinkSeconds);
                if (blink == 1 && m.IsVehicle) { if (through is { Out: true } o) { Seat = null; Place(o.Way.Position); Facing = -o.Way.Forward; } else Sit(next); through = null; blink = 1; jumped = true; trip.TryDequeue(out _); }
                else if (blink == 1) { Place(leg.To); blink = 1; jumped = true; } return blink == 1;
            case Doing.CallCar:
                carHeight = Toward(carHeight, leg.To.Y - car!.Pivot.Y, CarSpeed * 1.6f * seconds); done = CarIsAt(leg.To.Y); if (done) carHeight = leg.To.Y - car.Pivot.Y; break;
            case Doing.Walk:
                // Wait for the lift door rather than walk through it
                if (doors.Any(d => d.Lift != null && open[d.Group] < .8f && MathF.Abs(d.Centre.Y - Feet.Y) < .5f && CarIsAt(d.Centre.Y) && Vector3.Distance(d.Centre, Feet) < DoorReach && Vector3.Dot(d.Centre - Feet, leg.To - d.Centre) > 0)) break;
                done = Glide(WalkSpeed); break;
            case Doing.Climb: done = Glide(ClimbSpeed); break;
            case Doing.Ride: done = Glide(CarSpeed); carHeight = Feet.Y - car!.Pivot.Y; break;
        }
        if (done && trip.TryDequeue(out _) && trip.Count == 0 && walker.StepTo(Feet.X, Feet.Z, Feet.Y) is null) Place(Feet);
        return leg.What is Doing.Ride or Doing.Climb;

        bool Glide(float speed) { var way = leg.To - Feet; float l = way.Length(), step = speed * seconds; Feet = l <= step ? leg.To : Feet + way / l * step; return l <= step; }
    }

    private static float Toward(float v, float to, float step) => v < to ? MathF.Min(to, v + step) : MathF.Max(to, v - step);
}
