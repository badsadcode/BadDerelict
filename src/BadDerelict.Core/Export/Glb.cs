using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Materials;

namespace BadDerelict.Core.Export;

public static partial class GlbExporter
{
    /// <summary>The parts of a glTF file under construction, and the way they are packed into one binary.</summary>
    private sealed class Glb(ShipModel ship, int texSize)
    {
        private readonly MemoryStream bin = new();
        private readonly JsonArray views = [], accessors = [], materials = [], textures = [], images = [];
        private readonly Dictionary<(TexSet, int), int> texIds = []; private readonly Dictionary<Surf, int> matIds = [];
        public JsonArray Meshes { get; } = []; public JsonArray Nodes { get; } = []; public JsonArray Lights { get; } = [];

        private int View(ReadOnlySpan<byte> data, int? target)
        {
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            var v = new JsonObject { ["buffer"] = 0, ["byteOffset"] = bin.Length, ["byteLength"] = data.Length };
            if (target is { } t) v["target"] = t;
            bin.Write(data); views.Add((JsonNode)v);
            return views.Count - 1;
        }
        private int Accessor(int view, int type, int count, string kind, float[]? min = null, float[]? max = null, bool normalized = false)
        {
            var a = new JsonObject { ["bufferView"] = view, ["componentType"] = type, ["count"] = count, ["type"] = kind };
            if (normalized) a["normalized"] = true;
            if (min != null) { a["min"] = Arr(min); a["max"] = Arr(max!); }
            accessors.Add((JsonNode)a);
            return accessors.Count - 1;
        }
        private int Texture(TexSet set, int channel)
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

        private int MaterialFor(Surf surface)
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
        public JsonArray Primitives(IEnumerable<SubMesh> meshes)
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

        /// <param name="roots">Indices of the scene's top nodes.</param>
        public byte[] Finish(JsonArray roots)
        {
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            var root = new JsonObject
            {
                ["asset"] = new JsonObject { ["version"] = "2.0", ["generator"] = "BadDerelict" },
                ["extensionsUsed"] = new JsonArray("KHR_materials_emissive_strength"),
                ["scene"] = 0, ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = roots }),
                ["nodes"] = Nodes, ["meshes"] = Meshes,
                ["materials"] = materials, ["accessors"] = accessors, ["bufferViews"] = views,
                ["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = bin.Length }),
            };
            if (Lights.Count > 0) { ((JsonArray)root["extensionsUsed"]!).Add("KHR_lights_punctual"); root["extensions"] = new JsonObject { ["KHR_lights_punctual"] = new JsonObject { ["lights"] = Lights } }; }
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
    }
}
