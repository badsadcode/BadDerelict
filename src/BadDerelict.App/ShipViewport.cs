using System.Diagnostics;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using Avalonia.Rendering;
using Avalonia.Threading;
using BadDerelict.Core.Interiors;
using BadDerelict.Viewport;

namespace BadDerelict.App;

/// <summary>
/// The picture of the ship. Outside, the camera circles it; inside, an <see cref="Explorer"/> walks and this passes on keys and mouse.
/// The drawing itself is in <see cref="SceneRenderer"/>.
/// </summary>
public sealed class ShipViewport : OpenGlControlBase, ICustomHitTest
{
    private const float OrbitAngle = .6f, WalkAngle = 1.15f, WalkPace = 3.2f, RunPace = 7;
    private readonly Stopwatch clock = Stopwatch.StartNew(); private readonly HashSet<Key> keys = [];
    private SceneRenderer? renderer; private bool upload; private TimeSpan last;
    private float yaw = .66f, pitch = .3f, distance = 100, exposure = View.Outdoors; private Vector3 target; private Point pointer;
    private bool looking; private (string? Room, string? Ride) told; private string? shot; private int settled; private double drawing;

    public ShipScene? Scene { get; private set; }
    /// <summary>Exists for every ship with rooms, also while looking from outside: it holds the doors.</summary>
    public Explorer? Explorer { get; private set; }
    public bool Inside { get; private set; }
    /// <summary>The mouse turns the head and its pointer is hidden.</summary>
    public bool Looking => looking;

    public event Action? InsideChanged, LookingChanged;
    /// <summary>The room walked into, and what can be ridden from here.</summary>
    public event Action<string?, string?>? PlaceChanged;
    public event Action<string>? Failed;
    public event Action? ShotTaken;

    public ShipViewport() => Focusable = true;
    public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    public void Show(ShipScene scene)
    {
        // Neighbouring seeds are compared more easily when the camera stays; it only moves for a ship of another size
        bool frame = Scene is null || Inside || MathF.Abs(scene.Radius / Scene.Radius - 1) > .3f; StepOut();
        Scene = scene; Explorer = scene.Ship.Interior is { } m ? new(m) : null; upload = true;
        target = scene.Centre; if (frame) Frame(); RequestNextFrameRendering();
    }

    private void Frame() { if (Scene is null) return; target = Scene.Centre; distance = Scene.Radius * 2.5f; yaw = .66f; pitch = .3f; RequestNextFrameRendering(); }

    // ------------------------------------------------------------------ going in and out

    public void StepIn(Room? room = null)
    {
        if (Explorer is not { } who || Scene?.Ship.Interior is not { } m) return;
        Face(room is null ? who.Facing ?? m.StartFacing : who.Visit(room) ?? m.StartFacing); who.Facing = null;
        if (!Inside) { Inside = true; exposure = ExposureHere(); InsideChanged?.Invoke(); }
        Focus(); RequestNextFrameRendering();
    }

    private void Face(Vector3 way) { yaw = MathF.Atan2(-way.X, -way.Z); pitch = Explorer?.Seat is null ? .05f : .14f; }
    /// <summary>Straight into the driver's seat of a vehicle.</summary>
    public void SitDown() { if (Explorer is null || Scene?.Ship.Interior?.IsVehicle != true) return; Explorer.Sit(); StepIn(); }

    public void StepOut()
    {
        if (!Inside) return;
        Look(false); Inside = false; exposure = View.Outdoors; told = default; PlaceChanged?.Invoke(null, null); InsideChanged?.Invoke(); Frame();
    }

    public bool GateOpen { get => Explorer?.GateWanted ?? false; set { if (Explorer is null) return; Explorer.GateWanted = value; RequestNextFrameRendering(); } }

    public bool RampLowered { get => Explorer?.RampWanted ?? false; set { if (Explorer is null) return; Explorer.RampWanted = value; RequestNextFrameRendering(); } }
    public bool PodsLaunched { get => Explorer?.PodsWanted ?? false; set { if (Explorer is null) return; Explorer.PodsWanted = value; RequestNextFrameRendering(); } }

    public bool DoorsOpen { set { if (Explorer is null) return; Explorer.DoorsWanted = value; RequestNextFrameRendering(); } }
    public bool Rolling { set { if (Explorer is null) return; Explorer.Rolling = value; RequestNextFrameRendering(); } }
    public Core.Vehicles.Drive Drive { get => Explorer?.DriveWanted ?? default; set { if (Explorer is null) return; Explorer.DriveWanted = value; RequestNextFrameRendering(); } }

    private void Look(bool on)
    {
        if (looking == on || on && !MouseLook.Supported) return;
        looking = on; Cursor = on ? new Cursor(StandardCursorType.None) : null; if (on) MouseLook.Rest(Home); LookingChanged?.Invoke(); RequestNextFrameRendering();
    }
    private PixelPoint Home => this.PointToScreen(new Point(Math.Floor(Bounds.Width / 2), Math.Floor(Bounds.Height / 2)));

    // ------------------------------------------------------------------ one frame

    private Vector3 Ahead => -new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
    private bool Down(Key a, Key b) => keys.Contains(a) || keys.Contains(b);

    private void Advance(float seconds)
    {
        if (looking) { var d = MouseLook.Take(Home); Turn((float)d.X * .0022f, (float)d.Y * .0022f); }
        Vector2 ahead = new(-MathF.Sin(yaw), -MathF.Cos(yaw)), right = new(MathF.Cos(yaw), -MathF.Sin(yaw)), move = default;
        if (Down(Key.W, Key.Up)) move += ahead; if (Down(Key.S, Key.Down)) move -= ahead; if (Down(Key.D, Key.Right)) move += right; if (Down(Key.A, Key.Left)) move -= right;
        if (move != default) move = Vector2.Normalize(move);
        if (Inside && move != default) Explorer!.Walk(move * seconds * (Down(Key.LeftShift, Key.RightShift) ? RunPace : WalkPace));
        else if (move != default && Scene is { } s) target = Vector3.Clamp(target + new Vector3(move.X, 0, move.Y) * seconds * distance * .5f, s.Centre - new Vector3(s.Radius), s.Centre + new Vector3(s.Radius));
        if (Explorer?.BigPartsMoving == true) renderer?.ShadowsChanged();
        if (Explorer != null) Explorer.Present = Inside; Explorer?.Advance(seconds); if (Inside && Explorer!.Facing is { } way) { Face(way); Explorer.Facing = null; }
        if (Inside) exposure = float.Lerp(exposure, ExposureHere(), 1 - MathF.Exp(-seconds * 2.5f));
    }

    /// <summary>Eyes adapt to the room they are in.</summary>
    private float ExposureHere()
    {
        if (Scene?.Ship.Interior is { IsVehicle: true }) return Explorer?.Seat is null ? View.Outdoors : 1.5f;
        if (Explorer?.Room is not { } r || Scene?.Ship.Interior is not { } m) return exposure;
        if (!rooms.TryGetValue(r, out var light)) rooms.Add(r, light = new RoomLighting(m, [r])); return light.Exposure;
    }
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Room, RoomLighting> rooms = [];

    private void Turn(float x, float y) { yaw -= x; pitch = Math.Clamp(pitch + y, -1.5f, 1.5f); }

    private void Tell()
    {
        if (!Inside) return;
        var now = (Explorer!.Seat is { } s ? s.Kind == "driver_seat" ? "driver's seat" : "passenger seat" : Explorer.Room?.Kind, ride: Explorer.Hint); if (now == told) return;
        told = now; Dispatcher.UIThread.Post(() => PlaceChanged?.Invoke(now.Item1, now.ride));
    }

    protected override void OnOpenGlInit(GlInterface gl)
    {
        try { renderer = new(gl.GetProcAddress, GlVersion.Type == GlProfileType.OpenGLES); } catch (Exception e) { Report(e); }
        upload = Scene is not null;
    }

    protected override void OnOpenGlDeinit(GlInterface gl) { renderer?.Dispose(); renderer = null; }

    protected override void OnOpenGlRender(GlInterface gl, int framebuffer)
    {
        if (renderer is null || Scene is null) return;
        double scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1; int width = Math.Max(1, (int)(Bounds.Width * scaling)), height = Math.Max(1, (int)(Bounds.Height * scaling));
        var now = clock.Elapsed; float seconds = Math.Clamp((float)(now - last).TotalSeconds, 0, .05f); last = now;
        try
        {
            if (upload) { renderer.Upload(Scene); upload = false; }
            Advance(seconds); Tell();
            var view = Inside ? new View((uint)framebuffer, width, height, Explorer!.Eye, Ahead, WalkAngle, .05f, exposure) { Indoors = Explorer.Room != null, Blackout = Explorer.Blackout }
                : new View((uint)framebuffer, width, height, target - Ahead * distance, Ahead, OrbitAngle, MathF.Max(.1f, distance * .01f));
            var begun = clock.Elapsed; renderer.Render(view with { Time = (float)now.TotalSeconds }, v => Explorer?.PoseOf(v) ?? v.Pose(0));
            if (shot != null && settled > 20) { renderer.Finish(); drawing += (clock.Elapsed - begun).TotalMilliseconds; }
            // Let doors and exposure settle before the picture is taken
            if (shot != null && ++settled > 60 && Explorer?.BigPartsMoving != true) { File.WriteAllBytes(shot, Core.Export.Png.Encode(width, height, renderer.Read(view))); shot = null; Console.WriteLine($"{drawing / (settled - 21):0.0} ms per frame, {renderer.DrawnTriangles} triangles, {width} x {height}"); Dispatcher.UIThread.Post(() => ShotTaken?.Invoke()); }
        }
        catch (Exception e) { Report(e); renderer = null; return; }
        // Outside nothing moves by itself, so the graphics card may rest
        if (Inside || keys.Count > 0 || shot != null || Explorer?.Moving == true) RequestNextFrameRendering();
    }

    private void Report(Exception e) => Dispatcher.UIThread.Post(() => Failed?.Invoke(e.Message));

    /// <summary>Saves the picture as soon as everything on it has come to rest.</summary>
    public void TakeShot(string file) { shot = file; settled = 0; drawing = 0; RequestNextFrameRendering(); }

    // ------------------------------------------------------------------ mouse and keyboard

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        Focus(); pointer = e.GetPosition(this);
        if (Inside && MouseLook.Supported) { Look(true); return; }
        e.Pointer.Capture(this); if (!Inside && e.ClickCount == 2) Frame();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var p = e.GetCurrentPoint(this); var d = p.Position - pointer; pointer = p.Position; if (looking) return;
        bool left = p.Properties.IsLeftButtonPressed, other = p.Properties.IsRightButtonPressed || p.Properties.IsMiddleButtonPressed;
        if (left) Turn((float)d.X * .006f, (float)d.Y * .006f);
        else if (other && !Inside && Scene is { } s)
        {
            float scale = distance * 2 * MathF.Tan(OrbitAngle / 2) / MathF.Max(1, (float)Bounds.Height); var right = new Vector3(MathF.Cos(yaw), 0, -MathF.Sin(yaw)); var up = Vector3.Cross(right, Ahead);
            target = Vector3.Clamp(target + (right * -(float)d.X + up * (float)d.Y) * scale, s.Centre - new Vector3(s.Radius), s.Centre + new Vector3(s.Radius));
        }
        if (left || other) RequestNextFrameRendering();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) => e.Pointer.Capture(null);

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        e.Handled = true; if (Inside || Scene is null) return;
        distance = Math.Clamp(distance * MathF.Pow(.88f, (float)e.Delta.Y), Scene.Radius * .08f, Scene.Radius * 8); RequestNextFrameRendering();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        bool first = keys.Add(e.Key); e.Handled = true;
        switch (e.Key)
        {
            case Key.W or Key.A or Key.S or Key.D or Key.Up or Key.Down or Key.Left or Key.Right or Key.LeftShift or Key.RightShift: break;
            case Key.E when Inside: if (first) Explorer!.Go(1); break;
            case Key.Q when Inside: if (first) Explorer!.Go(-1); break;
            case Key.Escape when Inside: if (looking) Look(false); else StepOut(); break;
            default: keys.Remove(e.Key); e.Handled = false; break;
        }
        RequestNextFrameRendering(); base.OnKeyDown(e);
    }

    protected override void OnKeyUp(KeyEventArgs e) { keys.Remove(e.Key); base.OnKeyUp(e); }
    protected override void OnLostFocus(FocusChangedEventArgs e) { keys.Clear(); Look(false); base.OnLostFocus(e); }
}
