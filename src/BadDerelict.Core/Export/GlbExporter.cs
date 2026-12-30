using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Materials;

namespace BadDerelict.Core.Export;

/// <summary>Writes a self-contained glTF 2.0 binary: one primitive per material, sockets as empty nodes, embedded textures.</summary>
public static partial class GlbExporter
{
    /// <summary>Brightest vertex tint we can represent. Paint colours must stay below 1/MaxTint or they clip.</summary>
    public const float MaxTint = 1.35f;

    public static byte[] Write(ShipModel ship, int texSize = 1024)
    {
        if (ship.Interior is { Named: true }) return WriteScene(ship, texSize);
        var g = new Glb(ship, texSize);
        g.Meshes.Add((JsonNode)new JsonObject { ["name"] = ship.Name, ["primitives"] = g.Primitives(ship.SubMeshes) });

        g.Nodes.Add((JsonNode)new JsonObject { ["name"] = ship.Name, ["mesh"] = 0 });
        for (int i = 0; i < ship.Sockets.Count; i++)
        {
            var s = ship.Sockets[i]; var q = FromTo(s.Direction);
            g.Nodes.Add((JsonNode)new JsonObject { ["name"] = $"socket_{s.Kind}_{i}", ["translation"] = Arr(s.Position.X, s.Position.Y, s.Position.Z), ["rotation"] = Arr(q.X, q.Y, q.Z, q.W), ["extras"] = new JsonObject { ["kind"] = s.Kind, ["size"] = s.Size } });
        }
        var children = Enumerable.Range(1, ship.Sockets.Count).ToList(); var lights = g.Lights;
        if (ship.Interior is { } inside)
        {
            // interior > room_N_kind > lights and slots, so engines can cull or stream room by room.
            var roomNodes = new List<int>(); JsonNode Node(string name, Vector3 p, JsonObject extra) { extra["name"] = name; extra["translation"] = Arr(p.X, p.Y, p.Z); return extra; }
            foreach (var r in inside.Rooms)
            {
                var kids = new List<int>(); var tag = $"room_{r.Id}_{r.Kind.Replace(' ', '_')}";
                foreach (var l in inside.Lights.Where(l => l.Room == r.Id))
                {
                    lights.Add((JsonNode)new JsonObject { ["type"] = "point", ["color"] = Arr(l.Color.X, l.Color.Y, l.Color.Z), ["intensity"] = l.Intensity, ["range"] = l.Range });
                    kids.Add(g.Nodes.Count); g.Nodes.Add(Node($"light_{lights.Count - 1}", l.Position, new() { ["extensions"] = new JsonObject { ["KHR_lights_punctual"] = new JsonObject { ["light"] = lights.Count - 1 } }, ["extras"] = new JsonObject { ["flickers"] = l.Flickers } }));
                }
                foreach (var (slot, i) in inside.Slots.Select((q, i) => (q, i)).Where(q => q.q.Room == r.Id)) { var q = FromTo(slot.Forward); kids.Add(g.Nodes.Count); g.Nodes.Add(Node($"slot_{slot.Kind}_{i}", slot.Position, new() { ["rotation"] = Arr(q.X, q.Y, q.Z, q.W), ["extras"] = new JsonObject { ["kind"] = slot.Kind } })); }
                g.Meshes.Add((JsonNode)new JsonObject { ["name"] = tag, ["primitives"] = g.Primitives(r.Mesh.Build(Interiors.InteriorModel.TexScale)) });
                var node = new JsonObject { ["name"] = tag, ["mesh"] = g.Meshes.Count - 1, ["extras"] = new JsonObject { ["kind"] = r.Kind, ["floor"] = r.Floor } }; if (kids.Count > 0) node["children"] = Ints(kids);
                roomNodes.Add(g.Nodes.Count); g.Nodes.Add((JsonNode)node);
            }
            children.Add(g.Nodes.Count); g.Nodes.Add((JsonNode)new JsonObject { ["name"] = "interior", ["children"] = Ints(roomNodes) });
        }
        if (children.Count > 0) g.Nodes[0]!["children"] = Ints(children);

        return g.Finish(new JsonArray(0));
    }

    /// <summary>Sidecar data engines want without parsing glTF.</summary>
    public static string Sidecar(ShipModel s)
    {
        var (lo, hi) = s.Bounds();
        static float[] A(Vector3 v) => [MathF.Round(v.X, 3), MathF.Round(v.Y, 3), MathF.Round(v.Z, 3)];
        return JsonSerializer.Serialize(new
        {
            schema = "badderelict/ship@0", name = s.Name, family = s.Recipe.Family, shipClass = s.Recipe.Class.ToString().ToLowerInvariant(), seed = s.Recipe.Seed,
            units = "metres", axes = "+Y up, +Z bow", size = A(hi - lo), triangles = s.Mesh.TriangleCount,
            decks = s.Decks, windows = s.Openings.Select(o => new { o.Deck, position = A(o.Position), normal = A(o.Normal), o.Width, o.Height }),
            sockets = s.Sockets.Select(o => new { o.Kind, position = A(o.Position), direction = A(o.Direction), o.Size }),
            interior = s.Interior is not { } n ? null : new
            {
                start = A(n.Start), startFacing = A(n.StartFacing),
                crew = n.Named ? n.Crew : (int?)null, body = n.Named ? new { width = n.Body.Radius * 2, n.Body.Height } : null,
                rooms = n.Rooms.Select(r => new { r.Id, r.Name, r.Kind, min = A(r.Box.Min), max = A(r.Box.Max) }),
                doors = n.Doors.Select(d => new { d.Id, d.A, d.B, position = A(d.Position), normal = A(d.Normal), d.Width, d.Height, d.HasLeaf, movers = n.Named && d.HasLeaf ? n.Movers.Where(v => v.Kind == "door" && v.Rooms[0] == d.A && v.Rooms[1] == d.B).Select(v => v.Name) : null }),
                lights = n.Lights.Select(l => new { l.Room, position = A(l.Position), color = A(l.Color), l.Intensity, l.Range, l.Flickers }),
                slots = n.Slots.Select(q => new { q.Name, q.Room, q.Kind, position = A(q.Position), forward = A(q.Forward) }),
                windows = n.Windows.Select(w => new { w.Room, window = w.Opening, launchOpening = w.IsField }),
                // Angles in degrees; positive swings of the suspension lift the wheel, positive steering turns left
                wheels = n.Wheels.Count == 0 ? null : n.Wheels.Select(w => new { w.Name, position = A(w.Centre), w.Radius, w.Width, w.Steer, w.Travel, suspensionAxis = A(w.Axis), w.Up, w.Down }),
                movers = n.Movers.Count == 0 ? null : n.Movers.Select(v => new { v.Name, v.Kind, v.Group, carrier = v.Carrier?.Name, v.Rooms, pivot = A(v.Pivot), slide = v.Slide == default ? null : A(v.Slide), axis = v.Angle == 0 ? null : A(v.Axis), angle = v.Angle == 0 ? (float?)null : v.Angle, stops = v.Stops.Length == 0 ? null : v.Stops, wheel = v.Wheel?.Name, lookAt = v.Aim?.Name, collision = v.Solids.Select(b => (float[])[.. A(b.Min), .. A(b.Max)]) }),
                dock = n.Dock is not { } k ? null : new { room = k.Room, position = A(k.Ground), forward = A(k.Forward), width = k.Size.X, height = k.Size.Y, length = k.Size.Z, rampMin = A(k.Ramp.Min), rampMax = A(k.Ramp.Max) },
                ramps = n.Ramps.Count == 0 ? null : n.Ramps.Select(r => new { r.Group, top = A(r.Top), foot = A(r.Foot), r.Width }),
                ladders = n.Ladders.Select(l => new { foot = A(l.Foot), facing = A(l.Facing), l.TopY }),
                lifts = n.Lifts.Select(l => new { l.Room, min = A(l.Shaft.Min), max = A(l.Shaft.Max), l.Stops }),
                collision = n.Solids.Select(b => (float[])[.. A(b.Min), .. A(b.Max)]),
            },
        }, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });
    }

    private static Quaternion FromTo(Vector3 d)
    {
        // Sockets' local +Z points along their direction.
        float w = 1 + d.Z;
        return w < 1e-5f ? new(0, 1, 0, 0) : Quaternion.Normalize(new(-d.Y, d.X, 0, w));
    }

    private static byte[] Bytes<T>(IEnumerable<T> v) where T : struct => MemoryMarshal.AsBytes<T>(v.ToArray()).ToArray();
    private static JsonArray Arr(params float[] v) => new(v.Select(f => (JsonNode)f).ToArray());
    private static JsonArray Ints(IEnumerable<int> v) => new(v.Select(i => (JsonNode)i).ToArray());
    private static float Srgb(float c) => c <= .0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1 / 2.4f) - .055f;
    private static byte B(float f) => (byte)Math.Clamp((int)(f * 255 + .5f), 0, 255);
}
