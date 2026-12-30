using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Materials;
using Silk.NET.OpenGL;

namespace BadDerelict.Viewport;

/// <param name="Angle">Vertical field of view in radians.</param>
/// <param name="Exposure">Brightness of the picture; see <see cref="RoomLighting.Exposure"/>.</param>
public readonly record struct View(uint Framebuffer, int Width, int Height, Vector3 Eye, Vector3 Ahead, float Angle, float Near, float Exposure = View.Outdoors)
{
    public const float Outdoors = 1.15f;
    public float Time { get; init; }
    public float Blackout { get; init; }
    public bool Indoors { get; init; }
    public Matrix4x4 Projection => Matrix4x4.CreatePerspectiveFieldOfView(Angle, Width / (float)Math.Max(1, Height), Near, 4000);
    public Matrix4x4 Camera => Matrix4x4.CreateLookTo(Eye, Ahead, Vector3.UnitY);
}

/// <summary>Draws one ship in orbit: shadow map for the sun, lamps per room, 4x MSAA, glow. All calls belong on the thread that owns the GL context.</summary>
public sealed unsafe class SceneRenderer : IDisposable
{
    private const int Samples = 4, ShadowSize = 4096;
    /// <summary>The planet lies below, so that its edge shows from every side. The sun comes over the left shoulder of the first view.</summary>
    private static readonly Vector3 Sun = Vector3.Normalize(new(-.45f, .62f, .62f)), Rim = Vector3.Normalize(new(.75f, .1f, -.55f)), Planet = Vector3.Normalize(new(-.16f, -.97f, .05f));

    private sealed record GpuMesh(uint Vao, uint Vertices, uint Indices, int Count, Material Material);
    private sealed record GpuPiece(Piece Piece, List<GpuMesh> Meshes);
    private sealed record Target(uint Framebuffer, uint Texture, int Width, int Height);

    private readonly GL gl;
    private readonly uint objects, depth, sky, blur, finish, emptyVao, shadowMap, shadowTarget;
    private readonly Dictionary<(uint, string), int> locations = []; private readonly Dictionary<TexSet, uint[]> textures = [];
    private List<GpuPiece> pieces = []; private ShipScene? scene; private Matrix4x4 sunView; private float shadowTexel; private bool shadowStale;
    private uint msaa, msaaColor, msaaGlow, msaaDepth; private Target? resolved, glow, glowA, glowB;

    public int DrawnTriangles { get; private set; }

    public SceneRenderer(Func<string, nint> getProcAddress, bool es)
    {
        gl = GL.GetApi(getProcAddress);
        string header = es ? "#version 300 es\nprecision highp float;\nprecision highp int;\n" : "#version 330 core\n";
        objects = Program(header, Shaders.ObjectVertex, Shaders.ObjectFragment); depth = Program(header, Shaders.ObjectVertex, Shaders.DepthFragment);
        sky = Program(header, Shaders.ScreenVertex, Shaders.SkyFragment); blur = Program(header, Shaders.ScreenVertex, Shaders.BlurFragment); finish = Program(header, Shaders.ScreenVertex, Shaders.FinishFragment);
        emptyVao = gl.GenVertexArray();

        shadowMap = gl.GenTexture(); gl.BindTexture(TextureTarget.Texture2D, shadowMap);
        gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.DepthComponent24, ShadowSize, ShadowSize, 0, PixelFormat.DepthComponent, PixelType.UnsignedInt, null);
        Sampling(GLEnum.Linear, GLEnum.Linear, GLEnum.ClampToEdge); gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureCompareMode, (int)GLEnum.CompareRefToTexture); gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureCompareFunc, (int)GLEnum.Lequal);
        shadowTarget = gl.GenFramebuffer(); gl.BindFramebuffer(FramebufferTarget.Framebuffer, shadowTarget);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, TextureTarget.Texture2D, shadowMap, 0);
        var none = GLEnum.None; gl.DrawBuffers(1, &none); gl.ReadBuffer(ReadBufferMode.None); CheckTarget();
    }

    // ------------------------------------------------------------------ getting a ship onto the card

    public void Upload(ShipScene next)
    {
        Drop(); scene = next; shadowStale = true; gl.BindVertexArray(0);
        pieces = next.Pieces.Select(p => new GpuPiece(p, p.Meshes.Select(s => Load(s, next.Ship.Palette[s.Surface])).ToList())).ToList();
        // GL wants depth from -1 to 1 and System.Numerics gives 0 to 1. That costs a little precision; the shader looks it up the same way.
        float r = next.Radius * 1.02f; sunView = Matrix4x4.CreateLookAt(next.Centre + Sun * r * 2, next.Centre, Vector3.UnitY) * Matrix4x4.CreateOrthographic(2 * r, 2 * r, r * .9f, r * 3.1f); shadowTexel = 2 * r / ShadowSize;
    }

    /// <summary>Call when something big enough to matter has moved, such as the hangar doors.</summary>
    public void ShadowsChanged() => shadowStale = true;

    private GpuMesh Load(SubMesh s, Material material)
    {
        uint vao = gl.GenVertexArray(), vertices = gl.GenBuffer(), indices = gl.GenBuffer(); int size = sizeof(Vertex);
        gl.BindVertexArray(vao); gl.BindBuffer(BufferTargetARB.ArrayBuffer, vertices); gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, indices);
        fixed (Vertex* p = s.Vertices) gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(s.Vertices.Length * size), p, BufferUsageARB.StaticDraw);
        fixed (int* p = s.Indices) gl.BufferData(BufferTargetARB.ElementArrayBuffer, (nuint)(s.Indices.Length * 4), p, BufferUsageARB.StaticDraw);
        uint slot = 0; int at = 0; foreach (int n in new[] { 3, 3, 2, 1 }) { gl.EnableVertexAttribArray(slot); gl.VertexAttribPointer(slot++, n, VertexAttribPointerType.Float, false, (uint)size, (void*)at); at += n * 4; }
        gl.BindVertexArray(0); if (material.Tex != TexSet.None) MapsFor(material.Tex);
        return new(vao, vertices, indices, s.Indices.Length, material);
    }

    /// <summary>Colour, normal and occlusion/roughness/metal maps, packed the way the glTF export does.</summary>
    private uint[] MapsFor(TexSet set)
    {
        if (textures.TryGetValue(set, out var known)) return known;
        var m = Textures.Get(set, ShipScene.TextureSize); static float Srgb(float c) => c <= .0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1 / 2.4f) - .055f;
        return textures[set] = [Make(m.Color, c => new(Srgb(c.X), Srgb(c.Y), Srgb(c.Z)), true), Make(m.Normal, n => n * .5f + new Vector3(.5f), false), Make(m.Orm, o => o with { Y = o.Y / 1.4f }, false)];

        uint Make(Vector3[] from, Func<Vector3, Vector3> pack, bool srgb)
        {
            var px = new byte[from.Length * 4];
            Parallel.For(0, from.Length, i => { var c = Vector3.Clamp(pack(from[i]), Vector3.Zero, Vector3.One) * 255 + new Vector3(.5f); px[i * 4] = (byte)c.X; px[i * 4 + 1] = (byte)c.Y; px[i * 4 + 2] = (byte)c.Z; px[i * 4 + 3] = 255; });
            uint id = gl.GenTexture(); gl.BindTexture(TextureTarget.Texture2D, id);
            fixed (byte* p = px) gl.TexImage2D(TextureTarget.Texture2D, 0, srgb ? InternalFormat.Srgb8Alpha8 : InternalFormat.Rgba8, (uint)m.Size, (uint)m.Size, 0, PixelFormat.Rgba, PixelType.UnsignedByte, p);
            gl.GenerateMipmap(TextureTarget.Texture2D); Sampling(GLEnum.LinearMipmapLinear, GLEnum.Linear, GLEnum.Repeat); gl.TexParameter(TextureTarget.Texture2D, (TextureParameterName)0x84FE, 8f); /* anisotropy */ gl.GetError(); return id;
        }
    }

    // ------------------------------------------------------------------ drawing

    /// <param name="pose">Where each moving part stands.</param>
    public void Render(View v, Func<Mover, Matrix4x4> pose)
    {
        if (scene is null) return;
        foreach (var cap in new[] { EnableCap.ScissorTest, EnableCap.StencilTest, EnableCap.Blend, EnableCap.Dither }) gl.Disable(cap);
        gl.ColorMask(true, true, true, true); gl.DepthMask(true); gl.DepthFunc(DepthFunction.Lequal); gl.FrontFace(FrontFaceDirection.Ccw); gl.CullFace(TriangleFace.Back);
        Resize(v.Width, v.Height); if (shadowStale) DrawShadows(pose);

        gl.BindFramebuffer(FramebufferTarget.Framebuffer, msaa); gl.Viewport(0, 0, (uint)v.Width, (uint)v.Height); gl.ClearColor(0, 0, 0, 0); gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        DrawShip(v, pose); DrawSky(v); DrawGlass(v, pose);

        gl.Disable(EnableCap.DepthTest); gl.Disable(EnableCap.CullFace);
        gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, msaa);
        foreach (var (from, to) in new[] { (ReadBufferMode.ColorAttachment0, resolved!), (ReadBufferMode.ColorAttachment1, glow!) })
        { gl.ReadBuffer(from); gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, to.Framebuffer); gl.BlitFramebuffer(0, 0, v.Width, v.Height, 0, 0, v.Width, v.Height, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest); }
        gl.BindVertexArray(emptyVao); gl.UseProgram(blur); Set(blur, "uImage", 0);
        Blur(glow!, glowA!, 1, 0); Blur(glowA!, glowB!, 0, 1); Blur(glowB!, glowA!, 2.4f, 0); Blur(glowA!, glowB!, 0, 2.4f);

        gl.BindFramebuffer(FramebufferTarget.Framebuffer, v.Framebuffer); gl.Viewport(0, 0, (uint)v.Width, (uint)v.Height); gl.UseProgram(finish);
        Bind(0, resolved!.Texture); Bind(1, glowB!.Texture); Set(finish, "uImage", 0); Set(finish, "uGlow", 1); Set(finish, "uGlowStrength", v.Indoors ? .3f : .8f); Set(finish, "uBlackout", v.Blackout);
        gl.DrawArrays(PrimitiveType.Triangles, 0, 3); gl.BindVertexArray(0); gl.UseProgram(0); Bind(1, 0); Bind(0, 0);

        void Blur(Target from, Target to, float x, float y)
        {
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, to.Framebuffer); gl.Viewport(0, 0, (uint)to.Width, (uint)to.Height); Bind(0, from.Texture);
            // Steps scale with the picture, so the glow has the same size in every window
            float px = v.Height / 900f / 4; Set(blur, "uStep", new Vector2(x * px / to.Width, y * px / to.Height) * 4); gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
        }
    }

    private void DrawShadows(Func<Mover, Matrix4x4> pose)
    {
        shadowStale = false; gl.BindFramebuffer(FramebufferTarget.Framebuffer, shadowTarget); gl.Viewport(0, 0, ShadowSize, ShadowSize); gl.Enable(EnableCap.DepthTest); gl.Disable(EnableCap.CullFace); gl.Clear(ClearBufferMask.DepthBufferBit);
        gl.Enable(EnableCap.PolygonOffsetFill); gl.PolygonOffset(1.5f, 2); gl.UseProgram(depth); Set(depth, "uViewProjection", sunView);
        foreach (var p in pieces) { Set(depth, "uModel", p.Piece.Mover is { } m ? pose(m) : Matrix4x4.Identity); foreach (var g in p.Meshes) if (g.Material.Alpha >= 1) Draw(g); }
        gl.Disable(EnableCap.PolygonOffsetFill);
    }

    private void DrawShip(View v, Func<Mover, Matrix4x4> pose)
    {
        gl.Enable(EnableCap.DepthTest); gl.Enable(EnableCap.CullFace); gl.UseProgram(objects); var camera = v.Camera * v.Projection; DrawnTriangles = 0;
        Set(objects, "uViewProjection", camera); Set(objects, "uEye", v.Eye); Set(objects, "uSun", Sun); Set(objects, "uRim", Rim); Set(objects, "uPlanet", Planet); Set(objects, "uExposure", v.Exposure); Set(objects, "uTexel", shadowTexel); Set(objects, "uShadowMatrix", sunView);
        Set(objects, "uMapColor", 0); Set(objects, "uMapNormal", 1); Set(objects, "uMapOrm", 2); Set(objects, "uShadow", 3); Bind(3, shadowMap);
        // Nearest first: what is hidden behind a wall then costs nothing
        foreach (var (p, model) in Seen(v, camera, pose)) { Light(p.Piece, pose, v.Time); Set(objects, "uModel", model); foreach (var g in p.Meshes) if (g.Material.Alpha >= 1) { Use(g.Material); Draw(g); DrawnTriangles += g.Count / 3; } }
    }

    private void DrawGlass(View v, Func<Mover, Matrix4x4> pose)
    {
        gl.UseProgram(objects); gl.Enable(EnableCap.DepthTest); gl.Enable(EnableCap.CullFace); gl.Enable(EnableCap.Blend); gl.DepthMask(false); gl.BlendFuncSeparate(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.Zero, BlendingFactor.One);
        foreach (var (p, model) in Seen(v, v.Camera * v.Projection, pose).Where(q => q.Piece.Meshes.Any(g => g.Material.Alpha < 1)).Reverse()) { Light(p.Piece, pose, v.Time); Set(objects, "uModel", model); foreach (var g in p.Meshes) if (g.Material.Alpha < 1) { Use(g.Material); Draw(g); } }
        gl.Disable(EnableCap.Blend); gl.DepthMask(true);
    }

    private void DrawSky(View v)
    {
        // At the far end of the depth range, so only where no ship is
        gl.UseProgram(sky); gl.Disable(EnableCap.DepthTest); gl.Disable(EnableCap.CullFace); gl.BindVertexArray(emptyVao);
        float tan = MathF.Tan(v.Angle / 2); var right = Vector3.Normalize(Vector3.Cross(v.Ahead, Vector3.UnitY)); var up = Vector3.Cross(right, v.Ahead);
        Set(sky, "uAhead", v.Ahead); Set(sky, "uRight", right * tan * v.Width / Math.Max(1, v.Height)); Set(sky, "uUp", up * tan); Set(sky, "uPlanet", Planet); Set(sky, "uSun", Sun); Set(sky, "uExposure", MathF.Min(v.Exposure, 1.6f));
        gl.Enable(EnableCap.DepthTest); gl.DepthMask(false); gl.DrawArrays(PrimitiveType.Triangles, 0, 3); gl.DepthMask(true);
    }

    private IEnumerable<(GpuPiece Piece, Matrix4x4 Model)> Seen(View v, Matrix4x4 camera, Func<Mover, Matrix4x4> pose)
    {
        var seen = new List<(GpuPiece, Matrix4x4, float)>();
        foreach (var p in pieces)
        {
            var b = p.Piece.Bounds; var model = Matrix4x4.Identity;
            if (p.Piece.Mover is { } m) { model = pose(m); float r = MathF.Max(b.Min.Length(), b.Max.Length()); b = new(model.Translation - new Vector3(r), model.Translation + new Vector3(r)); }
            if (InView(b, camera)) seen.Add((p, model, Vector3.DistanceSquared(v.Eye, Vector3.Clamp(v.Eye, b.Min, b.Max))));
        }
        return seen.OrderBy(q => q.Item1.Piece.Lighting is null ? v.Indoors ? 1e9f : -1 : q.Item3).Select(q => (q.Item1, q.Item2));
    }

    /// <summary>False when all corners are beyond the same edge of the picture.</summary>
    private static bool InView(Box b, Matrix4x4 camera)
    {
        int left = 0, right = 0, low = 0, high = 0, behind = 0;
        for (int i = 0; i < 8; i++)
        {
            var q = Vector4.Transform(new Vector3((i & 1) == 0 ? b.Min.X : b.Max.X, (i & 2) == 0 ? b.Min.Y : b.Max.Y, (i & 4) == 0 ? b.Min.Z : b.Max.Z), camera);
            if (q.X < -q.W) left++; if (q.X > q.W) right++; if (q.Y < -q.W) low++; if (q.Y > q.W) high++; if (q.W < 0) behind++;
        }
        return left < 8 && right < 8 && low < 8 && high < 8 && behind < 8;
    }

    private void Light(Piece piece, Func<Mover, Matrix4x4> pose, float time)
    {
        // Lamps in an escape pod fly with it
        var room = piece.Lighting; var pod = piece.Mover?.Carrier ?? (piece.Mover is { Kind: "escape_pod" } m ? m : null); var by = pod is null ? default : pose(pod).Translation - pod.Pivot;
        Set(objects, "uIndoors", room is null or { Daylight: true } ? 0 : 1); Set(objects, "uLampCount", room?.Lamps.Count ?? 0); if (room is null) return;
        Set(objects, "uAmbient", room.Ambient); int n = room.Lamps.Count; if (n == 0) return;
        Span<Vector4> at = stackalloc Vector4[n], color = stackalloc Vector4[n];
        for (int i = 0; i < n; i++) { var l = room.Lamps[i]; at[i] = new(l.Position + by, l.Range); color[i] = new(l.Color * l.Intensity * (l.Flickers ? Flicker(time + l.Position.X * 3.7f + l.Position.Z) : 1), 0); }
        fixed (Vector4* p = at) gl.Uniform4(Location(objects, "uLampAt[0]"), (uint)n, (float*)p); fixed (Vector4* p = color) gl.Uniform4(Location(objects, "uLampColor[0]"), (uint)n, (float*)p);
    }

    /// <summary>A tired tube: mostly on, with short fits.</summary>
    private static float Flicker(float t) { float fit = MathF.Sin(t * .9f) + MathF.Sin(t * 2.3f + 1); return fit < 1.1f ? 1 : MathF.Sin(t * 41) * MathF.Sin(t * 67) > 0 ? .15f : .9f; }

    private void Use(Material m)
    {
        Set(objects, "uColor", m.Color); Set(objects, "uEmissive", m.Emissive); Set(objects, "uMetal", m.Metallic); Set(objects, "uRough", m.Roughness); Set(objects, "uAlpha", m.Alpha); Set(objects, "uTextured", m.Tex == TexSet.None ? 0 : 1);
        if (m.Tex != TexSet.None) { var maps = MapsFor(m.Tex); for (uint i = 0; i < 3; i++) Bind(i, maps[i]); }
    }

    private void Draw(GpuMesh g) { gl.BindVertexArray(g.Vao); gl.DrawElements(PrimitiveType.Triangles, (uint)g.Count, DrawElementsType.UnsignedInt, null); }

    /// <summary>Waits until the graphics card is done, for measuring.</summary>
    public void Finish() => gl.Finish();

    /// <summary>Reads back what was drawn last, top row first, three bytes per pixel.</summary>
    public byte[] Read(View v)
    {
        var px = new byte[v.Width * v.Height * 4]; gl.BindFramebuffer(FramebufferTarget.Framebuffer, v.Framebuffer); gl.PixelStore(PixelStoreParameter.PackAlignment, 1);
        fixed (byte* p = px) gl.ReadPixels(0, 0, (uint)v.Width, (uint)v.Height, PixelFormat.Rgba, PixelType.UnsignedByte, p);
        var rgb = new byte[v.Width * v.Height * 3]; for (int y = 0; y < v.Height; y++) for (int x = 0; x < v.Width; x++) Array.Copy(px, ((v.Height - 1 - y) * v.Width + x) * 4, rgb, (y * v.Width + x) * 3, 3);
        return rgb;
    }

    // ------------------------------------------------------------------ GL chores

    private void Bind(uint unit, uint texture) { gl.ActiveTexture(TextureUnit.Texture0 + (int)unit); gl.BindTexture(TextureTarget.Texture2D, texture); gl.ActiveTexture(TextureUnit.Texture0); }
    private void Sampling(GLEnum min, GLEnum mag, GLEnum wrap)
    {
        foreach (var (name, value) in new[] { (TextureParameterName.TextureMinFilter, min), (TextureParameterName.TextureMagFilter, mag), (TextureParameterName.TextureWrapS, wrap), (TextureParameterName.TextureWrapT, wrap) }) gl.TexParameter(TextureTarget.Texture2D, name, (int)value);
    }

    private int Location(uint program, string name) => locations.TryGetValue((program, name), out int l) ? l : locations[(program, name)] = gl.GetUniformLocation(program, name);
    private void Set(uint program, string name, int value) => gl.Uniform1(Location(program, name), value);
    private void Set(uint program, string name, float value) => gl.Uniform1(Location(program, name), value);
    private void Set(uint program, string name, Vector2 value) => gl.Uniform2(Location(program, name), value);
    private void Set(uint program, string name, Vector3 value) => gl.Uniform3(Location(program, name), value);
    private void Set(uint program, string name, Matrix4x4 value) => gl.UniformMatrix4(Location(program, name), 1, false, (float*)&value);

    private void Resize(int width, int height)
    {
        if (resolved is { } r && r.Width == width && r.Height == height) return;
        DropTargets(); msaaColor = Buffer(InternalFormat.Rgba8); msaaGlow = Buffer(InternalFormat.Rgba8); msaaDepth = Buffer(InternalFormat.DepthComponent24);
        msaa = gl.GenFramebuffer(); gl.BindFramebuffer(FramebufferTarget.Framebuffer, msaa);
        gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, RenderbufferTarget.Renderbuffer, msaaColor); gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment1, RenderbufferTarget.Renderbuffer, msaaGlow); gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, msaaDepth);
        var both = stackalloc GLEnum[] { GLEnum.ColorAttachment0, GLEnum.ColorAttachment1 }; gl.DrawBuffers(2, both); CheckTarget();
        resolved = MakeTarget(width, height); glow = MakeTarget(width, height); glowA = MakeTarget(Math.Max(1, width / 4), Math.Max(1, height / 4)); glowB = MakeTarget(glowA.Width, glowA.Height);
        uint Buffer(InternalFormat format) { uint b = gl.GenRenderbuffer(); gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, b); gl.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, Samples, format, (uint)width, (uint)height); return b; }
    }

    private Target MakeTarget(int width, int height)
    {
        uint texture = gl.GenTexture(), target = gl.GenFramebuffer(); gl.BindTexture(TextureTarget.Texture2D, texture); gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)width, (uint)height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null); Sampling(GLEnum.Linear, GLEnum.Linear, GLEnum.ClampToEdge);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, target); gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, texture, 0); CheckTarget(); return new(target, texture, width, height);
    }

    private void CheckTarget() { var s = gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer); if (s != GLEnum.FramebufferComplete) throw new InvalidOperationException($"Framebuffer incomplete: {s}"); }

    private uint Program(string header, string vertex, string fragment)
    {
        uint Compile(ShaderType type, string source) { uint s = gl.CreateShader(type); gl.ShaderSource(s, header + source); gl.CompileShader(s); return gl.GetShader(s, ShaderParameterName.CompileStatus) != 0 ? s : throw new InvalidOperationException($"{type}: {gl.GetShaderInfoLog(s)}"); }
        uint p = gl.CreateProgram(), a = Compile(ShaderType.VertexShader, vertex), b = Compile(ShaderType.FragmentShader, fragment); gl.AttachShader(p, a); gl.AttachShader(p, b); gl.LinkProgram(p);
        if (gl.GetProgram(p, ProgramPropertyARB.LinkStatus) == 0) throw new InvalidOperationException(gl.GetProgramInfoLog(p));
        gl.DeleteShader(a); gl.DeleteShader(b); return p;
    }

    private void Drop() { foreach (var g in pieces.SelectMany(p => p.Meshes)) { gl.DeleteVertexArray(g.Vao); gl.DeleteBuffer(g.Vertices); gl.DeleteBuffer(g.Indices); } pieces = []; }
    private void DropTargets()
    {
        if (resolved is null) return; gl.DeleteFramebuffer(msaa); gl.DeleteRenderbuffer(msaaColor); gl.DeleteRenderbuffer(msaaGlow); gl.DeleteRenderbuffer(msaaDepth);
        foreach (var t in new[] { resolved, glow!, glowA!, glowB! }) { gl.DeleteFramebuffer(t.Framebuffer); gl.DeleteTexture(t.Texture); } resolved = null;
    }

    public void Dispose()
    {
        Drop(); DropTargets(); foreach (uint t in textures.Values.SelectMany(t => t)) gl.DeleteTexture(t); foreach (uint p in new[] { objects, depth, sky, blur, finish }) gl.DeleteProgram(p);
        gl.DeleteVertexArray(emptyVao); gl.DeleteFramebuffer(shadowTarget); gl.DeleteTexture(shadowMap);
    }
}
