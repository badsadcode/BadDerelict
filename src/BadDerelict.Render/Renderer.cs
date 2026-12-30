using System.Numerics;
using BadDerelict.Core;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Materials;

namespace BadDerelict.Render;

/// <summary>Studio shows the design, Space shows the mood (planet, stars, hard light), Silhouette judges the shape, Facing flags inside-out faces red.</summary>
public enum Look { Studio, Space, Silhouette, Facing }

/// <param name="Yaw">Degrees around the ship; 0 looks at the bow, 90 at the +X side.</param>
/// <param name="Zoom">1 frames the whole ship.</param>
/// <param name="Eye">Set to stand somewhere, inside or out, and look towards At. Fov is horizontal, in degrees.</param>
public sealed record Shot(int Width, int Height, float Yaw = 38, float Pitch = 18, int Samples = 32, Look Look = Look.Studio, bool Ortho = false, float Zoom = 1, Vector3 Focus = default, float MetresAcross = 0, Vector3? Eye = null, Vector3 At = default, float Fov = 74);

public sealed class Image(int w, int h)
{
    public int W { get; } = w; public int H { get; } = h;
    public byte[] Rgb { get; } = new byte[w * h * 3];

    public void Paste(Image o, int x, int y)
    {
        for (int j = 0; j < o.H && y + j < H; j++) Array.Copy(o.Rgb, j * o.W * 3, Rgb, ((y + j) * W + x) * 3, o.W * 3);
    }
    public byte[] ToPng() => Core.Export.Png.Encode(W, H, Rgb);
}

/// <summary>
/// CPU path tracer. Not fast, but identical on every machine with no GPU or window, so tests,
/// AIs and CI can look at ships too.
/// </summary>
public sealed class Renderer
{
    private struct Tri { public Vector3 N0, N1, N2, Ng, T; public Vector2 U0, U1, U2; public float Tint, Hand; public byte Mat; }

    private readonly Bvh _bvh; private readonly Tri[] _tris; private readonly Bvh? _glass; private readonly Dictionary<(int, int, int), Core.Interiors.RoomLight[]> _lights = []; private const float LightCell = 4;
    private readonly Material[] _mats; private readonly TextureMaps?[] _tex;
    private readonly Vector3 _lo, _hi;
    private readonly Vector3[] _pos;

    /// <summary>Vehicles stand on open ground at y = 0. Everything else floats.</summary>
    private readonly bool _ground;
    private static readonly Vector3 Dust = new(.20f, .17f, .14f);
    private readonly Func<Vector3?, bool> _indoors;

    public Renderer(ShipModel ship, int texSize = 1024)
    {
        _ground = ship.Interior is { IsVehicle: true }; var pos = new List<Vector3>(); var tris = new List<Tri>();
        var kinds = Enum.GetValues<Surf>();
        _mats = kinds.Select(k => ship.Palette[k]).ToArray();
        _tex = _mats.Select(m => m.Tex == TexSet.None ? null : Textures.Get(m.Tex, texSize)).ToArray();
        _indoors = p => p is { } q && ship.Interior?.RoomAt(q) != null;
        Vector3 Away(Core.Interiors.Room r) => ship.Interior!.PodOf(r)?.Shell.Slide * ship.Interior.PodsAway ?? default; // a launched pod takes its cabin along
        var glass = new List<Vector3>(); var hull = ship.SubMeshes; var all = ship.Interior is { } inside ? hull.Concat(inside.Rooms.Select(r => Away(r) is { X: 0 } ? r.Mesh : Moved(r.Mesh, Away(r))).Concat(inside.Movers.Select(v => v.Placed(inside.PoseOf(v)))).SelectMany(q => q.Build(Core.Interiors.InteriorModel.TexScale))) : hull;
        foreach (var s in all)
            for (int i = 0; i < s.Indices.Length; i += 3)
            {
                var (a, b, c) = (s.Vertices[s.Indices[i]], s.Vertices[s.Indices[i + 1]], s.Vertices[s.Indices[i + 2]]);
                if (s.Surface == Surf.Clear) { glass.Add(a.Position); glass.Add(b.Position); glass.Add(c.Position); continue; }
                pos.Add(a.Position); pos.Add(b.Position); pos.Add(c.Position);
                var e1 = b.Position - a.Position; var e2 = c.Position - a.Position; var d1 = b.Uv - a.Uv; var d2 = c.Uv - a.Uv;
                float det = d1.X * d2.Y - d2.X * d1.Y;
                var t = MathF.Abs(det) < 1e-12f ? Vector3.UnitZ : (e1 * d2.Y - e2 * d1.Y) / det;
                tris.Add(new Tri { N0 = a.Normal, N1 = b.Normal, N2 = c.Normal, Ng = Vector3.Normalize(Vector3.Cross(e1, e2)), T = t, U0 = a.Uv, U1 = b.Uv, U2 = c.Uv, Tint = a.Tint, Hand = det < 0 ? 1 : -1, Mat = (byte)s.Surface });
            }
        _tris = tris.ToArray(); _bvh = new Bvh(_pos = pos.ToArray()); (_lo, _hi) = ship.Bounds();
        // Glass lives in its own tree: camera rays see it, light and bounces pass straight through.
        if (glass.Count > 0) _glass = new Bvh(glass.ToArray());
        foreach (var g in (ship.Interior?.Lights ?? []).Select(l => l with { Position = l.Position + Away(ship.Interior!.Rooms[l.Room]) }).SelectMany(l => Cells(l.Position, l.Range).Select(c => (c, l))).GroupBy(p => p.c)) _lights[g.Key] = g.Select(p => p.l).ToArray();
    }

    private static MeshBuilder Moved(MeshBuilder mesh, Vector3 by) { var b = new MeshBuilder(); b.At(by, () => b.Append(mesh)); return b; }

    private static (int, int, int) LightKey(Vector3 p) => ((int)MathF.Floor(p.X / LightCell), (int)MathF.Floor(p.Y / LightCell), (int)MathF.Floor(p.Z / LightCell));
    private static IEnumerable<(int, int, int)> Cells(Vector3 p, float r)
    {
        var (a, b, c) = LightKey(p - new Vector3(r)); var (d, e, f) = LightKey(p + new Vector3(r));
        for (int x = a; x <= d; x++) for (int y = b; y <= e; y++) for (int z = c; z <= f; z++) yield return (x, y, z);
    }

    /// <summary>One lamp picked in proportion to how much it matters here, traced with a shadow ray.</summary>
    private Vector3 Lamps(Vector3 p, Vector3 n, Vector3 ng, Vector3 v, Vector3 f0, Vector3 diff, float rough, ref uint seed)
    {
        if (!_lights.TryGetValue(LightKey(p), out var near)) return Vector3.Zero;
        float sum = 0; Core.Interiors.RoomLight? pick = null; float pw = 0;
        foreach (var l in near)
        {
            var d = l.Position - p; float q = d.LengthSquared(); if (q > l.Range * l.Range || Vector3.Dot(d, ng) <= 0) continue;
            float w = l.Intensity / MathF.Max(.05f, q); sum += w; if (Hash(ref seed) * sum < w) { pick = l; pw = w; }
        }
        if (pick is null) return Vector3.Zero;
        var to = pick.Position + Sphere(ref seed) * .14f - p; float dist = to.Length(); var dir = to / dist; if (Vector3.Dot(n, dir) <= 0 || Vector3.Dot(ng, dir) <= 0) return Vector3.Zero;
        float t = dist * .995f; if (_bvh.Hit(p, dir, ref t, out _, out _, true) >= 0) return Vector3.Zero;
        float fade = 1 - MathF.Pow(dist / pick.Range, 4); return Shade(n, v, dir, pick.Color * (pick.Intensity / MathF.Max(.05f, dist * dist) * MathF.Max(0, fade) * sum / pw), f0, diff, rough);
    }

    /// <summary>Distance to the nearest surface, for placing cameras.</summary>
    public float Clearance(Vector3 from, Vector3 dir) { float t = 200; _bvh.Hit(from, dir, ref t, out _, out _); return t; }

    public Image Render(Shot shot)
    {
        int w = shot.Width, h = shot.Height;
        float yaw = shot.Yaw * MathF.PI / 180, pitch = shot.Pitch * MathF.PI / 180;
        var toCam = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        var fwd = -toCam; var up0 = MathF.Abs(toCam.Y) > .999f ? Vector3.UnitZ : Vector3.UnitY;
        var right = Vector3.Normalize(Vector3.Cross(fwd, up0)); var up = Vector3.Cross(right, fwd);
        const float fov = .42f; float tan = MathF.Tan(fov / 2), aspect = (float)w / h;
        var c = (_lo + _hi) / 2; bool stand = shot.Eye is not null; float tanX = MathF.Tan(shot.Fov * MathF.PI / 360);
        if (stand) { fwd = Vector3.Normalize(shot.At - shot.Eye!.Value); toCam = -fwd; right = Vector3.Normalize(Vector3.Cross(fwd, Vector3.UnitY)); up = Vector3.Cross(right, fwd); }
        // Fit by projecting actual vertices: bounding boxes leave diagonal ships tiny in frame.
        float dist = 0, half;
        (float a, float b) X = (float.MaxValue, float.MinValue), Y = X;
        for (int pass = 0; pass < 3; pass++)
        {
            float need = 0; X = Y = (float.MaxValue, float.MinValue);
            foreach (var p in _pos)
            {
                var r = p - c; float x = Vector3.Dot(r, right), y = Vector3.Dot(r, up), z = Vector3.Dot(r, toCam);
                need = MathF.Max(need, shot.Ortho ? MathF.Max(MathF.Abs(x) / aspect, MathF.Abs(y)) / tan : z + MathF.Max(MathF.Abs(x) / aspect, MathF.Abs(y)) / tan);
                float k = shot.Ortho || pass == 0 ? 1 : 1 / (dist - z);
                X = (MathF.Min(X.a, x * k), MathF.Max(X.b, x * k)); Y = (MathF.Min(Y.a, y * k), MathF.Max(Y.b, y * k));
            }
            dist = need;
            if (pass < 2) { float s = shot.Ortho || pass == 0 ? 1 : dist; c += right * (X.a + X.b) / 2 * s + up * (Y.a + Y.b) / 2 * s; }
        }
        dist *= 1.08f / shot.Zoom; c += shot.Focus;
        half = shot.MetresAcross > 0 ? shot.MetresAcross / 2 / aspect : dist * tan;
        float eps = (_hi - _lo).Length() * 2e-5f;

        // Key light follows the camera (upper left) so every ship is judged under the same light.
        var sun = Vector3.Normalize(-right * .75f + up * .85f + toCam * .42f);
        var rim = Vector3.Normalize(right * .8f + up * .25f - toCam * .75f);
        bool space = shot.Look == Look.Space;
        if (space) sun = Vector3.Normalize(-right * .62f + up * .72f + toCam * .62f);
        // Planet limb crosses the lower part of the frame whatever the camera angle.
        var planet = Vector3.Normalize(fwd * MathF.Cos(PlanetSize + .10f) - Vector3.Normalize(up + right * .22f) * MathF.Sin(PlanetSize + .10f));
        // Standing in a ship, the sky must stay put while you look around.
        if (stand) { sun = Vector3.Normalize(new(.62f, .42f, .5f)); rim = Vector3.Normalize(new(-.7f, -.2f, .5f)); planet = Vector3.Normalize(new(.35f, -.95f, .45f)); }
        var env = new Env(space, planet, sun, _indoors(shot.Eye));
        var acc = new Vector3[w * h]; var guide = stand ? new Guide[w * h] : null;
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                uint seed = (uint)(y * w + x) * 747796405u + 2891336453u; var sum = Vector3.Zero;
                for (int s = 0; s < shot.Samples; s++)
                {
                    float jx = (Frac(s * .7548777f + Hash(ref seed) * .15f)), jy = Frac(s * .5698403f + Hash(ref seed) * .15f);
                    float px = (2 * (x + jx) / w - 1) * aspect, py = 1 - 2 * (y + jy) / h;
                    Vector3 o, d;
                    if (stand) { o = shot.Eye!.Value; d = Vector3.Normalize(fwd + (right * px / aspect + up * py / aspect) * tanX); }
                    else if (shot.Ortho) { o = c + toCam * (dist * 4 + 1000) + right * px * half + up * py * half; d = fwd; }
                    else { o = c + toCam * dist; d = Vector3.Normalize(fwd + right * px * tan + up * py * tan); }
                    var l = shot.Look switch
                    {
                        Look.Silhouette => Any(o, d) ? new(.012f) : new Vector3(.62f, .64f, .66f),
                        Look.Facing => Facing(o, d),
                        _ => Trace(o, d, ref seed, sun, rim, eps, py, env),
                    };
                    sum += Vector3.Min(l, new(12));
                }
                acc[y * w + x] = sum / shot.Samples;
                if (guide != null) { float px = (2 * (x + .5f) / w - 1), py = 1 - 2 * (y + .5f) / h; guide[y * w + x] = Look1(shot.Eye!.Value, Vector3.Normalize(fwd + (right * px + up * py / aspect) * tanX)); }
            }
        });
        float exposure = 1.15f;
        if (guide != null) acc = Denoise(acc, guide, w, h);
        if (env.Indoors)
        {
            // Eyes adapt: aim the geometric mean at mid grey, within reason, so dim rooms stay moody but readable.
            float mean = MathF.Exp(acc.Average(q => MathF.Log(.004f + MathF.Min(4, (q.X + q.Y * 2 + q.Z) / 4)))); exposure = Math.Clamp(.125f / mean, .5f, _ground ? 1.8f : 4.5f);
            for (int i = 0; i < acc.Length; i++) acc[i] *= exposure / 1.15f;
        }
        if (shot.Look is Look.Studio or Look.Space) Bloom(acc, w, h, env.Indoors ? .2f : .55f);
        var img = new Image(w, h);
        for (int i = 0; i < acc.Length; i++)
        {
            var v = shot.Look is Look.Studio or Look.Space ? Aces(acc[i] * 1.15f) : acc[i];
            for (int k = 0; k < 3; k++) img.Rgb[i * 3 + k] = (byte)Math.Clamp(MathF.Pow(MathF.Max(0, v[k]), 1 / 2.2f) * 255 + .5f, 0, 255);
        }
        return img;
    }

    private bool Any(Vector3 o, Vector3 d) { float t = float.MaxValue; return _bvh.Hit(o, d, ref t, out _, out _, true) >= 0; }

    private Vector3 Facing(Vector3 o, Vector3 d)
    {
        float t = float.MaxValue; int i = _bvh.Hit(o, d, ref t, out _, out _);
        if (i < 0) return new(.02f);
        float k = Vector3.Dot(_tris[i].Ng, -d);
        return k < 0 ? new(1, 0, 0) : new(.1f + .6f * k);
    }

    /// <summary>Share of first-hit rays from random outside directions that land on a back face.</summary>
    public float BackfaceRatio(int rays = 40000)
    {
        uint s = 12345; int hits = 0, back = 0; var c = (_lo + _hi) / 2; float r = (_hi - _lo).Length();
        for (int i = 0; i < rays; i++)
        {
            var dir = Sphere(ref s); var target = _lo + (_hi - _lo) * new Vector3(Hash(ref s), Hash(ref s), Hash(ref s));
            var o = c + dir * r; var d = Vector3.Normalize(target - o); float t = float.MaxValue;
            int h = _bvh.Hit(o, d, ref t, out _, out _); if (h < 0) continue;
            hits++; if (Vector3.Dot(_tris[h].Ng, d) > 1e-3f) back++;
        }
        return hits == 0 ? 0 : (float)back / hits;
    }

    private static Vector3 Sky(Vector3 d)
    {
        // Two broad softboxes over a dim blue gradient: gives metal something to reflect.
        float t = d.Y * .5f + .5f;
        var c = Vector3.Lerp(new(.035f, .037f, .045f), new(.20f, .25f, .33f), t);
        float a = MathF.Max(0, Vector3.Dot(d, Vector3.Normalize(new(.5f, .75f, .4f)))), b = MathF.Max(0, Vector3.Dot(d, Vector3.Normalize(new(-.8f, .1f, -.5f))));
        return c + new Vector3(1.0f, .92f, .8f) * MathF.Pow(a, 14) * 1.2f + new Vector3(.35f, .55f, .9f) * MathF.Pow(b, 6) * .55f;
    }

    private readonly record struct Env(bool Space, Vector3 Planet, Vector3 Sun, bool Indoors);
    private const float PlanetSize = 1.05f; // angular radius in radians: a low orbit

    /// <summary>What surfaces see in space: black, except blue bounce from the planet and a faint nebula.</summary>
    private static Vector3 SpaceSky(Vector3 d, Env e)
    {
        float k = Math.Clamp((Vector3.Dot(d, e.Planet) - .2f) * 1.4f, 0, 1);
        return new Vector3(.030f, .034f, .046f) + new Vector3(.20f, .30f, .44f) * k + new Vector3(.9f, .85f, .75f) * MathF.Pow(MathF.Max(0, Vector3.Dot(d, e.Sun)), 24);
    }

    private static Vector3 Backdrop(Vector3 d, Env e)
    {
        float ang = MathF.Acos(Math.Clamp(Vector3.Dot(d, e.Planet), -1, 1)), rimD = ang - PlanetSize;
        var air = new Vector3(.16f, .42f, 1f) * (rimD > 0 ? MathF.Exp(-rimD * 38) : .42f * MathF.Exp(rimD * 9) + .10f) * .8f;
        if (rimD > 0)
        {
            float neb = Fbm(d * 3.1f + new Vector3(7)), dust = MathF.Pow(MathF.Max(0, neb - .42f) * 2.6f, 2);
            var c = new Vector3(.0035f, .0045f, .008f) + new Vector3(.03f, .05f, .10f) * dust;
            var q = d * 420; var cell = new Vector3(MathF.Floor(q.X), MathF.Floor(q.Y), MathF.Floor(q.Z)); float h = Cell(cell);
            if (h > .985f) { float r = (q - cell - new Vector3(.5f)).Length(); c += Vector3.One * MathF.Max(0, 1 - r * 3.4f) * (h - .985f) * 95; }
            return c + air;
        }
        // Point on the unit sphere of the planet, for clouds that foreshorten towards the limb.
        float R = MathF.Sin(PlanetSize), b = Vector3.Dot(d, e.Planet), t = b - MathF.Sqrt(MathF.Max(0, b * b - 1 + R * R));
        var p = (d * t - e.Planet) / R;
        float w = Fbm(p * 4), cl = Fbm(p * 13 + new Vector3(w * 2.4f)), land = Fbm(p * 5 + new Vector3(31));
        var ground = Vector3.Lerp(new(.012f, .055f, .13f), new(.10f, .085f, .06f), Math.Clamp((land - .52f) * 9, 0, 1));
        var col = Vector3.Lerp(ground, new(.62f, .66f, .72f), Math.Clamp((cl - .47f) * 4.2f, 0, .92f));
        return col * (.12f + .75f * MathF.Max(0, Vector3.Dot(p, Vector3.Normalize(e.Sun - e.Planet * .35f)))) + air;
    }

    private static float Cell(Vector3 c) { uint s = (uint)(int)c.X * 73856093u ^ (uint)(int)c.Y * 19349663u ^ (uint)(int)c.Z * 83492791u; Hash(ref s); return Hash(ref s); }
    private static float Fbm(Vector3 p)
    {
        float v = 0, a = .5f;
        for (int o = 0; o < 6; o++, a *= .5f, p = p * 2.03f + new Vector3(1.7f, 9.2f, 3.1f))
        {
            var i = new Vector3(MathF.Floor(p.X), MathF.Floor(p.Y), MathF.Floor(p.Z)); var f = p - i; f = f * f * (new Vector3(3) - 2 * f);
            float G(float x, float y, float z) => Cell(i + new Vector3(x, y, z));
            v += a * float.Lerp(float.Lerp(float.Lerp(G(0, 0, 0), G(1, 0, 0), f.X), float.Lerp(G(0, 1, 0), G(1, 1, 0), f.X), f.Y), float.Lerp(float.Lerp(G(0, 0, 1), G(1, 0, 1), f.X), float.Lerp(G(0, 1, 1), G(1, 1, 1), f.X), f.Y), f.Z);
        }
        return v;
    }

    private Vector3 Trace(Vector3 o, Vector3 d, ref uint seed, Vector3 sun, Vector3 rim, float eps, float py, Env env)
    {
        var L = Vector3.Zero; var beta = Vector3.One;
        for (int bounce = 0; bounce < 3; bounce++)
        {
            float t = float.MaxValue; int i = _bvh.Hit(o, d, ref t, out float u, out float v);
            if (bounce == 0 && _glass != null)
            {
                float tg = t; if (_glass.Hit(o, d, ref tg, out _, out _) >= 0) { L += new Vector3(.006f, .009f, .012f); beta *= new Vector3(.86f, .91f, .93f); }
            }
            if (_ground && d.Y < -1e-4f && o.Y > 0 && -o.Y / d.Y is var down && down < t)
            {
                // The studio floor fades into the backdrop; outdoors it runs to the horizon
                var g = o + d * down; float far = new Vector2(g.X, g.Z).Length() / (_hi - _lo).Length(); if (env.Space || bounce > 0 || Hash(ref seed) < MathF.Exp(-far * far * .9f))
                {
                    var up = Vector3.UnitY; var at = g with { Y = eps }; float grain = .72f + .56f * Fbm(new(g.X * 1.7f, 3, g.Z * 1.7f)); var tone = Dust * grain * (env.Space ? 1 : .55f);
                    L += beta * Direct(at, up, up, -d, Vector3.Normalize(sun + Sphere(ref seed) * .035f), env.Space ? new(5.4f, 5.0f, 4.5f) : new(3.6f, 3.4f, 3.1f), new(.02f), tone, .95f); if (_lights.Count > 0) L += beta * Lamps(at, up, up, -d, new(.02f), tone, .95f, ref seed);
                    d = Vector3.Normalize(up + Sphere(ref seed) * .999f); beta *= tone; o = at; continue;
                }
                i = -1;
            }
            if (i < 0)
            {
                if (bounce == 0 && env.Space) return L + beta * Backdrop(d, env);
                if (bounce == 0) { float g = Math.Clamp(py * .5f + .5f, 0, 1); return Vector3.Lerp(new(.085f, .095f, .115f), new(.022f, .027f, .037f), g); }
                L += beta * (env.Space ? SpaceSky(d, env) : Sky(d)); break;
            }
            ref readonly var q = ref _tris[i]; var m = _mats[q.Mat]; float r = 1 - u - v;
            // Ceiling lamps already light the room through Lamps(); counting them again on bounces would double it.
            if (bounce == 0 || q.Mat != (byte)Surf.Lamp) L += beta * (bounce > 0 ? Vector3.Min(m.Emissive, new(3)) : m.Emissive);
            var n = Vector3.Normalize(q.N0 * r + q.N1 * u + q.N2 * v); var ng = q.Ng;
            if (Vector3.Dot(ng, d) > 0) { ng = -ng; n = -n; }
            var baseCol = m.Color * q.Tint; float rough = m.Roughness, metal = m.Metallic;
            if (_tex[q.Mat] is { } tx)
            {
                var uv = q.U0 * r + q.U1 * u + q.U2 * v;
                int tsz = tx.Size, xi = Wrap((int)MathF.Floor(uv.X * tsz), tsz), yi = Wrap((int)MathF.Floor(uv.Y * tsz), tsz), k = yi * tsz + xi;
                baseCol *= tx.Color[k]; rough = Math.Clamp(rough * tx.Orm[k].Y, .05f, 1); metal *= tx.Orm[k].Z;
                var tn = tx.Normal[k]; var T = Vector3.Normalize(q.T - n * Vector3.Dot(n, q.T)); var B = Vector3.Cross(n, T) * q.Hand; // points towards -V, as glTF expects
                n = Vector3.Normalize(T * tn.X + B * tn.Y + n * tn.Z);
            }
            if (Vector3.Dot(n, d) > -.02f) n = Vector3.Normalize(n - d * (Vector3.Dot(n, d) + .05f));
            var p = o + d * t + ng * eps; var V = -d;
            var f0 = Vector3.Lerp(new(.04f), baseCol, metal); var diff = baseCol * (1 - metal);
            L += beta * Direct(p, n, ng, V, Vector3.Normalize(sun + Sphere(ref seed) * .035f), env.Space ? new Vector3(5.4f, 5.0f, 4.5f) : new Vector3(3.6f, 3.4f, 3.1f), f0, diff, rough);
            if (!env.Indoors) L += beta * Direct(p, n, ng, V, Vector3.Normalize(rim + Sphere(ref seed) * .12f), env.Space ? new Vector3(.45f, .8f, 1.35f) : new Vector3(1.1f, 1.5f, 2.2f), f0, diff, rough);
            if (_lights.Count > 0) L += beta * Lamps(p, n, ng, V, f0, diff, rough, ref seed);

            float nv = MathF.Max(.02f, Vector3.Dot(n, V)); var F = f0 + (Vector3.One - f0) * MathF.Pow(1 - nv, 5) * (1 - rough * .7f);
            float ps = Math.Clamp((F.X + F.Y + F.Z) / 3 / MathF.Max(1e-4f, (F.X + F.Y + F.Z + diff.X + diff.Y + diff.Z) / 3), .1f, .9f);
            if (Hash(ref seed) < ps)
            {
                float a = rough * rough; var hv = Vector3.Normalize(n + Sphere(ref seed) * a * MathF.Sqrt(Hash(ref seed)));
                d = Vector3.Reflect(d, hv); beta *= F / ps;
            }
            else { d = Vector3.Normalize(n + Sphere(ref seed) * .999f); beta *= diff / (1 - ps); }
            if (Vector3.Dot(d, ng) <= 0) break;
            o = p;
        }
        return L;
    }

    private Vector3 Direct(Vector3 p, Vector3 n, Vector3 ng, Vector3 v, Vector3 l, Vector3 power, Vector3 f0, Vector3 diff, float rough)
    {
        if (Vector3.Dot(n, l) <= 0 || Vector3.Dot(ng, l) <= 0 || Any(p, l)) return Vector3.Zero;
        return Shade(n, v, l, power, f0, diff, rough);
    }

    private static Vector3 Shade(Vector3 n, Vector3 v, Vector3 l, Vector3 power, Vector3 f0, Vector3 diff, float rough)
    {
        float nl = Vector3.Dot(n, l);
        var h = Vector3.Normalize(l + v); float a = MathF.Max(.004f, rough * rough), a2 = a * a, nh = MathF.Max(0, Vector3.Dot(n, h)), nv = MathF.Max(.02f, Vector3.Dot(n, v));
        float dd = nh * nh * (a2 - 1) + 1, D = a2 / (MathF.PI * dd * dd), k = a / 2, G = 1 / ((nl * (1 - k) + k) * (nv * (1 - k) + k) * 4);
        var F = f0 + (Vector3.One - f0) * MathF.Pow(1 - MathF.Max(0, Vector3.Dot(h, v)), 5);
        return power * nl * (diff / MathF.PI + Vector3.Min(F * D * G, new(4)));
    }

    private struct Guide { public Vector3 Albedo, Normal, Pos; public bool Skip; }

    /// <summary>What a pixel looks at, without lighting. Tells the denoiser which neighbours belong together.</summary>
    private Guide Look1(Vector3 o, Vector3 d)
    {
        float t = float.MaxValue; int i = _bvh.Hit(o, d, ref t, out float u, out float v); if (i < 0) return new() { Skip = true };
        ref readonly var q = ref _tris[i]; var m = _mats[q.Mat]; float r = 1 - u - v; var c = m.Color * q.Tint;
        if (_tex[q.Mat] is { } tx) { var uv = q.U0 * r + q.U1 * u + q.U2 * v; c *= tx.Color[Wrap((int)MathF.Floor(uv.Y * tx.Size), tx.Size) * tx.Size + Wrap((int)MathF.Floor(uv.X * tx.Size), tx.Size)]; }
        var n = Vector3.Dot(q.Ng, d) > 0 ? -q.Ng : q.Ng; return new() { Albedo = c + new Vector3(.03f), Normal = n, Pos = o + d * t, Skip = m.Emissive.LengthSquared() > 0 };
    }

    /// <summary>Edge-aware wavelet filter over lighting only: surface detail is divided out first and put back afterwards.</summary>
    private static Vector3[] Denoise(Vector3[] a, Guide[] g, int w, int h)
    {
        var c = new Vector3[a.Length]; for (int i = 0; i < a.Length; i++) c[i] = g[i].Skip ? a[i] : a[i] / g[i].Albedo;
        float[] k = [.375f, .25f, .0625f];
        for (int pass = 0; pass < 4; pass++)
        {
            int step = 1 << pass; var src = c; var dst = new Vector3[a.Length]; float sl = 3.2f / (1 + pass);
            Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x; if (g[i].Skip) { dst[i] = src[i]; continue; }
                    var sum = Vector3.Zero; float ws = 0, l0 = MathF.Log(.05f + src[i].Y);
                    for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++)
                    {
                        int xx = x + dx * step, yy = y + dy * step; if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue; int j = yy * w + xx; if (g[j].Skip) continue;
                        float nd = Vector3.Dot(g[i].Normal, g[j].Normal); if (nd < .7f) continue;
                        float plane = MathF.Abs(Vector3.Dot(g[j].Pos - g[i].Pos, g[i].Normal)); if (plane > .06f) continue;
                        float dl = MathF.Abs(MathF.Log(.05f + src[j].Y) - l0) / sl; float q = k[Math.Abs(dx)] * k[Math.Abs(dy)] * MathF.Exp(-dl * dl) * nd; sum += src[j] * q; ws += q;
                    }
                    dst[i] = ws > 0 ? sum / ws : src[i];
                }
            });
            c = dst;
        }
        for (int i = 0; i < a.Length; i++) if (!g[i].Skip) c[i] *= g[i].Albedo;
        return c;
    }

    private static void Bloom(Vector3[] a, int w, int h, float strength)
    {
        float sigma = h * .011f; int r = (int)(sigma * 3); if (r < 1) return;
        var k = Enumerable.Range(-r, 2 * r + 1).Select(i => MathF.Exp(-i * i / (2 * sigma * sigma))).ToArray(); float ks = k.Sum();
        var x1 = new Vector3[a.Length]; var x2 = new Vector3[a.Length];
        Parallel.For(0, h, y => { for (int x = 0; x < w; x++) { var s = Vector3.Zero; for (int i = -r; i <= r; i++) { int q = x + i; if (q >= 0 && q < w) s += Vector3.Max(Vector3.Zero, a[y * w + q] - new Vector3(1.4f)) * k[i + r]; } x1[y * w + x] = s / ks; } });
        Parallel.For(0, h, y => { for (int x = 0; x < w; x++) { var s = Vector3.Zero; for (int i = -r; i <= r; i++) { int q = y + i; if (q >= 0 && q < h) s += x1[q * w + x] * k[i + r]; } x2[y * w + x] = s / ks; } });
        for (int i = 0; i < a.Length; i++) a[i] += x2[i] * strength;
    }

    private static Vector3 Aces(Vector3 x) => x * (x * 2.51f + new Vector3(.03f)) / (x * (x * 2.43f + new Vector3(.59f)) + new Vector3(.14f));
    private static int Wrap(int i, int n) { i %= n; return i < 0 ? i + n : i; }
    private static float Frac(float f) => f - MathF.Floor(f);
    private static float Hash(ref uint s) { s = s * 747796405u + 2891336453u; uint w = ((s >> (int)((s >> 28) + 4)) ^ s) * 277803737u; return ((w >> 22) ^ w) * (1f / 4294967808f); }
    private static Vector3 Sphere(ref uint s) { float z = 1 - 2 * Hash(ref s), a = MathF.Tau * Hash(ref s), r = MathF.Sqrt(MathF.Max(0, 1 - z * z)); return new(r * MathF.Cos(a), r * MathF.Sin(a), z); }
}
