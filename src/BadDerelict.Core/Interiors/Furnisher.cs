using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Interiors;

/// <summary>
/// Fills rooms according to their kind. Every item is tested before it is kept: it may not block a
/// door, cover a window, overlap anything, or cut off any part of the room somebody needs to reach.
/// </summary>
/// <remarks>
/// Items are drawn in a local frame: Y up, back against the wall at z=0, +Z into the room.
/// Free-standing items use their centre as origin instead.
/// </remarks>
/// <param name="glow">Colour of the ship's drive glow, shared by the reactor.</param>
public sealed partial class Furnisher(InteriorModel m, Rng rng, Vector3 glow)
{
    private readonly record struct Mark(string Kind, Vector3 Pos, Vector3 Forward);
    private static Vector3 V(float x, float y, float z) => new(x, y, z);
    private static readonly Vector3 In = -Vector3.UnitZ, Out = Vector3.UnitZ;
    private const float Cell = .2f; private readonly float Reach = m.Body.Clear;

    private Room room = null!; private MeshBuilder b = null!; private Rng r = null!;
    /// <summary>Spots that must stay reachable from the first door.</summary>
    private readonly List<Vector3> stands = [];

    public void Furnish(Room target)
    {
        room = target; b = room.Mesh; r = rng.Fork("furnish" + room.Id); stands.Clear();
        foreach (var d in m.Doors.Where(d => (d.A == room.Id || d.B == room.Id) && d.Position.Y < room.Floor + .5f))
            stands.Add(d.Position + (d.A == room.Id ? -d.Normal : d.Normal) * m.Body.Threshold);
        if (m.Start.Y == room.Floor && room.Box.Contains(m.Start)) { stands.Add(m.Start); room.KeepClear.Add(Box.Of(m.Start - V(.5f, 0, .5f), m.Start + V(.5f, 1.9f, .5f))); }
        if (m.Crew > 0 && CrewedRoom()) return;
        int big = (int)(room.Area / 22);
        switch (room.Kind)
        {
            case "crew cabin": Many(room.Area > 30 ? 3 : 2, Bunk); Lockers(3); Desk(); if (room.Area > 32) Table(1.4f, .8f, 2); Shelf(); if (room.Area > 40) { Sofa(); Lockers(3); } if (r.Chance(.6f)) Pot(); break;
            case "barracks": Many(3 + (int)(room.Area / 9), Bunk); Many(1 + big, () => Lockers(4)); Table(2.0f, .85f, 3); BenchSeat(); break;
            case "brig": Many(2, Bunk); Stall(); Desk(); GunRack(); break;
            case "war room": Holo(3.0f, 1.6f); Many(4, () => Console(2.2f)); Many(2, Rack); break;
            case "hangar": Hangar(); break;
            case "officer cabin": Bed(1.1f); Desk(); Lockers(2); Sofa(); if (room.Area > 34) Table(1.1f, .7f, 0, .45f); Shelf(); Pot(); if (room.Area > 44) { Cabinet(); Pot(); } break;
            case "captain": Bed(1.7f); Table(1.8f, 1, 2); Sofa(); Lockers(2); Shelf(); Shelf(); Desk(); Pot(); Pot(); break;
            case "mess hall": Counter(); if (!Table(2.4f, .85f, 3)) Table(1.6f, .8f, 2); Many(1 + big, () => Table(2.4f, .85f, 3)); Counter(); Vending(); Vending(); Pot(); break;
            case "galley": Counter(); Counter(); Fridge(); Fridge(); Table(1.8f, .9f, 0); Shelf(); break;
            case "med bay": Many(2 + big / 2, MedBed); Console(1.6f); Cabinet(); Cabinet(); Desk(); break;
            case "washroom": Many(2, Stall); Sinks(); Shower(); Shower(); Lockers(2); Stall(); break;
            case "lounge": Sofa(); Sofa(); Table(1.2f, .7f, 0, .45f); Vending(); Shelf(); Pot(); Pot(); break;
            case "observation": Sofa(); Table(1.2f, .7f, 0, .45f); Sofa(); Pot(); Pot(); Shelf(); break;
            case "gym": Many(2 + big / 2, Treadmill); Weights(); Lockers(3); Weights(); break;
            case "briefing": Holo(2.8f, 1.5f); Console(1.8f); Many(1, () => Lockers(2)); Desk(); Pot(); break;
            case "bridge": Bridge(); break;
            case "server room": Many(3 + big * 2, Rack); Many(1 + big, RackIsland); Console(1.6f); break;
            case "workshop": Workbench(); Workbench(); Many(big, Machine); Shelf(); Cabinet(); Crates(); break;
            case "machinery": Many(1 + big, () => MachineIsland(1.8f, 1.9f, 2.6f)); Many(2 + big, Machine); Console(1.2f); Drums(); break;
            case "life support": Many(2 + big, Tank); Many(1 + big / 2, () => MachineIsland(1.6f, 1.7f, 2.4f)); Machine(); Console(1.6f); break;
            case "hydroponics": Many(2 + big, GrowIsland); Many(3, GrowRack); Workbench(); break;
            case "suit room": Many(5 + big * 2, Suit); Many(1 + big, BenchSeat); if (room.Area > 40) Table(1.8f, .8f, 0); Lockers(3); Cabinet(); break;
            case "armoury": Many(3, GunRack); Table(2, .9f, 0, .95f); Lockers(3); Crates(); break;
            case "cargo office": Desk(); Desk(); Cabinet(); Shelf(); Lockers(2); Pot(); break;
            case "storage": Many(3 + big, Shelf); Many(1 + big, Crates); Drums(); break;
            case "corridor": Many((int)(room.Walls.Max(w => w.Length) / 14), CorridorProp); break;
            case "lobby": Crates(); BenchSeat(); Lockers(2); if (room.Area > 50) { Many(2, Crates); Drums(); Many(2, Pot); BenchSeat(); Console(1.6f); Vending(); Sofa(); } break;
            case "cargo passage": Drums(); Crates(); break;
            case "engine room": EngineRoom(); break;
            case "cargo hold": Hold(); break;
            case "loading bay": LoadingBay(); break;
            case "stairs": Stairs(); break;
            case "lift": LiftCar(); break;
        }
        // Big rooms collect stuff over the years
        if (!room.IsPassage && room.Height < 3 && room.Kind != "bridge")
            for (int i = 0; i < (room.Area - 26) / 14; i++) switch (r.Int(0, 6)) { case 0: Shelf(); break; case 1: Crates(); break; case 2: Cabinet(); break; case 3: BenchSeat(); break; case 4: Lockers(2); break; case 5: Pot(); break; default: Machine(); break; }
    }

    private static void Many(int n, Action a) { for (int i = 0; i < n; i++) a(); }

    // ---------------------------------------------------------------- placement

    /// <summary>Tries one exact position. Size is width, height, depth; <paramref name="use"/> asks for standing room in front.</summary>
    private bool Try(Matrix4x4 f, Vector3 size, bool centred, bool use, Action draw, Mark[] marks, Box[]? solids = null)
    {
        Box World(Box q) => Box.Of(Vector3.Transform(q.Min, f), Vector3.Transform(q.Max, f));
        float z0 = centred ? -size.Z / 2 : 0, z1 = z0 + size.Z;
        var box = World(new(V(-size.X / 2, 0, z0), V(size.X / 2, size.Y, z1)));
        if (!room.Box.Grow(.01f).Contains(box.Min) || !room.Box.Grow(.01f).Contains(box.Max)) return false;
        if (room.KeepClear.Any(k => k.Overlaps(box, .01f)) || room.Furniture.Any(k => k.Overlaps(box, .01f))) return false;
        int before = stands.Count; if (use) stands.Add(Vector3.Transform(V(0, 0, z1 + m.Body.Stand), f));
        // Seats line both long sides of a table, so somebody has to be able to get to both
        if (centred && marks.Any(k => k.Kind == "seat")) foreach (float s in new[] { -1f, 1f }) stands.Add(Vector3.Transform(V(0, 0, s * (z1 + m.Body.Stand)), f));
        room.Furniture.Add(box);
        if (!Connected()) { room.Furniture.RemoveAt(room.Furniture.Count - 1); stands.RemoveRange(before, stands.Count - before); return false; }
        foreach (var q in solids ?? [new(V(-size.X / 2, 0, z0), V(size.X / 2, size.Y, z1))]) m.Solids.Add(World(q));
        foreach (var k in marks) m.Slots.Add(new(room.Id, k.Kind, Vector3.Transform(k.Pos, f), Vector3.Normalize(Vector3.TransformNormal(k.Forward, f))));
        float tint = b.Tint; b.Tint = r.Range(.9f, 1.1f); b.With(f, draw); b.Tint = tint;
        return true;
    }

    /// <summary>Against a wall, preferring corners and neighbours so rooms look arranged rather than sprinkled.</summary>
    private bool OnWall(float w, float h, float d, bool use, Action draw) => OnWall(w, h, d, use, draw, null, []);
    private bool OnWall(float w, float h, float d, bool use, Action draw, params Mark[] marks) => OnWall(w, h, d, use, draw, null, marks);
    private bool OnWall(float w, float h, float d, bool use, Action draw, Box[]? solids, params Mark[] marks)
    {
        var c = new List<(float score, Wall wall, float u)>();
        foreach (var wall in room.Walls)
            for (float u = w / 2 + .08f; u <= wall.Length - w / 2 - .08f; u += .24f)
            {
                if (!wall.Free(u - w / 2, u + w / 2, .06f, 0, h)) continue;
                float edge = MathF.Min(u - w / 2, wall.Length - u - w / 2); var p = wall.Point(u, 0, d / 2);
                float near = room.Furniture.Count == 0 ? 9 : room.Furniture.Min(q => Vector3.Distance(q.Centre with { Y = 0 }, p with { Y = 0 }));
                c.Add((r.Next() * 1.5f + (edge < .3f ? 1 : 0) + (near < w * 1.3f ? .5f : 0), wall, u));
            }
        foreach (var (_, wall, u) in c.OrderByDescending(q => q.score).Take(m.Crew > 0 ? 400 : 40))
            if (Try(Shapes.Frame(wall.Point(u, 0, .08f), wall.U, Vector3.UnitY, wall.Normal), V(w, h, d), false, use, draw, marks, solids)) return true;
        return false;
    }

    /// <summary>Free-standing, as close to the middle as the room allows.</summary>
    private bool OnFloor(float w, float h, float d, bool use, Action draw, params Mark[] marks) => OnFloor(w, h, d, use, .75f, draw, null, marks);
    private bool OnFloor(float w, float h, float d, bool use, float margin, Action draw, Box[]? solids, params Mark[] marks)
    {
        var c = new List<(float score, Matrix4x4 f)>(); var mid = room.Box.Centre;
        foreach (bool turn in new[] { false, true })
        {
            float hx = (turn ? d : w) / 2 + margin, hz = (turn ? w : d) / 2 + margin; float sg = r.Chance(.5f) ? 1 : -1; var fz = turn ? V(sg, 0, 0) : V(0, 0, sg);
            for (float x = room.Box.Min.X + hx; x <= room.Box.Max.X - hx; x += .4f)
                for (float z = room.Box.Min.Z + hz; z <= room.Box.Max.Z - hz; z += .4f)
                    c.Add((MathF.Abs(x - mid.X) + MathF.Abs(z - mid.Z) + r.Next() * .8f, Shapes.Frame(V(x, room.Floor, z), Vector3.Cross(Vector3.UnitY, fz), Vector3.UnitY, fz)));
        }
        foreach (var (_, f) in c.OrderBy(q => q.score).Take(160)) if (Try(f, V(w, h, d), true, use, draw, marks, solids)) return true;
        return false;
    }

    /// <summary>Flood fill at floor level: can somebody still get from the first door to everything that matters?</summary>
    private bool Connected()
    {
        if (stands.Count < 2) return true;
        var o = room.Box.Min; int nx = (int)(room.Box.Size.X / Cell) + 1, nz = (int)(room.Box.Size.Z / Cell) + 1; var seen = new bool[nx * nz];
        foreach (var q in room.Furniture)
        {
            if (q.Min.Y > room.Floor + m.Body.Height + .05f || q.Max.Y < room.Floor + .3f) continue;
            int x0 = Math.Max(0, (int)MathF.Ceiling((q.Min.X - Reach - o.X) / Cell)), x1 = Math.Min(nx - 1, (int)((q.Max.X + Reach - o.X) / Cell)), z0 = Math.Max(0, (int)MathF.Ceiling((q.Min.Z - Reach - o.Z) / Cell)), z1 = Math.Min(nz - 1, (int)((q.Max.Z + Reach - o.Z) / Cell));
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) seen[z * nx + x] = true;
        }
        int Id(Vector3 p) => Math.Clamp((int)MathF.Round((p.Z - o.Z) / Cell), 1, nz - 2) * nx + Math.Clamp((int)MathF.Round((p.X - o.X) / Cell), 1, nx - 2);
        for (int x = 0; x < nx; x++) seen[x] = seen[(nz - 1) * nx + x] = true;
        for (int z = 0; z < nz; z++) seen[z * nx] = seen[z * nx + nx - 1] = true;
        // Broad shoulders need more than the outermost cell along the walls
        if (m.Crew > 0) for (int z = 0; z < nz; z++) for (int x = 0; x < nx; x++) if (MathF.Min(MathF.Min(x, z) * Cell, MathF.Min(room.Box.Size.X - x * Cell, room.Box.Size.Z - z * Cell)) < m.Body.Radius + .02f) seen[z * nx + x] = true;
        if (stands.Any(p => seen[Id(p)])) return false;
        var want = stands.Select(Id).ToHashSet(); var queue = new Queue<int>(); int s = Id(stands[0]); queue.Enqueue(s); seen[s] = true;
        while (queue.Count > 0)
        {
            int i = queue.Dequeue(); if (want.Remove(i) && want.Count == 0) return true;
            foreach (int j in new[] { i - 1, i + 1, i - nx, i + nx }) if (!seen[j]) { seen[j] = true; queue.Enqueue(j); }
        }
        return false;
    }

    // ---------------------------------------------------------------- small building blocks

    private void Legs(Surf s, float w, float d, float h, float t = .06f, float z = 0) { foreach (float x in new[] { -1f, 1f }) foreach (float q in new[] { -1f, 1f }) b.Block(s, V(x * (w / 2 - t), 0, z + q * (d / 2 - t)), t, h, t); }

    /// <summary>Slightly tilted display on a stand, facing +Z.</summary>
    private void Screen(float x, float y, float z, float w, float h, bool stand = true)
    {
        if (stand) b.Beam(Surf.Trim, V(x, y - .12f, z), V(x, y + h * .3f, z), .06f, .04f);
        b.Beam(Surf.Dark, V(x, y + h / 2, z), V(x, y + h / 2, z + .05f), w, h, .06f);
        float a = w / 2 - .03f, t = y + h - .03f, u = y + .03f, f = z + .055f; b.Quad(Surf.Screen, V(x - a, u, f), V(x + a, u, f), V(x + a, t, f), V(x - a, t, f));
        // Dark bars break the glow into something that reads as a user interface
        for (int i = 0; i < 4; i++) { float yy = float.Lerp(u, t, (i + .6f) / 4.4f), l = a * r.Range(.4f, 1.5f); b.Beam(Surf.Dark, V(x - a + l / 2 + .02f, yy, f), V(x - a + l / 2 + .02f, yy, f + .004f), l, (t - u) * .09f, 0); }
    }

    /// <summary>Pipe with square elbows and a collar at each, which suits right-angled runs better than a mitred sweep.</summary>
    private void Tube(Surf s, Vector3[] path, float radius, int segs = 8)
    {
        for (int i = 0; i + 1 < path.Length; i++) { b.Cylinder(s, path[i], path[i + 1], radius, segs, 0); if (i > 0 && radius > .03f) { var d = Vector3.Normalize(path[i + 1] - path[i]); var e = Vector3.Normalize(path[i - 1] - path[i]); b.Cylinder(s, path[i] - d * radius * 1.2f, path[i] + d * radius * 1.5f, radius * 1.25f, segs); b.Cylinder(s, path[i], path[i] + e * radius * 1.5f, radius * 1.25f, segs); } }
    }

    private void Chair(float x, float z, float dir = -1)
    {
        b.Cylinder(Surf.Trim, V(x, 0, z), V(x, .4f, z), .05f, 8); b.Cylinder(Surf.Dark, V(x, 0, z), V(x, .04f, z), .24f, 10);
        b.Block(Surf.Fabric, V(x, .4f, z), .46f, .09f, .46f, .04f); b.Beam(Surf.Fabric, V(x, .82f, z - dir * .2f), V(x, .82f, z - dir * .28f), .42f, .6f, .15f);
    }

    private void Box3(Surf s, float x, float y, float z, float w, float h, float d) { b.Block(s, V(x, y, z), w, h, d, .025f); b.Block(Surf.Dark, V(x, y + h * .42f, z), w + .012f, h * .1f, d + .012f); }

    private void Clutter(float w, float y, float z, float d)
    {
        for (float x = -w / 2 + .2f; x < w / 2 - .15f; x += r.Range(.28f, .6f))
        {
            if (r.Chance(.35f)) continue; float s = r.Range(.16f, .34f), h = r.Range(.12f, .36f);
            if (r.Chance(.25f)) b.Cylinder(r.Pick(Surf.Metal, Surf.Accent), V(x, y, z), V(x, y + h, z), s * .4f, 10); else Box3(r.Pick(Surf.Metal, Surf.Hull, Surf.Accent, Surf.Dark, Surf.Fabric), x, y, z, s, h, MathF.Min(d, s * r.Range(.8f, 1.4f)));
        }
    }

    // ---------------------------------------------------------------- living

    private void Bunk() => OnWall(2.1f, 2.0f, .95f, true, () =>
    {
        foreach (float x in new[] { -1.02f, 1.02f }) b.Block(Surf.Trim, V(x, 0, .47f), .06f, 2, .94f, .02f);
        foreach (float y in new[] { .35f, 1.3f })
        {
            b.Beam(Surf.Trim, V(-1, y, .47f), V(1, y, .47f), .92f, .1f); b.Beam(Surf.Fabric, V(-.95f, y + .12f, .46f), V(.95f, y + .12f, .46f), .84f, .14f, .3f);
            b.Beam(Surf.Decal, V(-.9f, y + .23f, .46f), V(-.6f, y + .23f, .46f), .5f, .1f, .4f); b.Beam(Surf.Accent, V(.0f, y + .2f, .46f), V(.9f, y + .2f, .46f), .88f, .05f, .3f);
            b.Beam(Surf.Lamp, V(-.95f, y + .55f, .06f), V(-.6f, y + .55f, .06f), .05f, .05f, 0);
        }
        for (int i = 0; i < 4; i++) b.Beam(Surf.Metal, V(.6f, .35f + i * .3f, .97f), V(.95f, .35f + i * .3f, .97f), .03f, .03f);
        b.Beam(Surf.Dark, V(-.7f, .14f, .5f), V(-.1f, .14f, .5f), .8f, .24f, .05f); b.Beam(Surf.Dark, V(.1f, .14f, .5f), V(.7f, .14f, .5f), .8f, .24f, .05f);
    }, new Mark("bunk", V(0, .55f, .46f), Vector3.UnitX), new Mark("bunk", V(0, 1.5f, .46f), Vector3.UnitX));

    private void Bed(float w) => OnWall(2.15f, .75f, w, true, () =>
    {
        b.Block(Surf.Trim, V(0, 0, w / 2), 2.1f, .3f, w, .03f); b.Beam(Surf.Fabric, V(-1, .4f, w / 2), V(1.02f, .4f, w / 2), w * .94f, .2f, .3f); b.Beam(Surf.Decal, V(-.1f, .51f, w / 2), V(1, .51f, w / 2), w * .98f, .06f, .3f);
        for (int i = 0; i < (w > 1.4f ? 2 : 1); i++) { float z = w > 1.4f ? w * (.27f + i * .46f) : w / 2; b.Beam(Surf.Decal, V(-.95f, .55f, z), V(-.6f, .55f, z), .6f, .12f, .4f); }
        b.Block(Surf.Trim, V(-1.05f, 0, w / 2), .07f, .75f, w, .02f);
    }, new Mark("bed", V(0, .6f, w / 2), Vector3.UnitX));

    private void Lockers(int n) => OnWall(n * .56f, 1.95f, .5f, true, () =>
    {
        for (int i = 0; i < n; i++)
        {
            float x = (i - (n - 1) / 2f) * .56f; b.Tint = r.Range(.85f, 1.1f); b.Block(Surf.Hull, V(x, .06f, .24f), .53f, 1.88f, .46f, .02f); b.Block(Surf.Dark, V(x, 0, .24f), .5f, .06f, .4f);
            for (int k = 0; k < 4; k++) b.Beam(Surf.Dark, V(x, 1.62f + k * .055f, .465f), V(x, 1.62f + k * .055f, .475f), .3f, .02f, 0); b.Beam(Surf.Metal, V(x + .19f, 1.02f, .46f), V(x + .19f, 1.02f, .5f), .03f, .16f);
            if (r.Chance(.4f)) b.Beam(Surf.Accent, V(x - .08f, 1.4f, .465f), V(x - .08f, 1.4f, .475f), .2f, .09f, 0);
        }
    }, new Mark("locker", V(0, 1, .3f), Out));

    private void Desk() => OnWall(1.4f, 1.3f, 1.3f, m.Crew > 0, () =>
    {
        b.Block(Surf.Trim, V(0, .7f, .34f), 1.4f, .05f, .68f, .015f); b.Block(Surf.Hull, V(.48f, 0, .33f), .4f, .7f, .6f, .02f); b.Block(Surf.Trim, V(-.66f, 0, .33f), .05f, .7f, .6f);
        for (int i = 0; i < 3; i++) b.Beam(Surf.Dark, V(.48f, .14f + i * .21f, .63f), V(.48f, .14f + i * .21f, .64f), .3f, .02f, 0);
        Screen(-.15f, .86f, .15f, .62f, .38f); b.Block(Surf.Dark, V(-.15f, .75f, .45f), .44f, .025f, .16f); Clutter(.5f, .75f, .2f, .2f); b.Cylinder(Surf.Decal, V(.35f, .75f, .5f), V(.35f, .85f, .5f), .04f, 8); Chair(-.12f, 1.0f);
    }, [new(V(-.7f, 0, 0), V(.7f, .75f, .68f)), new(V(-.36f, 0, .76f), V(.12f, .5f, 1.24f))], new Mark("seat", V(-.12f, .49f, 1), In), new Mark("terminal", V(-.15f, 1.05f, .2f), Out), new Mark("prop_small", V(.3f, .75f, .3f), Out));

    private void Shelf() => OnWall(1.7f, 2.05f, .52f, true, () =>
    {
        foreach (float x in new[] { -.83f, .83f }) foreach (float z in new[] { .04f, .48f }) b.Block(Surf.Trim, V(x, 0, z), .05f, 2.05f, .05f);
        for (int i = 0; i < 4; i++) { float y = .12f + i * .56f; b.Block(Surf.Trim, V(0, y - .03f, .26f), 1.68f, .03f, .5f); if (i < 4) Clutter(1.6f, y, .26f, .42f); }
    }, new Mark("loot", V(0, .7f, .3f), Out), new Mark("prop_small", V(.4f, 1.24f, .3f), Out));

    private void Cabinet() => OnWall(1.2f, 2.0f, .45f, true, () =>
    {
        b.Block(Surf.Decal, V(0, .08f, .21f), 1.18f, 1.9f, .4f, .02f); b.Beam(Surf.Dark, V(0, 1, .405f), V(0, 1, .415f), .015f, 1.8f, 0);
        foreach (float x in new[] { -.3f, .3f }) { b.Beam(Surf.Glass, V(x, 1.45f, .405f), V(x, 1.45f, .42f), .46f, .75f, 0); b.Beam(Surf.Metal, V(x * .25f, .9f, .4f), V(x * .25f, .9f, .45f), .025f, .2f); }
    }, new Mark("loot", V(0, 1, .3f), Out));

    private void Sofa() => OnWall(2.0f, .85f, .85f, true, () =>
    {
        b.Block(Surf.Trim, V(0, 0, .42f), 1.95f, .16f, .8f); foreach (float x in new[] { -.46f, .46f }) { b.Beam(Surf.Fabric, V(x, .32f, .22f), V(x, .32f, .84f), .88f, .26f, .3f); b.Beam(Surf.Fabric, V(x, .6f, .03f), V(x, .6f, .26f), .88f, .5f, .3f); }
        foreach (float x in new[] { -.96f, .96f }) b.Beam(Surf.Fabric, V(x, .36f, .02f), V(x, .36f, .84f), .14f, .46f, .3f);
        if (r.Chance(.6f)) b.With(Matrix4x4.CreateRotationZ(.3f) * Matrix4x4.CreateTranslation(.62f, .62f, .32f), () => b.Beam(Surf.Accent, Vector3.Zero, V(0, 0, .12f), .36f, .36f, .3f));
    }, new Mark("seat", V(-.46f, .45f, .5f), Out), new Mark("seat", V(.46f, .45f, .5f), Out));

    private bool Table(float w, float d, int seats, float h = .75f) => OnFloor(w, h + .3f, seats > 0 ? d + 1.3f : d, false, () =>
    {
        b.Beam(Surf.Trim, V(-w / 2, h - .03f, 0), V(w / 2, h - .03f, 0), d, .06f, .2f); foreach (float x in new[] { -w * .32f, w * .32f }) { b.Block(Surf.Trim, V(x, 0, 0), .1f, h - .06f, d * .5f, .02f); b.Block(Surf.Dark, V(x, 0, 0), .16f, .05f, d * .8f, .02f); }
        for (int i = 0; i < 4; i++) { if (r.Chance(.35f)) continue; float x = (i - 1.5f) * w * .22f, z = r.Range(-.25f, .25f) * d; if (r.Chance(.5f)) b.Cylinder(r.Pick(Surf.Decal, Surf.Metal, Surf.Accent), V(x, h, z), V(x, h + .1f, z), .04f, 8); else b.Block(r.Pick(Surf.Dark, Surf.Decal), V(x, h, z), .26f, .02f, .18f, .01f); }
        for (int i = 0; i < seats; i++) foreach (float s in new[] { -1f, 1f }) { float x = w * ((i + .5f) / seats - .5f), z = s * (d / 2 + .32f); b.Cylinder(Surf.Trim, V(x, 0, z), V(x, .42f, z), .045f, 8); b.Cylinder(Surf.Fabric, V(x, .4f, z), V(x, .48f, z), .19f, 14); b.Cylinder(Surf.Dark, V(x, 0, z), V(x, .03f, z), .17f, 12); }
    }, [new Mark("table", V(0, h, 0), Out), .. Enumerable.Range(0, seats).SelectMany(i => new[] { -1f, 1f }.Select(s => new Mark("seat", V(w * ((i + .5f) / seats - .5f), .48f, s * (d / 2 + .32f)), V(0, 0, -s))))]);

    private void Pot() => OnWall(.5f, 1.4f, .5f, false, () =>
    {
        b.Block(Surf.Dark, V(0, 0, .25f), .4f, .38f, .4f, .05f); for (int i = 0; i < 16; i++) { float a = i * 2.4f, l = r.Range(.25f, .42f), h = r.Range(.5f, .95f); Leaf(V(0, .36f, .25f), a, l * .6f, h); }
    });

    private void Leaf(Vector3 o, float a, float reach, float h)
    {
        var d = V(MathF.Cos(a), 0, MathF.Sin(a)); var s = V(-d.Z, 0, d.X) * .055f; var p = o + d * reach * .5f + V(0, h * .65f, 0); var t = o + d * reach + V(0, h * r.Range(.75f, 1), 0);
        b.Tri3(Surf.Plant, o, p + s, p - s); b.Tri3(Surf.Plant, o, p - s, p + s); b.Tri3(Surf.Plant, p - s, p + s, t); b.Tri3(Surf.Plant, p + s, p - s, t);
    }

    private void Counter() => OnWall(2.6f, 2.2f, .65f, true, () =>
    {
        b.Block(Surf.Hull, V(0, .08f, .31f), 2.58f, .8f, .58f); b.Block(Surf.Dark, V(0, 0, .28f), 2.5f, .08f, .5f); b.Block(Surf.Metal, V(0, .88f, .32f), 2.6f, .05f, .64f, .01f);
        for (int i = 0; i < 4; i++) { float x = (i - 1.5f) * .64f; b.Beam(Surf.Trim, V(x, .5f, .6f), V(x, .5f, .62f), .58f, .7f, .02f); b.Beam(Surf.Dark, V(x, .76f, .62f), V(x, .76f, .65f), .3f, .03f); }
        b.Block(Surf.Dark, V(-.7f, .93f, .32f), .6f, .015f, .46f); foreach (float x in new[] { -.84f, -.56f }) b.Cylinder(Surf.LightRed, V(x, .945f, .32f), V(x, .95f, .32f), .09f, 16);
        Tube(Surf.Metal, [V(.7f, .93f, .12f), V(.7f, 1.25f, .12f), V(.7f, 1.25f, .32f), V(.7f, 1.15f, .34f)], .02f); b.Block(Surf.Dark, V(.7f, .932f, .36f), .5f, .004f, .34f);
        b.Block(Surf.Hull, V(0, 1.6f, .18f), 2.58f, .58f, .34f, .02f); b.Beam(Surf.Lamp, V(-1.1f, 1.58f, .3f), V(1.1f, 1.58f, .3f), .04f, .02f, 0); Clutter(.7f, .93f, .2f, .2f);
    }, new Mark("counter", V(0, .93f, .35f), Out), new Mark("prop_small", V(0, .93f, .35f), Out));

    private void Fridge() => OnWall(.8f, 2.05f, .72f, true, () => { b.Block(Surf.Metal, V(0, .05f, .34f), .78f, 1.98f, .66f, .03f); b.Beam(Surf.Dark, V(-.28f, 1.3f, .67f), V(-.28f, 1.3f, .71f), .03f, .6f); b.Beam(Surf.Dark, V(0, .75f, .665f), V(0, .75f, .68f), .74f, .02f, 0); b.Beam(Surf.Screen, V(.18f, 1.6f, .665f), V(.18f, 1.6f, .68f), .14f, .08f, 0); }, new Mark("loot", V(0, 1, .4f), Out));
    private void Vending() => OnWall(.95f, 2.0f, .75f, true, () =>
    {
        b.Block(Surf.Accent, V(0, .04f, .36f), .93f, 1.94f, .7f, .04f); b.Beam(Surf.Dark, V(-.1f, 1.25f, .7f), V(-.1f, 1.25f, .72f), .6f, 1.1f, 0); for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) if (r.Chance(.8f)) b.Beam(r.Pick(Surf.Decal, Surf.Metal, Surf.Hull), V(-.32f + x * .145f, .82f + y * .27f, .72f), V(-.32f + x * .145f, .82f + y * .27f, .74f), .09f, .16f, .2f);
        b.Beam(Surf.Lamp, V(-.1f, 1.83f, .72f), V(-.1f, 1.83f, .735f), .58f, .03f, 0); b.Beam(Surf.Screen, V(.33f, 1.35f, .7f), V(.33f, 1.35f, .72f), .16f, .24f, 0); b.Beam(Surf.Dark, V(-.1f, .4f, .7f), V(-.1f, .4f, .72f), .6f, .2f, 0);
    }, new Mark("vending", V(0, 1.2f, .75f), Out));

    private void Stall() => OnWall(1.05f, 2.05f, 1.4f, true, () =>
    {
        foreach (float x in new[] { -.5f, .5f }) b.Block(Surf.Wall, V(x, .12f, .7f), .04f, 1.9f, 1.38f); b.Beam(Surf.Wall, V(0, 1.07f, 1.36f), V(0, 1.07f, 1.4f), .92f, 1.8f, .01f); b.Beam(Surf.LightGreen, V(.3f, 1.1f, 1.4f), V(.3f, 1.1f, 1.41f), .07f, .03f, 0); b.Beam(Surf.Trim, V(-.3f, 1.07f, 1.4f), V(-.3f, 1.07f, 1.44f), .03f, .2f);
    });
    private void Shower() => OnWall(1.0f, 2.1f, 1.0f, true, () =>
    {
        b.Block(Surf.Metal, V(0, 0, .5f), 1, .06f, 1); foreach (float x in new[] { -.48f, .48f }) b.Block(Surf.Wall, V(x, .06f, .5f), .04f, 2.0f, .98f); Tube(Surf.Metal, [V(0, 1, .06f), V(0, 2, .06f), V(0, 2, .35f)], .02f); b.Cylinder(Surf.Metal, V(0, 1.98f, .36f), V(0, 1.94f, .36f), .1f, 12); b.Cylinder(Surf.Dark, V(0, .061f, .5f), V(0, .065f, .5f), .07f, 12);
    }, new Box[] { new(V(-.5f, 0, 0), V(-.46f, 2.06f, 1)), new(V(.46f, 0, 0), V(.5f, 2.06f, 1)), new(V(-.5f, 0, 0), V(.5f, .06f, 1)) });
    private void Sinks() => OnWall(2.2f, 2.0f, .55f, true, () =>
    {
        b.Block(Surf.Trim, V(0, .72f, .27f), 2.2f, .14f, .54f, .02f); foreach (float x in new[] { -.72f, 0, .72f }) { b.Cylinder(Surf.Decal, V(x, .845f, .3f), V(x, .875f, .3f), .19f, 16); Tube(Surf.Metal, [V(x, .86f, .08f), V(x, 1.05f, .08f), V(x, 1.05f, .22f)], .018f); Tube(Surf.Metal, [V(x, .72f, .2f), V(x, .4f, .2f), V(x, .4f, .02f)], .03f); }
        b.Beam(Surf.Glass, V(0, 1.55f, .02f), V(0, 1.55f, .05f), 2.1f, .75f, 0); b.Beam(Surf.Lamp, V(-1, 1.97f, .06f), V(1, 1.97f, .06f), .05f, .05f, 0);
    }, new Mark("sink", V(0, .86f, .3f), Out));

    private void Treadmill() => OnWall(.85f, 1.35f, 1.8f, true, () => { b.Block(Surf.Trim, V(0, 0, .95f), .8f, .14f, 1.65f, .03f); b.Block(Surf.Dark, V(0, .14f, .98f), .55f, .012f, 1.5f); foreach (float x in new[] { -.36f, .36f }) { b.Beam(Surf.Trim, V(x, .1f, .3f), V(x, 1.15f, .2f), .06f, .06f); b.Beam(Surf.Dark, V(x, 1.0f, .22f), V(x, .95f, .75f), .05f, .05f); } Screen(0, 1.05f, .14f, .5f, .28f, false); }, new Mark("exercise", V(0, .16f, .95f), In));
    private void Weights() => OnWall(2.0f, 1.1f, .6f, true, () => { foreach (float x in new[] { -.9f, .9f }) b.Block(Surf.Trim, V(x, 0, .3f), .08f, 1.05f, .5f); for (int s = 0; s < 3; s++) { b.Beam(Surf.Trim, V(-.95f, .25f + s * .35f, .3f), V(.95f, .25f + s * .35f, .3f), .3f, .04f); for (int i = 0; i < 6; i++) { float x = -.72f + i * .29f, q = .05f + s * .012f; b.Cylinder(Surf.Metal, V(x, .35f + s * .35f, .16f), V(x, .35f + s * .35f, .44f), .02f, 6); foreach (float z in new[] { .17f, .35f }) b.Cylinder(Surf.Dark, V(x, .35f + s * .35f, z), V(x, .35f + s * .35f, z + .09f), q + .02f, 10); } } });
    private void BenchSeat() => OnWall(1.8f, .5f, .45f, true, () => { b.Beam(Surf.Fabric, V(-.9f, .44f, .23f), V(.9f, .44f, .23f), .42f, .08f); foreach (float x in new[] { -.7f, .7f }) b.Block(Surf.Trim, V(x, 0, .23f), .08f, .4f, .36f); }, new Mark("seat", V(-.4f, .48f, .25f), Out), new Mark("seat", V(.4f, .48f, .25f), Out));

    // ---------------------------------------------------------------- working

    private void ConsoleShape(float w, float h)
    {
        b.Extrude2(Surf.Hull, w, [new(0, 0), new(.5f, 0), new(.6f, h * .78f), new(.62f, h * .82f), new(.3f, h), new(0, h)]); b.Block(Surf.Dark, V(0, 0, .5f), w * .96f, .1f, .08f);
        // Sloped control deck
        var s0 = V(0, h * .82f, .62f); var d = Vector3.Normalize(V(0, h * .18f, -.32f)); var n = Vector3.Cross(Vector3.UnitX, d) * -1; if (n.Y < 0) n = -n;
        b.With(Shapes.Frame(s0, Vector3.UnitX, n, Vector3.Cross(Vector3.UnitX, n)), () => { float sgn = Vector3.Dot(Vector3.Cross(Vector3.UnitX, n), d) > 0 ? 1 : -1; int k = Math.Max(2, (int)(w / .42f)); for (int i = 0; i < k; i++) { float x = w * ((i + .5f) / k - .5f), z = sgn * .17f; if (i % 2 == 0) { b.Block(Surf.Dark, V(x, 0, z), .34f, .012f, .24f); b.Block(Surf.Screen, V(x, .012f, z), .28f, .003f, .18f); } else for (int q = 0; q < 9; q++) b.Block(r.Pick(Surf.Dark, Surf.Dark, Surf.Decal, Surf.Accent, Surf.LightRed, Surf.LightGreen), V(x + (q % 3 - 1) * .09f, 0, z + (q / 3 - 1) * .075f), .05f, .015f, .04f); } });
    }

    private void Console(float w) => OnWall(w, 1.75f, .65f, true, () => { ConsoleShape(w, 1.0f); int k = Math.Max(1, (int)(w / .75f)); for (int i = 0; i < k; i++) Screen(w * ((i + .5f) / k - .5f), 1.15f, .08f, w / k * .86f, .5f); }, new Mark("console", V(0, .9f, .5f), Out));

    private void MedBed() => OnWall(.95f, 1.9f, 2.1f, true, () =>
    {
        b.Block(Surf.Decal, V(0, .1f, 1.1f), .6f, .45f, 1.5f, .08f); b.Beam(Surf.Trim, V(0, .62f, .15f), V(0, .62f, 2.08f), .9f, .1f); b.Beam(Surf.Decal, V(0, .72f, .2f), V(0, .72f, 2.04f), .8f, .12f, .3f); b.Beam(Surf.Fabric, V(0, .8f, .25f), V(0, .8f, .6f), .5f, .08f, .4f);
        Screen(-.2f, 1.3f, .06f, .45f, .4f, false); b.Cylinder(Surf.Metal, V(.38f, 0, .2f), V(.38f, 1.85f, .2f), .018f, 6); b.Block(Surf.Clear, V(.38f, 1.5f, .26f), .1f, .22f, .04f);
    }, new Mark("med_bed", V(0, .8f, 1.1f), Out));

    private void Workbench() => OnWall(2.2f, 1.85f, .75f, true, () =>
    {
        b.Block(Surf.Metal, V(0, .84f, .37f), 2.2f, .07f, .74f, .015f); Legs(Surf.Trim, 2.1f, .68f, .84f, .08f, .37f); b.Block(Surf.Trim, V(0, .22f, .37f), 2.05f, .03f, .6f); Clutter(2, .25f, .35f, .5f); Clutter(1.9f, .91f, .22f, .3f);
        b.Beam(Surf.Dark, V(0, 1.45f, 0), V(0, 1.45f, .04f), 2.1f, .7f, .02f); for (int i = 0; i < 9; i++) { float x = -.9f + i * .225f, l = r.Range(.15f, .4f); b.Beam(r.Pick(Surf.Metal, Surf.Accent, Surf.Metal), V(x, 1.7f - l / 2, .04f), V(x, 1.7f - l / 2, .07f), r.Range(.03f, .07f), l); }
        b.Block(Surf.Accent, V(.8f, .91f, .55f), .2f, .16f, .26f, .04f);
    }, new Mark("workbench", V(0, .91f, .4f), Out), new Mark("loot", V(-.5f, .91f, .45f), Out));

    private void Machine() => OnWall(1.6f, 2.1f, .9f, true, () => { b.Block(Surf.Trim, V(0, 0, .42f), 1.58f, .12f, .84f, .02f); b.Block(Surf.Hull, V(0, .12f, .3f), 1.5f, 1.95f, .56f, .05f); b.With(Shapes.Frame(V(0, 1.05f, .58f), Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitY), () => Greebles.Patch(b, r, 1.35f, 1.7f, .22f, 1, 4)); b.Block(Surf.LightGreen, V(.6f, 1.9f, .6f), .05f, .04f, .02f); }, new Mark("repair", V(0, 1.1f, .9f), Out));
    private void MachineIsland(float w, float h, float d) => OnFloor(w, h, d, true, () => { b.Block(Surf.Trim, Vector3.Zero, w, .15f, d, .03f); b.Block(Surf.Hull, V(0, .15f, 0), w * .8f, h * .55f, d * .84f, .12f); b.At(V(0, .15f + h * .55f, 0), () => Greebles.Patch(b, r, w * .7f, d * .74f, h * .24f, 1, 4)); foreach (float s in new[] { -1f, 1f }) b.With(Shapes.Frame(V(s * w * .4f, .15f + h * .27f, 0), V(0, -s, 0), V(s, 0, 0), V(0, 0, 1)), () => Greebles.Patch(b, r, h * .4f, d * .74f, .14f, 1, 4)); }, new Mark("repair", V(0, 1, d / 2), Out));
    private void Tank() => OnWall(1.2f, 2.25f, 1.2f, false, () => { b.Block(Surf.Trim, V(0, 0, .6f), 1.15f, .15f, 1.15f, .03f); b.Tank(r.Pick(Surf.Metal, Surf.Hull, Surf.Decal), V(0, .15f, .6f), V(0, 2.2f, .6f), .52f, 20); foreach (float y in new[] { .75f, 1.6f }) b.With(Shapes.Frame(V(0, y, .6f), Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY), () => b.ArcBand(Surf.Dark, .53f, .03f, .06f, 0, 360, 20)); Tube(Surf.Metal, [V(.4f, .5f, .95f), V(.52f, .5f, 1.1f), V(.52f, 1.5f, 1.1f), V(.35f, 1.5f, .9f)], .035f); b.Beam(Surf.Decal, V(0, 1.2f, 1.1f), V(0, 1.2f, 1.14f), .2f, .2f, .3f); });
    private void Rack() => OnWall(.65f, 2.1f, .9f, true, RackShape(false));
    private void RackIsland() => OnFloor(2.6f, 2.1f, .9f, true, () => { for (int i = 0; i < 4; i++) b.At(V((i - 1.5f) * .65f, 0, -.45f), RackShape(true)); }, new Mark("server", V(0, 1.1f, .5f), Out));
    private Action RackShape(bool both) => () =>
    {
        b.Block(Surf.Dark, V(0, 0, .44f), .63f, 2.08f, .84f, .02f); foreach (bool back in both ? new[] { false, true } : [false]) for (int i = 0; i < 14; i++)
            { float y = .16f + i * .135f, z = back ? .015f : .865f, f = back ? -1 : 1; b.Beam(Surf.Trim, V(0, y, z), V(0, y, z + f * .012f), .52f, .11f, 0); if (r.Chance(.75f)) for (int k = 0; k < 3; k++) if (r.Chance(.6f)) b.Beam(r.Pick(Surf.LightGreen, Surf.LightGreen, Surf.Screen, Surf.LightRed), V(-.2f + k * .05f, y, z + f * .012f), V(-.2f + k * .05f, y, z + f * .016f), .02f, .015f, 0); }
    };
    private void GrowShape(float w, float z)
    {
        foreach (float x in new[] { -w / 2 + .04f, w / 2 - .04f }) b.Block(Surf.Trim, V(x, 0, z), .06f, 2.1f, .6f);
        for (int i = 0; i < 3; i++) { float y = .3f + i * .62f; b.Block(Surf.Decal, V(0, y, z), w - .1f, .12f, .58f, .02f); b.Beam(Surf.GlowGrow, V(-w / 2 + .1f, y + .56f, z), V(w / 2 - .1f, y + .56f, z), .12f, .02f, 0); for (float x = -w / 2 + .18f; x < w / 2 - .1f; x += .2f) foreach (float q in new[] { -.15f, .15f }) if (r.Chance(.88f)) for (int k = 0; k < 6; k++) Leaf(V(x, y + .11f, z + q), k * 1.05f + x * 9, r.Range(.08f, .15f), r.Range(.14f, .36f)); }
    }
    private void GrowRack() => OnWall(1.8f, 2.1f, .65f, true, () => GrowShape(1.8f, .32f), new Mark("crop", V(0, 1.1f, .4f), Out));
    private void GrowIsland() => OnFloor(2.6f, 2.1f, .65f, true, () => GrowShape(2.6f, 0), new Mark("crop", V(0, 1.1f, .2f), Out));
    private void Suit() => OnWall(.8f, 2.15f, .6f, true, SuitStand, new Mark("space_suit", V(0, .1f, .33f), Out));
    private void SuitStand()
    {
        b.Block(Surf.Trim, V(0, 0, .1f), .78f, 2.1f, .1f, .02f); b.Block(Surf.Trim, V(0, 0, .32f), .78f, .1f, .55f, .02f); b.Beam(Surf.Lamp, V(-.3f, 2.08f, .3f), V(.3f, 2.08f, .3f), .06f, .03f, 0); var s = r.Pick(Surf.Decal, Surf.Accent);
        foreach (float x in new[] { -.12f, .12f }) { b.Beam(s, V(x, .22f, .33f), V(x, .95f, .33f), .2f, .22f, .3f); b.Block(Surf.Dark, V(x, .1f, .37f), .2f, .16f, .32f, .05f); }
        b.Beam(s, V(0, .92f, .33f), V(0, 1.52f, .33f), .48f, .3f, .3f); foreach (float x in new[] { -.32f, .32f }) { b.Beam(s, V(x, 1.48f, .33f), V(x * 1.03f, .92f, .36f), .16f, .17f, .3f); b.Block(Surf.Dark, V(x * 1.03f, .8f, .36f), .13f, .13f, .13f, .03f); } b.Tank(s, V(0, 1.5f, .34f), V(0, 1.86f, .34f), .19f, 14); b.Beam(Surf.Glass, V(0, 1.69f, .4f), V(0, 1.69f, .535f), .24f, .18f, .35f); b.Beam(Surf.Dark, V(0, 1.25f, .47f), V(0, 1.25f, .54f), .24f, .2f, .15f);
    }
    private void GunRack() => OnWall(1.6f, 2.0f, .4f, true, () => { b.Block(Surf.Dark, V(0, .1f, .06f), 1.58f, 1.9f, .1f, .02f); b.Block(Surf.Trim, V(0, .1f, .2f), 1.58f, .3f, .36f, .02f); for (int i = 0; i < 7; i++) { if (r.Chance(.25f)) continue; float x = -.66f + i * .22f; b.Beam(Surf.Dark, V(x, .42f, .22f), V(x, .85f, .2f), .05f, .13f); b.Beam(Surf.Metal, V(x, .82f, .2f), V(x, 1.5f, .17f), .045f, .05f); b.Beam(Surf.Accent, V(x, .8f, .24f), V(x, .95f, .24f), .055f, .07f); } b.Beam(Surf.Metal, V(-.78f, 1.35f, .2f), V(.78f, 1.35f, .2f), .02f, .03f); }, new Mark("weapon_rack", V(0, 1, .3f), Out));

    private void Crates() => OnWall(1.7f, 1.5f, .95f, true, () => { Box3(r.Pick(Surf.Hull, Surf.Metal), -.4f, 0, .46f, .85f, .7f, .8f); Box3(r.Pick(Surf.Accent, Surf.Hull), .48f, 0, .4f, .65f, .55f, .65f); if (r.Chance(.7f)) b.With(Matrix4x4.CreateRotationY(.2f) * Matrix4x4.CreateTranslation(-.35f, .7f, .45f), () => Box3(r.Pick(Surf.Metal, Surf.Accent), 0, 0, 0, .6f, .5f, .55f)); if (r.Chance(.5f)) Box3(Surf.Dark, .5f, .55f, .4f, .4f, .3f, .4f); }, new Mark("loot", V(.48f, .55f, .4f), Out));
    private void Drums() => OnWall(1.4f, .95f, .75f, true, () => { foreach (float x in new[] { -.35f, .32f }) { var s = r.Pick(Surf.Accent, Surf.Metal, Surf.Hull); b.Cylinder(s, V(x, 0, .36f), V(x, .92f, .36f), .29f, 18, .08f); foreach (float y in new[] { .3f, .6f }) b.Cylinder(s, V(x, y, .36f), V(x, y + .03f, .36f), .31f, 18); } }, new Mark("loot", V(0, .92f, .36f), Out));

    private void CorridorProp()
    {
        switch (r.Int(0, 3))
        {
            case 0: OnWall(.4f, 1.3f, .2f, false, () => { b.Beam(Surf.Dark, V(0, .95f, 0), V(0, .95f, .05f), .34f, .7f, .05f); b.Tank(Surf.LightCase, V(0, .68f, .12f), V(0, 1.18f, .12f), .075f, 12); b.Cylinder(Surf.Dark, V(0, 1.16f, .12f), V(0, 1.26f, .12f), .025f, 8); }, new Mark("extinguisher", V(0, .95f, .15f), Out)); break;
            case 1: OnWall(.7f, .55f, .36f, false, () => Box3(r.Pick(Surf.Metal, Surf.Accent), 0, 0, .18f, .62f, .42f, .34f), new Mark("loot", V(0, .42f, .18f), Out)); break;
            case 2: OnWall(1.0f, 1.9f, .28f, false, () => { b.Block(Surf.Hull, V(0, .5f, .12f), .95f, 1.3f, .22f, .02f); b.Beam(Surf.Accent, V(0, 1.62f, .23f), V(0, 1.62f, .24f), .9f, .08f, 0); foreach (float x in new[] { -.24f, .24f }) { b.Beam(Surf.Trim, V(x, 1.05f, .225f), V(x, 1.05f, .245f), .42f, .95f, .02f); b.Beam(Surf.Dark, V(x * .3f, 1.05f, .24f), V(x * .3f, 1.05f, .27f), .02f, .14f); } }, new Mark("loot", V(0, 1.1f, .25f), Out)); break;
            default: OnWall(1.2f, .52f, .36f, false, () => { b.Beam(Surf.Trim, V(-.6f, .46f, .18f), V(.6f, .46f, .18f), .34f, .05f); foreach (float x in new[] { -.45f, .45f }) b.Beam(Surf.Trim, V(x, .42f, .03f), V(x, .44f, .3f), .05f, .05f); }, new Mark("seat", V(0, .48f, .2f), Out)); break;
        }
    }

    // ---------------------------------------------------------------- set pieces

    private void Holo(float w, float d) => OnFloor(w, 1.0f, d, true, () =>
    {
        b.Block(Surf.Trim, Vector3.Zero, w * .7f, .7f, d * .6f, .05f); b.Block(Surf.Hull, V(0, .7f, 0), w, .22f, d, .06f); b.Block(Surf.Dark, V(0, .92f, 0), w * .88f, .01f, d * .8f); for (int i = 0; i < 9; i++) b.Block(Surf.Screen, V((i - 4) * w * .095f, .93f, 0), .012f, .004f, d * .76f); for (int i = 0; i < 5; i++) b.Block(Surf.Screen, V(0, .93f, (i - 2) * d * .18f), w * .84f, .004f, .012f);
        for (int i = 0; i < 5; i++) b.Block(r.Pick(Surf.LightRed, Surf.LightGreen, Surf.Screen), V(r.Range(-.4f, .4f) * w, .934f, r.Range(-.35f, .35f) * d), .07f, .02f, .05f);
    }, new Mark("holo_table", V(0, .95f, 0), Out));

    private void PilotSeat(Vector3 p, float s = 1)
    {
        b.At(p, () => { b.Cylinder(Surf.Dark, Vector3.Zero, V(0, .06f, 0), .34f * s, 14); b.Cylinder(Surf.Trim, V(0, .05f, 0), V(0, .38f * s, 0), .08f, 10); b.Beam(Surf.Fabric, V(0, .45f * s, .3f), V(0, .45f * s, -.3f), .56f * s, .14f, .3f); b.Beam(Surf.Fabric, V(0, .5f * s, .28f), V(0, 1.2f * s, .42f), .54f * s, .13f, .3f); b.Beam(Surf.Fabric, V(0, 1.24f * s, .42f), V(0, 1.45f * s, .44f), .3f * s, .11f, .3f); foreach (float x in new[] { -.35f, .35f }) { b.Beam(Surf.Trim, V(x * s, .7f * s, .26f), V(x * s, .7f * s, -.22f), .1f, .07f); b.Block(Surf.Screen, V(x * s, .74f * s, -.12f), .07f, .004f, .1f); } });
    /// <summary>Pilot's station with its seat, centred at u along a wall.</summary>
    }

    private bool Helm(Wall f, float u) =>
            Try(Shapes.Frame(f.Point(u, 0, .1f), f.U, Vector3.UnitY, f.Normal), V(2.4f, 1.5f, 1.75f), false, false, () => { ConsoleShape(2.4f, .8f); PilotSeat(V(0, 0, 1.15f), .82f); }, [new("pilot_seat", V(0, .45f, 1.15f), In), new("console", V(0, .8f, .45f), Out)], [new(V(-1.2f, 0, 0), V(1.2f, .8f, .65f)), new(V(-.3f, 0, .85f), V(.3f, 1.1f, 1.6f))]);

    private void Bridge()
    {
        var f = room.Walls[3]; float mid = f.Length / 2;
        // Helm stations under the viewport: low enough to see over, seats facing the bow
        foreach (float x in new[] { -5.1f, -1.75f, 1.75f, 5.1f })
            Helm(f, mid + x);
        float cz = room.Box.Max.Z - 5.2f, cx = room.Box.Centre.X; var y = Vector3.UnitY;
        Try(Shapes.Frame(V(cx, room.Floor, cz), -Vector3.UnitX, y, -Vector3.UnitZ), V(2.4f, 1.8f, 2.2f), true, false, () => { b.Block(Surf.Trim, Vector3.Zero, 2.3f, .18f, 2.1f, .05f); PilotSeat(V(0, .18f, .15f)); foreach (float x in new[] { -.85f, .85f }) { b.Beam(Surf.Trim, V(x, .18f, -.4f), V(x, .95f, -.45f), .1f, .1f); Screen(x, .95f, -.5f, .5f, .34f, false); } }, [new("captain_seat", V(0, .65f, .15f), In)]);
        // Two rows of duty stations flank the captain, all facing the bow
        foreach (float z in new[] { cz + .4f, cz - 2.9f }) foreach (float x in new[] { -5.6f, 5.6f })
            Try(Shapes.Frame(V(cx + x, room.Floor, z + 1.1f), -Vector3.UnitX, y, -Vector3.UnitZ), V(3.2f, 1.5f, 1.8f), false, false, () => { ConsoleShape(3.2f, .95f); foreach (float q in new[] { -.8f, .8f }) { Screen(q, 1.08f, .08f, 1.1f, .42f); Chair(q, 1.2f, -1); } }, [new("seat", V(-.8f, .49f, 1.2f), In), new("seat", V(.8f, .49f, 1.2f), In), new("console", V(0, .9f, .45f), Out)], [new(V(-1.6f, 0, 0), V(1.6f, 1.4f, .65f)), new(V(-1.05f, 0, .95f), V(-.55f, .5f, 1.45f)), new(V(.55f, 0, .95f), V(1.05f, .5f, 1.45f))]);
        Many(3, () => Console(2.2f)); Holo(2.2f, 1.2f); Many(3, () => Console(1.6f)); Lockers(2); Many(2, Rack);
    }

    private static readonly Surf[] ContainerPaint = [Surf.Hull, Surf.Metal, Surf.Accent, Surf.Dark, Surf.Hull];

    /// <summary>Containers on a grid, leaving lanes. Lower under the catwalks.</summary>
    private void Stacks(int want, float laneX0, float laneX1)
    {
        room.KeepClear.Add(new(V(laneX0, room.Floor, room.Box.Min.Z), V(laneX1, room.Floor + 3, room.Box.Max.Z)));
        var c = new List<Vector3>(); for (float x = room.Box.Min.X + 1.6f; x < room.Box.Max.X - 1.5f; x += .5f) for (float z = room.Box.Min.Z + 4.2f; z < room.Box.Max.Z - 4.1f; z += 1.1f) c.Add(V(x, room.Floor, z));
        foreach (var p in c.OrderBy(q => MathF.Min(MathF.Abs(q.X - laneX0), MathF.Abs(q.X - laneX1)) * .25f + r.Next() * 3))
        {
            if (want <= 0) return; bool under = MathF.Max(MathF.Abs(p.X - room.Box.Min.X), 0) < 3 || room.Box.Max.X - p.X < 3; int n = under ? r.Int(1, 2) : r.Int(1, 3); float tilt = 0;
            if (Try(Matrix4x4.CreateTranslation(p), V(2.44f, 2.5f * n, 6.1f), true, false, () => { for (int i = 0; i < n; i++) b.At(V(r.Range(-.05f, .05f), 1.25f + i * 2.5f, tilt), () => ShipParts.Container(b, r.Pick(ContainerPaint), 2.44f, 2.44f, 6)); }, [new("cargo", V(0, 2.5f * n, 0), Out)])) want--;
        }
    }

    private void Hold() { Catwalk(); Stacks((int)(room.Area / 34), -1.2f, 4.2f); Many(3, Crates); Many(2, Drums); Console(1.6f); Lockers(3); }

    private void LoadingBay()
    {
        // Big outer door on the bow wall, painted lanes on the floor
        var w = room.Walls[3]; float dw = MathF.Min(room.Box.Size.X * .62f, 13); b.With(w.Frame, () => { float z = w.Length / 2; b.Block(Surf.Trim, V(3.3f, 0, z), 6.6f, .3f, dw + 1.2f, .1f); for (int i = 0; i < 6; i++) b.Block(i % 2 == 0 ? Surf.Hull : Surf.Dark, V(.55f + i * 1.05f, .3f, z), .98f, .16f, dw, .06f); foreach (float s in new[] { -1f, 1f }) b.Block(Surf.LightRed, V(6.8f, .1f, z + s * dw / 2), .16f, .16f, .3f, .04f); });
        room.KeepClear.Add(Box.Of(w.Point(w.Length / 2 - dw / 2, 0), w.Point(w.Length / 2 + dw / 2, 3, 4))); stands.Add(w.Point(w.Length / 2, 0, 1.4f)); m.Slots.Add(new(room.Id, "cargo_door", w.Point(w.Length / 2, 0, .5f), w.Normal));
        for (int i = 0; i < 2; i++) b.Block(Surf.Accent, V(i == 0 ? 1.6f : 7.2f, room.Floor + .002f, room.Box.Centre.Z), .14f, .004f, room.Box.Size.Z - 1);
        Loader();
        Stacks((int)(room.Area / 60), 1.4f, 7.4f); Many(3, Crates); Many(2, Drums); Console(1.6f); Lockers(4); Suit(); Suit();
    }

    private void Loader() => OnFloor(2.0f, 2.3f, 3.6f, true, () =>
        {
            // Loader: cab, mast and forks
            b.Block(Surf.Accent, V(0, .35f, .5f), 1.7f, .75f, 2.2f, .15f); b.Block(Surf.Dark, V(0, .2f, .4f), 1.5f, .15f, 2.2f); foreach (float x in new[] { -.8f, .8f }) foreach (float z in new[] { -.3f, 1.2f }) b.Cylinder(Surf.Dark, V(x - .14f, .38f, z), V(x + .14f, .38f, z), .38f, 18);
            Legs(Surf.Dark, 1.4f, 1.3f, 2.2f, .08f, .3f); b.Block(Surf.Accent, V(0, 2.2f, .3f), 1.5f, .08f, 1.5f, .03f); b.At(V(0, .65f, 0), () => Chair(0, .55f)); foreach (float x in new[] { -.4f, .4f }) { b.Beam(Surf.Metal, V(x, .1f, -.85f), V(x, 2.25f, -.85f), .12f, .16f); b.Beam(Surf.Metal, V(x, .16f, -.9f), V(x, .13f, -1.78f), .16f, .06f); } b.Beam(Surf.Trim, V(-.55f, .5f, -.95f), V(.55f, .5f, -.95f), .06f, .6f);
        }, new Mark("vehicle", V(0, 0, 0), In));

    /// <summary>Two ranks of fighters, noses to the launch openings, with a service lane between them. Narrow hangars get one rank and the lane beside it.</summary>
    private void Hangar()
    {
        Catwalk(); var (lo, hi) = (room.Box.Min, room.Box.Max); float y = room.Floor, lane = 0;
        if (m.Craft is { } craft)
        {
            var (a, e) = craft.Extent(); var s = e - a; int n = Math.Max(1, (int)((hi.Z - lo.Z - 8) / (s.X + 4)));
            bool narrow = hi.X - lo.X < 2 * (s.Z + 3.2f) + 2; float open = MathF.Sign(m.Windows.First(w => w.IsField && w.Room == room.Id).Tunnel.Centre.X); if (narrow) lane = open > 0 ? hi.X - 3.2f - s.Z - 1.3f : lo.X + 3.2f + s.Z + 1.3f; foreach (float side in narrow ? [open] : new[] { -1f, 1f }) for (int i = 0; i < n; i++)
            {
                float z = lo.Z + 5 + (hi.Z - lo.Z - 8) * (i + .5f) / n, x = side > 0 ? hi.X - 3.2f - s.Z / 2 : lo.X + 3.2f + s.Z / 2; var fwd = V(side, 0, 0);
                Try(Shapes.Frame(V(x, y, z), Vector3.Cross(Vector3.UnitY, fwd), Vector3.UnitY, fwd), V(s.X, s.Y + .5f, s.Z), true, false, () =>
                {
                    b.At(-(a + e) / 2 + V(0, s.Y / 2 + .5f, 0), () => b.Append(craft));
                    foreach (float q in new[] { -.22f, .22f }) b.Block(Surf.Accent, V(0, 0, q * s.Z), s.X * .4f, .62f, .5f, .08f); // cradle
                    foreach (float q in new[] { -1f, 1f }) b.Block(Surf.Accent, V(q * (s.X / 2 + .8f), .002f, 0), .14f, .004f, s.Z);
                }, [new("fighter", V(s.X / 2 + .7f, 0, s.Z * .15f), -Vector3.UnitX)]);
            }
        }
        room.KeepClear.Add(new(V(lane - 1.1f, y, lo.Z), V(lane + 1.1f, y + 3, hi.Z))); foreach (float z in new[] { lo.Z + .1f, hi.Z - 1.9f }) room.KeepClear.Add(new(V(MathF.Min(lane, 0) - 1, y, z), V(MathF.Max(lane, 2) + 1, y + 3, z + 1.8f)));
        Many(2, Loader); Many(4, Workbench); Many(6, Crates); Many(5, Drums); Many(3, () => Console(1.8f)); Many(3, () => Lockers(4)); Many(6, Suit); Many(3, Machine);
    }

    private void EngineRoom()
    {
        Catwalk(); var c = room.Box.Centre with { Y = room.Floor };
        Try(Matrix4x4.CreateTranslation(c), V(7, 8, 7), true, false, () =>
        {
            // Reactor column: heavy skirt, glowing waist behind ribs, crown of pipes running into the ceiling
            b.With(Matrix4x4.CreateRotationX(-MathF.PI / 2), () => { b.SmoothDegrees = 35; b.Lathe(i => i is 5 or 9 ? Surf.Dark : i == 7 ? Surf.GlowSoft : i is 2 or 12 ? Surf.Metal : Surf.Hull, [new(3.4f, 0), new(3.4f, .5f), new(3.0f, .9f), new(2.8f, 1.0f), new(2.8f, 2.2f), new(2.5f, 2.5f), new(1.9f, 2.6f), new(1.7f, 2.7f), new(1.7f, 4.7f), new(1.9f, 4.8f), new(2.5f, 4.9f), new(2.8f, 5.2f), new(2.8f, 6.4f), new(2.2f, 7.0f), new(1.2f, 7.3f), new(1.2f, room.Height)], 36); b.SmoothDegrees = 28; });
            for (int i = 0; i < 12; i++) b.With(Matrix4x4.CreateRotationY(MathF.Tau * i / 12), () => { b.Beam(Surf.Dark, V(0, 2.4f, 2.35f), V(0, 5, 2.35f), .28f, .5f, .2f); if (i % 3 == 0) Tube(Surf.Metal, [V(0, 6, 2.7f), V(0, 6, 3.2f), V(0, room.Height, 3.2f)], .2f, 10); if (i % 2 == 0) b.At(V(0, 1.0f, 2.85f), () => b.Block(Surf.Mech, Vector3.Zero, 1, 1, .5f, .1f)); });
        }, [new("reactor", V(0, 0, 3.5f), Out)]);
        m.Lights.Add(new(room.Id, c + V(0, 3.7f, 2.9f), glow, 38, 14, false)); m.Lights.Add(new(room.Id, c + V(0, 3.7f, -2.9f), glow, 38, 14, false));
        foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { -6.8f, 6.8f })
            Try(Matrix4x4.CreateTranslation(c + V(s * MathF.Min(6.2f, room.Box.Size.X / 2 - 3), 0, z)), V(2.6f, 2.8f, 6.4f), true, false, () => { b.Block(Surf.Trim, Vector3.Zero, 2.4f, .4f, 6.2f, .06f); b.SmoothDegrees = 35; b.At(V(0, 1.5f, -3), () => b.Lathe(i => i is 2 or 6 ? Surf.Dark : i == 4 ? Surf.Accent : Surf.Metal, [new(0, 0), new(.7f, 0), new(1, .3f), new(1.05f, 1.2f), new(1.2f, 1.3f), new(1.2f, 3.4f), new(1.05f, 3.5f), new(1.05f, 4.9f), new(.7f, 5.6f), new(0, 5.8f)], 26)); b.SmoothDegrees = 28; b.At(V(0, 2.55f, .2f), () => Greebles.Patch(b, r, 1, 1.8f, .3f, 1, 3)); Tube(Surf.Metal, [V(0, 1.5f, 2.7f), V(0, 1.5f, 3.05f), V(0, 2.7f, 3.05f)], .16f, 10); }, [new("repair", V(0, 1, 0), Out)]);
        Many(2, () => Console(2.2f)); Many(4, Machine); Many(3, Tank); Workbench(); Many(2, Drums); Lockers(3);
    }

    /// <summary>Gallery around a hall at the level of its upper doors, with railings and a ladder down.</summary>
    private void Catwalk()
    {
        var up = m.Doors.Where(d => (d.A == room.Id || d.B == room.Id) && d.Position.Y > room.Floor + 3).ToList(); if (up.Count == 0) return;
        float y = up[0].Position.Y; const float w = 1.5f, t = .14f; var (lo, hi) = (room.Box.Min, room.Box.Max);
        bool atLo = up.Any(d => MathF.Abs(d.Position.X) < 3 && d.Position.Z < lo.Z + 1), atHi = up.Any(d => MathF.Abs(d.Position.X) < 3 && d.Position.Z > hi.Z - 1); float a = lo.Z + (atLo ? w : 0), e = hi.Z - (atHi ? w : 0);
        void Deck(Box q) { b.Block(Surf.Floor, V(q.Centre.X, q.Min.Y, q.Centre.Z), q.Size.X, t, q.Size.Z); b.Quad(Surf.Dark, V(q.Min.X, q.Min.Y, q.Min.Z), V(q.Max.X, q.Min.Y, q.Min.Z), V(q.Max.X, q.Min.Y, q.Max.Z), V(q.Min.X, q.Min.Y, q.Max.Z)); m.Solids.Add(q); room.Furniture.Add(q); }
        void Rail(Vector3 p, Vector3 q)
        {
            float l = Vector3.Distance(p, q); if (l < .1f) return; int n = Math.Max(1, (int)MathF.Round(l / 1.5f)); for (int i = 0; i <= n; i++) { var c = Vector3.Lerp(p, q, (float)i / n); b.Block(Surf.Accent, c, .05f, 1.05f, .05f); }
            foreach (float h in new[] { .55f, 1.05f }) b.Beam(Surf.Accent, p + V(0, h, 0), q + V(0, h, 0), .045f, .045f); b.Beam(Surf.Trim, p + V(0, .06f, 0), q + V(0, .06f, 0), .02f, .12f); m.Solids.Add(Box.Of(p - V(.03f, 0, .03f), q + V(.03f, 1.05f, .03f)));
        }
        float lz = float.Lerp(lo.Z, hi.Z, r.Range(.3f, .4f)); float side = -1; // ladder on the starboard gallery, clear of the cargo lane
        foreach (float s in new[] { -1f, 1f })
        {
            float outer = s > 0 ? hi.X : lo.X, inner = outer - s * w; Deck(Box.Of(V(outer, y - t, lo.Z), V(inner, y, hi.Z)));
            if (s == side) { Rail(V(inner, y, a), V(inner, y, lz - .4f)); Rail(V(inner, y, lz + .4f), V(inner, y, e)); } else Rail(V(inner, y, a), V(inner, y, e));
            for (float z = lo.Z + 2; z < hi.Z - 1; z += 4.2f) b.Beam(Surf.Trim, V(outer, y - 1.1f, z), V(inner + s * .1f, y - t - .08f, z), .14f, .16f);
            if (s != side) continue;
            float lx = inner - s * .12f; foreach (float q in new[] { -.24f, .24f }) b.Beam(Surf.Accent, V(lx, room.Floor, lz + q), V(lx, y + 1.05f, lz + q), .05f, .05f); for (float h = .3f; h < y - room.Floor; h += .3f) b.Beam(Surf.Metal, V(lx, room.Floor + h, lz - .24f), V(lx, room.Floor + h, lz + .24f), .035f, .035f);
            var foot = V(lx - s * .45f, room.Floor, lz); m.Ladders.Add(new(foot, V(s, 0, 0), y)); m.Slots.Add(new(room.Id, "ladder", foot, V(s, 0, 0))); stands.Add(foot); room.KeepClear.Add(Box.Of(foot - V(.5f, 0, .5f), foot + V(.5f, y - room.Floor, .5f)));
        }
        foreach (var (on, z0, z1, edge) in new[] { (atLo, lo.Z, lo.Z + w, lo.Z + w), (atHi, hi.Z - w, hi.Z, hi.Z - w) }) if (on) { Deck(new(V(lo.X + w, y - t, z0), V(hi.X - w, y, z1))); Rail(V(lo.X + w, y, edge), V(hi.X - w, y, edge)); }
    }

    /// <summary>Switchback stairs: a landing at every deck on the door side, a half landing opposite.</summary>
    private void Stairs()
    {
        var (lo, hi) = (room.Box.Min, room.Box.Max); const int steps = 8; float land = m.Crew > 0 ? 1.7f : 1.2f; const float rise = Planner.Pitch / 2 / steps; float mid = (lo.X + hi.X) / 2, run = (hi.Z - lo.Z - land * 2) / steps; int floors = (int)MathF.Round((room.Height - Planner.Head) / Planner.Pitch);
        void Slab(Box q, Surf s = Surf.Floor) { b.Beam(Surf.Trim, V(q.Min.X, q.Centre.Y - .01f, q.Centre.Z), V(q.Max.X, q.Centre.Y - .01f, q.Centre.Z), q.Size.Z, q.Size.Y - .02f, 0); b.Quad(s, V(q.Min.X, q.Max.Y, q.Min.Z), V(q.Min.X, q.Max.Y, q.Max.Z), V(q.Max.X, q.Max.Y, q.Max.Z), V(q.Max.X, q.Max.Y, q.Min.Z)); m.Solids.Add(q); }
        for (int f = 0; f <= floors; f++)
        {
            float y = lo.Y + f * Planner.Pitch; if (f > 0) Slab(new(V(lo.X, y - .14f, lo.Z), V(hi.X, y, lo.Z + land)));
            Bulkhead(y + 2.35f);
            if (f == floors) { var p = V(lo.X, y, lo.Z + land + .03f); var q = V(mid - .05f, y, lo.Z + land + .03f); b.Beam(Surf.Accent, p + V(0, 1, 0), q + V(0, 1, 0), .05f, .05f); b.Beam(Surf.Accent, p + V(0, .5f, 0), q + V(0, .5f, 0), .04f, .04f); m.Solids.Add(Box.Of(p, q + V(0, 1.05f, .05f))); break; }
            for (int i = 0; i < steps; i++)
            {
                float ya = y + (i + 1) * rise, za = lo.Z + land + i * run, yb = y + Planner.Pitch / 2 + (i + 1) * rise, zb = hi.Z - land - (i + 1) * run;
                Slab(new(V(lo.X, ya - .12f, za), V(mid - .06f, ya, za + run + .02f))); Slab(new(V(mid + .06f, yb - .12f, zb - .02f), V(hi.X, yb, zb + run)));
            }
            Slab(new(V(lo.X, y + Planner.Pitch / 2 - .14f, hi.Z - land), V(hi.X, y + Planner.Pitch / 2, hi.Z)));
            // Handrails along the well, one per flight
            float h = Planner.Pitch / 2; foreach (var (x, p, q) in new[] { (mid - .05f, V(0, y, lo.Z + land), V(0, y + h, hi.Z - land)), (mid + .05f, V(0, y + h, hi.Z - land), V(0, y + 2 * h, lo.Z + land)) })
            { b.Beam(Surf.Accent, p + V(x, .95f, 0), q + V(x, .95f, 0), .05f, .05f); for (int i = 0; i <= 4; i++) { var c = Vector3.Lerp(p, q, i / 4f) + V(x, 0, 0); b.Beam(Surf.Trim, c, c + V(0, .95f, 0), .035f, .035f); } }
            m.Solids.Add(new(V(mid - .05f, y, lo.Z + land), V(mid + .05f, y + Planner.Pitch, hi.Z - land)));
        }
        void Bulkhead(float y) { b.With(room.Walls[2].Frame, () => { b.Block(Surf.Trim, V(y - room.Floor, 0, room.Walls[2].Length / 2), .16f, .1f, .9f, .03f); b.Block(Surf.Lamp, V(y - room.Floor, .1f, room.Walls[2].Length / 2), .09f, .02f, .8f); }); m.Lights.Add(new(room.Id, V(mid, y, lo.Z + .35f), V(1, .84f, .62f), 4.5f, 6, false)); }
    }

    private void LiftCar()
    {
        var (lo, hi) = (room.Box.Min, room.Box.Max); var stops = m.Doors.Where(d => d.A == room.Id || d.B == room.Id).OrderBy(d => d.Position.Y).ToList(); int at = r.Int(0, stops.Count - 1);
        if (m.Crew > 0) { MovingLift(stops); return; }
        float y = stops[at].Position.Y; m.Lifts.Add(new(room.Id, room.Box, stops.Select(d => d.Position.Y).ToArray()));
        // Guide rails and cables up the shaft, a car parked at one stop, doors shut everywhere else
        foreach (float z in new[] { lo.Z + .12f, hi.Z - .12f }) b.Beam(Surf.Metal, V(room.Box.Centre.X, lo.Y, z), V(room.Box.Centre.X, hi.Y, z), .1f, .14f); foreach (float x in new[] { -.12f, .12f }) b.Cylinder(Surf.Dark, V(room.Box.Centre.X + x, y + 2.5f, room.Box.Centre.Z), V(room.Box.Centre.X + x, hi.Y, room.Box.Centre.Z), .025f, 6);
        float x0 = lo.X + .02f, x1 = hi.X - .02f, z0 = lo.Z + .22f, z1 = hi.Z - .22f; var c = room.Box.Centre;
        b.Beam(Surf.Trim, V(x0, y - .1f, c.Z), V(x1, y - .1f, c.Z), z1 - z0, .18f, 0); b.Block(Surf.Floor, V(c.X, y - .01f, c.Z), x1 - x0, .01f, z1 - z0); b.Beam(Surf.Trim, V(x0, y + 2.4f, c.Z), V(x1, y + 2.4f, c.Z), z1 - z0, .16f, 0); b.Beam(Surf.Lamp, V(c.X - .5f, y + 2.31f, c.Z), V(c.X + .5f, y + 2.31f, c.Z), .3f, .02f, 0);
        foreach (float z in new[] { z0, z1 }) { b.Beam(Surf.Wall, V(x0, y + 1.17f, z), V(x1, y + 1.17f, z), .06f, 2.32f, 0); b.Beam(Surf.Accent, V(x0 + .1f, y + .95f, z + (z < c.Z ? .07f : -.07f)), V(x1 - .1f, y + .95f, z + (z < c.Z ? .07f : -.07f)), .05f, .06f); m.Solids.Add(Box.Of(V(x0, y, z - .04f), V(x1, y + 2.3f, z + .04f))); }
        m.Solids.Add(new(V(x0, y - .2f, z0), V(x1, y, z1))); m.Solids.Add(new(V(x0, y + 2.32f, z0), V(x1, y + 2.5f, z1))); m.Lights.Add(new(room.Id, V(c.X, y + 2.1f, c.Z), V(1, .92f, .8f), 4, 4, false)); m.Slots.Add(new(room.Id, "lift_car", V(c.X, y, c.Z), -Vector3.UnitX));
        for (int i = 0; i < stops.Count; i++)
        {
            if (i == at) continue; var d = stops[i]; var p = d.Position; foreach (float s in new[] { -1f, 1f }) { var q = p + V(0, d.Height / 2, s * d.Width / 4); b.Beam(Surf.Hull, q - V(.03f, 0, 0), q + V(.03f, 0, 0), d.Width / 2 - .01f, d.Height, .01f); b.Beam(Surf.Accent, q + V(-.035f, .1f, 0), q + V(.035f, .1f, 0), d.Width / 2 - .04f, .12f, 0); }
            m.Solids.Add(Box.Of(p - V(.05f, 0, d.Width / 2), p + V(.05f, d.Height, d.Width / 2)));
        }
    }
}
