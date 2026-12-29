using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Materials;

namespace BadDerelict.Core.Export;

/// <summary>Writes a self-contained glTF 2.0 binary: one primitive per material, sockets as empty nodes, embedded textures.</summary>
public static class GlbExporter
{
    /// <summary>Brightest vertex tint we can represent. Paint colours must stay below 1/MaxTint or they clip.</summary>
    public const float MaxTint = 1.35f;

    public static byte[] Write(ShipModel ship, int texSize = 1024)
    {
        var bin = new MemoryStream();
        JsonArray views = [], accessors = [], meshes = [], materials = [], textures = [], images = [], nodes = [];
        var texIds = new Dictionary<(TexSet, int), int>();

        int View(ReadOnlySpan<byte> data, int? target)
        {
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            var v = new JsonObject { ["buffer"] = 0, ["byteOffset"] = bin.Length, ["byteLength"] = data.Length };
            if (target is { } t) v["target"] = t;
            bin.Write(data); views.Add((JsonNode)v);
            return views.Count - 1;
        }
        int Accessor(int view, int type, int count, string kind, float[]? min = null, float[]? max = null, bool normalized = false)
        {
            var a = new JsonObject { ["bufferView"] = view, ["componentType"] = type, ["count"] = count, ["type"] = kind };
            if (normalized) a["normalized"] = true;
            if (min != null) { a["min"] = Arr(min); a["max"] = Arr(max!); }
            accessors.Add((JsonNode)a);
            return accessors.Count - 1;
        }
        int Texture(TexSet set, int channel)
        {
            if (texIds.TryGetValue((set, channel), out int id)) return id;
            var m = Textures.Get(set, texSize);
            var src = channel switch { 0 => m.Color, 1 => m.Normal, _ => m.Orm };
            var px = new byte[texSize * texSize * 3];
            for (int i = 0; i < src.Length; i++)
            {
                var c = channel switch { 0 => new Vector3(Srgb(src[i].X), Srgb(src[i].Y), Srgb(src[i].Z)), 1 => src[i] * .5f + new Vector3(.5f), _ => new(src[i].X, src[i].Y / 1.4f, src[i].Z) };
                px[i * 3] = B(c.X); px[i * 3 + 1] = B(c.Y); px[i * 3 + 2] = B(c.Z);
            }
            images.Add((JsonNode)new JsonObject { ["bufferView"] = View(Png.Encode(texSize, texSize, px), null), ["mimeType"] = "image/png", ["name"] = $"{set}_{(channel == 0 ? "color" : channel == 1 ? "normal" : "orm")}" });
            textures.Add((JsonNode)new JsonObject { ["source"] = images.Count - 1, ["sampler"] = 0 });
            return texIds[(set, channel)] = textures.Count - 1;
        }

        var matIds = new Dictionary<Surf, int>();
        int MaterialFor(Surf surface)
        {
            if (matIds.TryGetValue(surface, out int known)) return known;
            var m = ship.Palette[surface];
            var c = Vector3.Min(Vector3.One, m.Color * MaxTint);
            var pbr = new JsonObject { ["baseColorFactor"] = Arr(c.X, c.Y, c.Z, 1), ["metallicFactor"] = m.Metallic, ["roughnessFactor"] = m.Tex == TexSet.None ? m.Roughness : MathF.Min(1, m.Roughness * 1.4f) };
            var mat = new JsonObject { ["name"] = surface.ToString(), ["pbrMetallicRoughness"] = pbr };
            if (m.Tex != TexSet.None)
            {
                pbr["baseColorTexture"] = new JsonObject { ["index"] = Texture(m.Tex, 0) };
                pbr["metallicRoughnessTexture"] = new JsonObject { ["index"] = Texture(m.Tex, 2) };
                mat["normalTexture"] = new JsonObject { ["index"] = Texture(m.Tex, 1) };
                mat["occlusionTexture"] = new JsonObject { ["index"] = Texture(m.Tex, 2) };
            }
            float e = MathF.Max(m.Emissive.X, MathF.Max(m.Emissive.Y, m.Emissive.Z));
            if (e > 0)
            {
                mat["emissiveFactor"] = Arr(m.Emissive.X / e, m.Emissive.Y / e, m.Emissive.Z / e);
                mat["extensions"] = new JsonObject { ["KHR_materials_emissive_strength"] = new JsonObject { ["emissiveStrength"] = e } };
            }
            if (m.Alpha < 1) { mat["alphaMode"] = "BLEND"; pbr["baseColorFactor"] = Arr(c.X, c.Y, c.Z, m.Alpha); }
            materials.Add((JsonNode)mat);
            return matIds[surface] = materials.Count - 1;
        }
        JsonArray Primitives(IEnumerable<SubMesh> meshes)
        {
            JsonArray prims = [];
            foreach (var sm in meshes)
            {
            var v = sm.Vertices;
            Vector3 lo = v[0].Position, hi = lo;
            foreach (var p in v) { lo = Vector3.Min(lo, p.Position); hi = Vector3.Max(hi, p.Position); }
            var attr = new JsonObject
            {
                ["POSITION"] = Accessor(View(Bytes(v.Select(q => q.Position)), 34962), 5126, v.Length, "VEC3", [lo.X, lo.Y, lo.Z], [hi.X, hi.Y, hi.Z]),
                ["NORMAL"] = Accessor(View(Bytes(v.Select(q => q.Normal)), 34962), 5126, v.Length, "VEC3"),
                ["TEXCOORD_0"] = Accessor(View(Bytes(v.Select(q => q.Uv)), 34962), 5126, v.Length, "VEC2"),
                // glTF colours must stay in 0..1; the base factor is raised to cancel this scaling.
                ["COLOR_0"] = Accessor(View(Bytes(v.Select(q => { byte t = B(q.Tint / MaxTint); return (t, t, t, (byte)255); })), 34962), 5121, v.Length, "VEC4", normalized: true),
            };
            prims.Add((JsonNode)new JsonObject { ["attributes"] = attr, ["indices"] = (v.Length < 65535 ? Accessor(View(Bytes(sm.Indices.Select(i => (ushort)i)), 34963), 5123, sm.Indices.Length, "SCALAR") : Accessor(View(Bytes(sm.Indices), 34963), 5125, sm.Indices.Length, "SCALAR")), ["material"] = MaterialFor(sm.Surface) });
            }
            return prims;
        }
        meshes.Add((JsonNode)new JsonObject { ["name"] = ship.Name, ["primitives"] = Primitives(ship.SubMeshes) });

        nodes.Add((JsonNode)new JsonObject { ["name"] = ship.Name, ["mesh"] = 0 });
        for (int i = 0; i < ship.Sockets.Count; i++)
        {
            var s = ship.Sockets[i]; var q = FromTo(s.Direction);
            nodes.Add((JsonNode)new JsonObject { ["name"] = $"socket_{s.Kind}_{i}", ["translation"] = Arr(s.Position.X, s.Position.Y, s.Position.Z), ["rotation"] = Arr(q.X, q.Y, q.Z, q.W), ["extras"] = new JsonObject { ["kind"] = s.Kind, ["size"] = s.Size } });
        }
        var children = Enumerable.Range(1, ship.Sockets.Count).ToList(); JsonArray lights = [];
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
                    kids.Add(nodes.Count); nodes.Add(Node($"light_{lights.Count - 1}", l.Position, new() { ["extensions"] = new JsonObject { ["KHR_lights_punctual"] = new JsonObject { ["light"] = lights.Count - 1 } }, ["extras"] = new JsonObject { ["flickers"] = l.Flickers } }));
                }
                foreach (var (slot, i) in inside.Slots.Select((q, i) => (q, i)).Where(q => q.q.Room == r.Id)) { var q = FromTo(slot.Forward); kids.Add(nodes.Count); nodes.Add(Node($"slot_{slot.Kind}_{i}", slot.Position, new() { ["rotation"] = Arr(q.X, q.Y, q.Z, q.W), ["extras"] = new JsonObject { ["kind"] = slot.Kind } })); }
                meshes.Add((JsonNode)new JsonObject { ["name"] = tag, ["primitives"] = Primitives(r.Mesh.Build(Interiors.InteriorModel.TexScale)) });
                var node = new JsonObject { ["name"] = tag, ["mesh"] = meshes.Count - 1, ["extras"] = new JsonObject { ["kind"] = r.Kind, ["floor"] = r.Floor } }; if (kids.Count > 0) node["children"] = Ints(kids);
                roomNodes.Add(nodes.Count); nodes.Add((JsonNode)node);
            }
            children.Add(nodes.Count); nodes.Add((JsonNode)new JsonObject { ["name"] = "interior", ["children"] = Ints(roomNodes) });
        }
        if (children.Count > 0) nodes[0]!["children"] = Ints(children);

        while (bin.Length % 4 != 0) bin.WriteByte(0);
        var root = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0", ["generator"] = "BadDerelict" },
            ["extensionsUsed"] = new JsonArray("KHR_materials_emissive_strength"),
            ["scene"] = 0, ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0) }),
            ["nodes"] = nodes, ["meshes"] = meshes,
            ["materials"] = materials, ["accessors"] = accessors, ["bufferViews"] = views,
            ["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = bin.Length }),
        };
        if (lights.Count > 0) { ((JsonArray)root["extensionsUsed"]!).Add("KHR_lights_punctual"); root["extensions"] = new JsonObject { ["KHR_lights_punctual"] = new JsonObject { ["lights"] = lights } }; }
        if (images.Count > 0) { root["images"] = images; root["textures"] = textures; root["samplers"] = new JsonArray(new JsonObject { ["magFilter"] = 9729, ["minFilter"] = 9987, ["wrapS"] = 10497, ["wrapT"] = 10497 }); }

        var json = Encoding.UTF8.GetBytes(root.ToJsonString());
        int jl = (json.Length + 3) & ~3;
        using var o = new MemoryStream(); using var w = new BinaryWriter(o);
        w.Write(0x46546C67u); w.Write(2u); w.Write((uint)(28 + jl + bin.Length));
        w.Write((uint)jl); w.Write(0x4E4F534Au); w.Write(json); for (int i = json.Length; i < jl; i++) w.Write((byte)' ');
        w.Write((uint)bin.Length); w.Write(0x004E4942u); w.Write(bin.ToArray());
        w.Flush();
        return o.ToArray();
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
                rooms = n.Rooms.Select(r => new { r.Id, r.Kind, min = A(r.Box.Min), max = A(r.Box.Max) }),
                doors = n.Doors.Select(d => new { d.Id, d.A, d.B, position = A(d.Position), normal = A(d.Normal), d.Width, d.Height, d.HasLeaf }),
                lights = n.Lights.Select(l => new { l.Room, position = A(l.Position), color = A(l.Color), l.Intensity, l.Range, l.Flickers }),
                slots = n.Slots.Select(q => new { q.Room, q.Kind, position = A(q.Position), forward = A(q.Forward) }),
                windows = n.Windows.Select(w => new { w.Room, window = w.Opening, launchOpening = w.IsField }),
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
