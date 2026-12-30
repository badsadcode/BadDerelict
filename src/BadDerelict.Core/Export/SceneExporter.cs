using System.Numerics;
using System.Text.Json.Nodes;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Vehicles;

namespace BadDerelict.Core.Export;

/// <summary>
/// Files for ships with named rooms. Node names are the contract with the game: they do not depend on the seed.
/// ship > hull, sockets | rooms > room_x > markers and lights | movers > one node per moving part, placed at its pivot.
/// Whatever an escape pod takes along hangs on its node: cabin with markers and lights, and hatch.
/// On a vehicle, each wheel hangs on its hub and the hub on its suspension arm; what turns how far is in their extras.
/// </summary>
public static partial class GlbExporter
{
    private static byte[] WriteScene(ShipModel ship, int texSize)
    {
        var g = new Glb(ship, texSize); var m = ship.Interior!;
        int Node(string name, Vector3 at = default, Quaternion? turn = null, MeshBuilder? mesh = null, float tex = 1, JsonObject? extras = null, List<int>? kids = null, JsonObject? extensions = null)
        {
            var n = new JsonObject { ["name"] = name }; if (at != default) n["translation"] = Arr(at.X, at.Y, at.Z); if (turn is { } q && q != Quaternion.Identity) n["rotation"] = Arr(q.X, q.Y, q.Z, q.W);
            if (mesh is { TriangleCount: > 0 }) { g.Meshes.Add((JsonNode)new JsonObject { ["name"] = name, ["primitives"] = g.Primitives(mesh.Build(tex)) }); n["mesh"] = g.Meshes.Count - 1; }
            if (extras != null) n["extras"] = extras; if (extensions != null) n["extensions"] = extensions; if (kids is { Count: > 0 }) n["children"] = Ints(kids); g.Nodes.Add((JsonNode)n); return g.Nodes.Count - 1;
        }
        var counts = new Dictionary<string, int>();
        var sockets = ship.Sockets.Select(s => Node($"socket_{s.Kind}_{counts[s.Kind] = counts.GetValueOrDefault(s.Kind) + 1}", s.Position, FromTo(s.Direction), extras: new() { ["kind"] = s.Kind, ["size"] = s.Size })).ToList();
        int hull = Node("hull", mesh: ship.Mesh, tex: ship.TexScale); var rooms = new List<int>(); var aboard = m.Movers.Select(v => v.Carrier).Concat(m.Pods.Select(p => p.Shell)).OfType<Mover>().Distinct().ToDictionary(v => v, _ => new List<int>());
        foreach (var r in m.Rooms)
        {
            var kids = new List<int>(); int k = 0;
            foreach (var l in m.Lights.Where(l => l.Room == r.Id))
            {
                g.Lights.Add((JsonNode)new JsonObject { ["type"] = "point", ["color"] = Arr(l.Color.X, l.Color.Y, l.Color.Z), ["intensity"] = l.Intensity, ["range"] = l.Range });
                kids.Add(Node($"{r.Name}_light_{++k}", l.Position, extras: new() { ["flickers"] = l.Flickers }, extensions: new() { ["KHR_lights_punctual"] = new JsonObject { ["light"] = g.Lights.Count - 1 } }));
            }
            foreach (var s in m.Slots.Where(s => s.Room == r.Id)) kids.Add(Node(s.Name!, s.Position, FromTo(s.Forward), extras: new() { ["kind"] = s.Kind }));
            // The cabin of a pod hangs on the pod, but its contents keep their ship coordinates
            var pod = m.PodOf(r); (pod is null ? rooms : aboard[pod.Shell]).Add(Node($"room_{r.Name}", pod is null ? default : -pod.Shell.Pivot, mesh: r.Mesh, tex: InteriorModel.TexScale, extras: new() { ["kind"] = r.Kind, ["floor"] = r.Floor }, kids: kids));
        }
        // The innermost first: a node has to name its children
        static int Depth(Mover v) => v.Carrier is { } c ? Depth(c) + 1 : 0;
        foreach (var v in m.Movers.Where(v => v.Carrier != null).OrderByDescending(Depth)) aboard[v.Carrier!].Add(Node(v.Name, v.Pivot - v.Carrier!.Pivot, mesh: v.Mesh, tex: InteriorModel.TexScale, extras: Motion(v), kids: aboard.GetValueOrDefault(v)));
        var movers = m.Movers.Where(v => v.Carrier is null).Select(v => Node(v.Name, v.Pivot, mesh: v.Mesh, tex: InteriorModel.TexScale, extras: Motion(v), kids: aboard.GetValueOrDefault(v))).ToList();
        int root = Node(ship.Name, extras: new() { ["crew"] = m.Crew }, kids: [hull, Node("sockets", kids: sockets), Node("rooms", kids: rooms), Node("movers", kids: movers)]);
        return g.Finish(new JsonArray(root));

        JsonObject Motion(Mover v)
        {
            var o = new JsonObject { ["kind"] = v.Kind, ["group"] = v.Group, ["rooms"] = new JsonArray([.. v.Rooms.Select(i => (JsonNode)m.Rooms[i].Name!)]) };
            if (v.Wheel is { } w)
            {
                o["wheel"] = w.Name;
                switch (v.Turns)
                {
                    case Turns.Suspension: o["axis"] = Arr(w.Axis.X, w.Axis.Y, w.Axis.Z); o["up"] = w.Up; o["down"] = w.Down; o["travel"] = w.Travel; break;
                    case Turns.Hub: o["axis"] = Arr(0, 1, 0); o["steer"] = w.Steer; o["staysUpright"] = true; break;
                    case Turns.Wheel: o["axis"] = Arr(1, 0, 0); o["radius"] = w.Radius; o["width"] = w.Width; break;
                    case Turns.Damper: o["lookAt"] = v.Aim!.Name; break;
                }
                return o;
            }
            if (v.Slide != default) o["slide"] = Arr(v.Slide.X, v.Slide.Y, v.Slide.Z); if (v.Angle != 0) { o["axis"] = Arr(v.Axis.X, v.Axis.Y, v.Axis.Z); o["angle"] = v.Angle; } if (v.Stops.Length > 0) o["stops"] = Arr(v.Stops); return o;
        }
    }

    /// <summary>
    /// Collision only: the hull as one coarse shell with its openings cut, a few boxes per room, and the moving parts at their pivots.
    /// Needs the ship built with <see cref="ShipRecipe.Shell"/>.
    /// </summary>
    public static byte[] WriteCollision(ShipModel shell)
    {
        if (shell.Recipe.Detail != ShipRecipe.Shell || shell.Interior is not { Named: true } m) throw new ArgumentException("Collision needs a crewed ship built as a shell.");
        var g = new Glb(shell, 16);
        static MeshBuilder Boxes(IEnumerable<Box> boxes) { var b = new MeshBuilder(); foreach (var q in boxes) if (q.Size is { X: > .001f, Y: > .001f, Z: > .001f }) b.Beam(Surf.Trim, q.Centre with { Z = q.Min.Z }, q.Centre with { Z = q.Max.Z }, q.Size.X, q.Size.Y, 0); return b; }
        int Node(string name, MeshBuilder mesh, Vector3 at = default)
        {
            var one = mesh.Build(1).Select(s => new SubMesh { Surface = Surf.Trim, Vertices = s.Vertices, Indices = s.Indices }); g.Meshes.Add((JsonNode)new JsonObject { ["name"] = name, ["primitives"] = g.Primitives(one) });
            g.Nodes.Add((JsonNode)new JsonObject { ["name"] = name, ["mesh"] = g.Meshes.Count - 1, ["translation"] = Arr(at.X, at.Y, at.Z) }); return g.Nodes.Count - 1;
        }
        // Each box goes to the room it touches most closely; walls belong to one side of them
        float Off(Room r, Vector3 p) => Vector3.Distance(p, Vector3.Clamp(p, r.Box.Min, r.Box.Max));
        var kids = new List<int> { Node("collision_hull", shell.Mesh) };
        kids.AddRange(m.Solids.GroupBy(q => m.Rooms.MinBy(r => Off(r, q.Centre))!).OrderBy(q => q.Key.Id).Select(q => Node($"collision_room_{q.Key.Name}", Boxes(q))));
        kids.AddRange(m.Movers.Where(v => v.Solids.Count > 0).Select(v => Node("collision_" + v.Name, Boxes(v.Solids), v.Pivot)));
        g.Nodes.Add((JsonNode)new JsonObject { ["name"] = "collision", ["children"] = Ints(kids) }); return g.Finish(new JsonArray(g.Nodes.Count - 1));
    }
}
