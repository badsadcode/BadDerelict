using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using BadDerelict.Core;
using BadDerelict.Core.Export;
using BadDerelict.Core.Families;
using BadDerelict.Core.Interiors;
using BadDerelict.Render;

const string Help = """
BadDerelict - procedural spaceship generator

  badderelict list                              families and classes
  badderelict generate --family F --class C     writes <name>.glb and <name>.json
  badderelict render   --family F --class C     writes a PNG
  badderelict lineup                            every family x class on one sheet, plus silhouettes
                     --family F                 instead: every design of one family
  badderelict rooms    --family F --class C     lists rooms with ids, kinds and positions
  badderelict tour     --family F --class C     one view of every kind of room, or --room a,b,c
  badderelict plan     --family F --class C     writes deck plans as SVG
  badderelict survey   --family F --class C     --count 24 seeds as black outlines (side, top), how alike they
                                                are and which have rooms; --look space draws them lit instead
  badderelict check                             geometry sanity for one ship, or all without --family

Common options
  --seed N          default 1; same seed, same ship
  --design KEY      pick a layout ('list' shows them); otherwise the seed chooses
  --parts LIST      pin parts of assembled ships, e.g. bow=split,stern=bar; the seed picks the rest
  --out PATH        output directory (generate, lineup) or file (render); default out/
  --tex N           texture size, default 1024
  --interior        build rooms too (generate, render, check); 'list' shows which designs have them.
                    '--interior auto' adds rooms only where the ship has space for them
Render options
  --look studio|space|silhouette|facing     facing paints inside-out faces red
  --yaw 38 --pitch 18 --zoom 1 --width 1600 --height 900 --samples 48 --ortho
  --room ID|KIND                            stand inside a room (implies --interior, --look space)
  --eye x,y,z --at x,y,z --fov 74           stand anywhere and look at a point
  --doors 1 --gate 1 --ramp 1               mothership and dropship: open the doors, open the hangar, lower the ramp (0 to 1)

Mothership (--design mothership with --class freighter, or warship for the armed one; any --family)
  Always has its rooms. 'generate' also writes _lod1, _lod2 and _collision files; 'check' also walks a broad game
  character through it and flies the craft out. --parts craft=13x9.4x4.4 sets the craft: length x width x height

  --dropship        mothership: park a dropship of the same yard and seed in the hangar, ramp down
  --pods            mothership: four escape pods with four seats each; --launch 0 to 1 shows them on their way

Dropship (--class dropship; any --family)
  Seats eight, 13 x 9.4 x 4.4 m, with a cockpit, a troop bay and a tail ramp. Place it on a mothership's hangar_dock_1
  marker and it stands on the floor there, nose to the gate

Vehicles (--class vehicle; any --family; --design scout, rover or hauler)
  Stand on their wheels at y = 0. Doors, wheels, hubs and suspension arms are parts of their own, with their limits
  --doors 0 to 1    opens the doors in renders
  --steer -1 to 1   full lock right to left; --bounce -1 to 1 moves the suspension from hanging free to pushed right up
  --roll METRES     turns the wheels as if driven that far
  --room cabin      looks out from behind the front seats

Results are printed to stdout as JSON; errors go to stderr with exit code 1.
""";

if (args.Length == 0 || args[0] is "help" or "--help" or "-h") { Console.WriteLine(Help); return 0; }
try
{
    var o = new Options(args[1..]);
    object result = args[0] switch
    {
        "list" => new { families = Family.All.Select(f => new { key = f.Key, name = f.Name, designs = Enum.GetValues<ShipClass>().ToDictionary(c => c.ToString().ToLowerInvariant(), f.Designs), interiors = WithInterior(f), interiorDependsOnSeed = Enum.GetValues<ShipClass>().SelectMany(f.Designs).Where(f.IsAssembled) }), classes = Enum.GetNames<ShipClass>().Select(c => c.ToLowerInvariant()) },
        "generate" => Generate(o),
        "render" => RenderOne(o),
        "lineup" => Lineup(o),
        "rooms" => Rooms(o),
        "plan" => Plan(o),
        "tour" => Tour(o),
        "survey" => SurveySeeds(o),
        "check" => Check(o),
        _ => throw new ArgumentException($"Unknown command '{args[0]}'. Run 'badderelict help'."),
    };
    o.EnsureAllUsed();
    Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    return result is CheckReport { Ok: false } ? 1 : 0;
}
catch (Exception e) when (e is ArgumentException or FormatException or IOException) { Console.Error.WriteLine("error: " + e.Message); return 1; }

static ShipModel Ship(Options o, bool interior = false)
{
    var s = Family.Build(new(o.Text("family") ?? throw new ArgumentException("--family is required"), o.Enum("class", ShipClass.Freighter), o.Seed(), o.Text("design"), o.Text("parts")) { WithDropship = o.Flag("dropship"), WithPods = o.Flag("pods") });
    if (s.Interior is { Named: true } n) { n.DoorsOpen = o.Float("doors", 0); n.GateOpen = o.Float("gate", 0); n.RampsOpen = o.Float("ramp", n.RampsOpen); n.PodsAway = o.Float("launch", 0); if (n.IsVehicle) n.Drive = new(o.Float("steer", 0), o.Float("bounce", 0), o.Float("roll", 0)); }
    if (interior || o.Flag("interior") || o.Text("interior") is "auto" && s.SupportsInterior) s.BuildInterior();
    return s;
}

static object Rooms(Options o)
{
    var s = Ship(o, true); var m = s.Interior!;
    return new { name = s.Name, rooms = m.Rooms.Select(r => new { r.Id, r.Kind, floor = MathF.Round(r.Floor, 2), area = MathF.Round(r.Area), centre = new[] { MathF.Round(r.Box.Centre.X, 1), MathF.Round(r.Box.Centre.Y, 1), MathF.Round(r.Box.Centre.Z, 1) }, windows = m.Windows.Count(w => w.Room == r.Id), slots = m.Slots.Count(q => q.Room == r.Id) }) };
}

static object Tour(Options o)
{
    var s = Ship(o, true); var m = s.Interior!; int w = o.Int("width", 900), h = o.Int("height", 520), cols = o.Int("cols", 3); string file = o.Text("out") ?? Path.Combine("out", Slug(s) + "-tour.png");
    var rd = new Renderer(s, o.Int("tex", 1024));
    var pick = o.Text("room") is { } list ? list.Split(',').Select(q => FindRoom(m, q.Trim())).ToList() : m.Rooms.Where(r => r.Kind is not ("lift" or "?")).GroupBy(r => r.Kind).Select(g => g.OrderByDescending(r => m.Windows.Count(q => q.Room == r.Id)).First()).ToList();
    var sheet = new Image(w * cols, h * ((pick.Count + cols - 1) / cols)); int samples = o.Int("samples", 48); float fov = o.Float("fov", 74);
    for (int i = 0; i < pick.Count; i++) { var (e, a) = StandIn(pick[i], m, rd); sheet.Paste(rd.Render(new(w, h, Samples: samples, Look: Look.Space, Eye: e, At: a, Fov: fov)), i % cols * w, i / cols * h); }
    if (Path.GetDirectoryName(file) is { Length: > 0 } d) Directory.CreateDirectory(d);
    File.WriteAllBytes(file, sheet.ToPng()); return new { name = s.Name, file, rooms = pick.Select(r => new { r.Id, r.Kind }) };
}

static Room FindRoom(InteriorModel m, string where) => m.Rooms.Where(q => q.Id.ToString() == where || q.Kind == where).MaxBy(q => m.Windows.Count(v => v.Room == q.Id) * 100 + q.Area) ?? throw new ArgumentException($"No room '{where}'. Kinds: {string.Join(", ", m.Rooms.Select(q => q.Kind).Distinct())}");

static object Plan(Options o)
{
    var s = Ship(o, true); string file = o.Text("out") ?? Path.Combine("out", Slug(s) + "-plan.svg");
    if (Path.GetDirectoryName(file) is { Length: > 0 } d) Directory.CreateDirectory(d);
    File.WriteAllText(file, DeckPlan.Svg(s)); return new { name = s.Name, file };
}

/// <summary>Finds the spot in a room with the best view of it: as far back as possible, nothing in the face.</summary>
static (Vector3 eye, Vector3 at) StandIn(Room r, InteriorModel m, Renderer rd)
{
    // Vehicles have seats, not floors to stand on: sit down behind the front row
    if (m.IsVehicle) { var front = m.Slots.Where(q => q.Kind.EndsWith("_seat")).MaxBy(q => q.Position.Z)!.Position; var sit = new Vector3(0, front.Y + InteriorModel.SeatedEye, front.Z - .2f); return (sit, sit + new Vector3(0, -.16f, 1)); }
    var walker = new Walker(m); var best = (score: -1f, eye: r.Box.Centre, at: r.Box.Centre + Vector3.UnitZ); float eyeY = r.Floor + 1.62f;
    for (int i = 0; i < 9; i++) for (int j = 0; j < 9; j++)
    {
        var p = new Vector3(float.Lerp(r.Box.Min.X + .4f, r.Box.Max.X - .4f, i / 8f), eyeY, float.Lerp(r.Box.Min.Z + .4f, r.Box.Max.Z - .4f, j / 8f)); if (walker.StepTo(p.X, p.Z, r.Floor) is null) continue;
        for (int a = 0; a < 16; a++)
        {
            if (r.Kind == "corridor" && a % 8 != (r.Box.Size.Z > r.Box.Size.X ? 0 : 4)) continue;
            float yaw = MathF.Tau * a / 16, sum = 0, min = 99; for (int k = -3; k <= 3; k++) for (int v = -1; v <= 1; v++) { var d = Vector3.Normalize(new(MathF.Sin(yaw + k * .2f), v * .22f - .08f, MathF.Cos(yaw + k * .2f))); float t = MathF.Min(Exit(r.Box, p, d), rd.Clearance(p, d)); sum += MathF.Sqrt(t); min = MathF.Min(min, t); }
            // Furniture in frame is good, a window is better
            float seen = 0; bool InFrame(Vector3 q) { var v = q - p; float l = new Vector2(v.X, v.Z).Length(); return l > 1.2f && (v.X * MathF.Sin(yaw) + v.Z * MathF.Cos(yaw)) / l > .85f; }
            seen += r.Furniture.Count(f => InFrame(f.Centre)) * 1.6f + m.Windows.Count(w => w.Room == r.Id && InFrame(w.Tunnel.Centre)) * 7;
            float score = (sum + MathF.Min(seen, 26)) * MathF.Min(1, min / 1.1f); if (score > best.score) best = (score, p, p + new Vector3(MathF.Sin(yaw), r.Height > 4 ? .06f : -.1f, MathF.Cos(yaw)));
        }
    }
    return (best.eye, best.at);

    // Only distance inside the room counts, or every camera would press its nose to a window.
    static float Exit(Box b, Vector3 p, Vector3 d) { float t = 99; for (int i = 0; i < 3; i++) if (MathF.Abs(d[i]) > 1e-5f) t = MathF.Min(t, ((d[i] > 0 ? b.Max[i] : b.Min[i]) - p[i]) / d[i]); return t; }
}

static string Slug(ShipModel s) => $"{s.Recipe.Family}-{s.Recipe.Class.ToString().ToLowerInvariant()}-{(s.Recipe.Design is { } d ? d + "-" : "")}{s.Recipe.Seed}{(s.Recipe.WithDropship ? "-with-dropship" : "")}{(s.Recipe.WithPods ? "-with-pods" : "")}";

/// Asks the ships themselves, so this can never disagree with what 'generate --interior' accepts.
static List<string> WithInterior(Family f) =>
    [.. from c in Enum.GetValues<ShipClass>() from d in f.Designs(c).DefaultIfEmpty() where !f.IsAssembled(d) && Family.Build(new(f.Key, c, 1, d)).SupportsInterior select $"{c.ToString().ToLowerInvariant()} {d}".Trim()];

static object Generate(Options o)
{
    var s = Ship(o); var dir = o.Text("out") ?? "out"; int tex = o.Int("tex", 1024);
    Directory.CreateDirectory(dir);
    string glb = Path.Combine(dir, Slug(s) + ".glb"), json = Path.Combine(dir, Slug(s) + ".json");
    File.WriteAllBytes(glb, GlbExporter.Write(s, tex)); File.WriteAllText(json, GlbExporter.Sidecar(s));
    var (lo, hi) = s.Bounds();
    if (s.Interior is { Named: true })
    {
        // Same nodes in every file, so a game can swap one hull or room at a time
        var far = new[] { 1, 2, ShipRecipe.Shell }.AsParallel().AsOrdered().Select(d => Family.Build(s.Recipe with { Detail = d })).ToList(); var files = new[] { "_lod1", "_lod2", "_collision" }.Select(q => Path.Combine(dir, Slug(s) + q + ".glb")).ToList();
        for (int i = 0; i < 2; i++) File.WriteAllBytes(files[i], GlbExporter.Write(far[i], Math.Max(16, tex >> i + 1))); File.WriteAllBytes(files[2], GlbExporter.WriteCollision(far[2]));
        return new { name = s.Name, design = s.Recipe.Design, parts = s.Parts, glb, json, lods = files.Take(2), collision = files[2], length = MathF.Round(hi.Z - lo.Z, 1), rooms = s.Interior.Rooms.Count, movers = s.Interior.Movers.Count, markers = s.Interior.Slots.Count, triangles = far.Take(2).Prepend(s).Select(q => new { hull = q.Mesh.TriangleCount, rooms = q.Interior!.Rooms.Sum(r => r.Mesh.TriangleCount) }) };
    }
    return new { name = s.Name, design = s.Recipe.Design, parts = s.Parts, glb, json, triangles = s.Mesh.TriangleCount, length = MathF.Round(hi.Z - lo.Z, 1), decks = s.Decks.Count, windows = s.Openings.Count, sockets = s.Sockets.Count, rooms = s.Interior?.Rooms.Count ?? 0, interiorTriangles = s.Interior?.Rooms.Sum(r => r.Mesh.TriangleCount) ?? 0, windowsYouCanSeeThrough = s.Interior?.Windows.Count ?? 0 };
}

static object RenderOne(Options o)
{
    string? where = o.Text("room"); var s = Ship(o, where != null); var look = o.Enum("look", where != null || o.Has("eye") ? Look.Space : Look.Studio); var rd = new Renderer(s, o.Int("tex", 1024)); Vector3? eye = null; Vector3 at = default;
    if (where != null) { var r = FindRoom(s.Interior!, where); var (e, a) = StandIn(r, s.Interior!, rd); eye = e; at = a; }
    if (o.Has("eye")) { eye = o.Vector("eye"); at = o.Vector("at"); }
    string file = o.Text("out") ?? Path.Combine("out", Slug(s) + ".png");
    var shot = new Shot(o.Int("width", 1600), o.Int("height", 900), o.Float("yaw", 38), o.Float("pitch", 18), o.Int("samples", look is Look.Studio or Look.Space ? 48 : 8), look, o.Flag("ortho"), o.Float("zoom", 1),
        new(o.Float("fx", 0), o.Float("fy", 0), o.Float("fz", 0)), 0, eye, at, o.Float("fov", 74));
    var sw = Stopwatch.StartNew(); var img = rd.Render(shot);
    if (Path.GetDirectoryName(file) is { Length: > 0 } d) Directory.CreateDirectory(d);
    File.WriteAllBytes(file, img.ToPng());
    return new { name = s.Name, design = s.Recipe.Design, parts = s.Parts, file, triangles = s.Mesh.TriangleCount, seconds = MathF.Round((float)sw.Elapsed.TotalSeconds, 1) };
}

static object Lineup(Options o)
{
    string dir = o.Text("out") ?? "out"; ulong seed = o.Seed(); int w = o.Int("width", 900), h = o.Int("height", 560), samples = o.Int("samples", 48), tex = o.Int("tex", 1024);
    Directory.CreateDirectory(dir);
    var look = o.Enum("look", Look.Studio); string? only = o.Text("family");
    var classes = Enum.GetValues<ShipClass>(); const int cols = 3; int sh = h / 2;
    var recipes = only is null
        ? Family.All.SelectMany(f => classes.Select(c => new ShipRecipe(f.Key, c, seed))).ToList()
        : classes.SelectMany(c => Family.Find(only).Designs(c) is { Count: > 0 } d ? d.Select(k => new ShipRecipe(only, c, seed, k)) : [new ShipRecipe(only, c, seed)]).ToList();
    int rows = (recipes.Count + cols - 1) / cols; string tag = only is null ? "" : only + "-";
    var beauty = new Image(w * cols, h * rows); var sil = new Image(w * cols, sh * rows);
    var ships = new List<object>();
    for (int i = 0; i < recipes.Count; i++)
        {
            int r = i / cols, c = i % cols; var s = Family.Build(recipes[i]); var rd = new Renderer(s, tex);
            beauty.Paste(rd.Render(new(w, h, Samples: samples, Look: look)), c * w, r * h);
            sil.Paste(rd.Render(new(w, sh, 90, 0, 8, Look.Silhouette, true)), c * w, r * sh);
            var (lo, hi) = s.Bounds();
            ships.Add(new { name = s.Name, family = s.Recipe.Family, shipClass = s.Recipe.Class.ToString().ToLowerInvariant(), design = recipes[i].Design, length = MathF.Round(hi.Z - lo.Z, 1), triangles = s.Mesh.TriangleCount });
        }
    string a = Path.Combine(dir, $"lineup-{tag}{seed}.png"), b = Path.Combine(dir, $"silhouettes-{tag}{seed}.png");
    File.WriteAllBytes(a, beauty.ToPng()); File.WriteAllBytes(b, sil.ToPng());
    return new { lineup = a, silhouettes = b, ships };
}

/// Many seeds of one class, in black. If two look the same here, they are the same ship in different paint.
static object SurveySeeds(Options o)
{
    string family = o.Text("family") ?? throw new ArgumentException("--family is required"); var cls = o.Enum("class", ShipClass.Warship); ulong first = o.Seed(); int count = Math.Clamp(o.Int("count", 24), 2, 200), cols = o.Int("cols", 4); string? design = o.Text("design"), parts = o.Text("parts");
    var all = Enumerable.Range(0, count).AsParallel().AsOrdered().Select(i => Survey.Trace(Family.Build(new(family, cls, first + (ulong)i, design, parts)))).ToList();
    bool lit = o.Has("look"); var look = o.Enum("look", Look.Silhouette); int w = lit ? o.Int("width", 640) : Survey.W, h = lit ? o.Int("height", 380) : Survey.SideH + Survey.TopH, samples = o.Int("samples", 6), tex = o.Int("tex", 256); float yaw = o.Float("yaw", 38), pitch = o.Float("pitch", 18); var sheet = new Image(cols * w, (count + cols - 1) / cols * h);
    for (int i = 0; i < count; i++) { if (lit) { sheet.Paste(new Renderer(all[i].Ship, tex).Render(new(w, h, yaw, pitch, samples, look)), i % cols * w, i / cols * h); continue; } sheet.Paste(all[i].Side, i % cols * w, i / cols * h); sheet.Paste(all[i].Top, i % cols * w, i / cols * h + Survey.SideH); }
    string file = o.Text("out") ?? Path.Combine("out", $"survey-{family}-{cls.ToString().ToLowerInvariant()}-{first}.png"); if (Path.GetDirectoryName(file) is { Length: > 0 } d) Directory.CreateDirectory(d);
    File.WriteAllBytes(file, sheet.ToPng());
    var pairs = (from i in Enumerable.Range(0, count) from j in Enumerable.Range(0, i) select (a: first + (ulong)j, b: first + (ulong)i, like: Survey.Likeness(all[i], all[j]))).OrderByDescending(p => p.like).ToList();
    return new { file, averageLikeness = MathF.Round(pairs.Average(p => p.like), 3), lookAlikes = pairs.Count(p => p.like > .85f), pairs = pairs.Count, closest = pairs.Take(5).Select(p => new { seeds = new[] { p.a, p.b }, likeness = MathF.Round(p.like, 3) }), ships = all.Select(q => new { seed = q.Ship.Recipe.Seed, design = q.Ship.Recipe.Design, parts = q.Ship.Parts, interior = q.Ship.SupportsInterior, triangles = q.Ship.Mesh.TriangleCount }) };
}

static object Check(Options o)
{
    var recipes = o.Has("family") ? [new ShipRecipe(o.Text("family")!, o.Enum("class", ShipClass.Freighter), o.Seed(), o.Text("design"), o.Text("parts")) { WithDropship = o.Flag("dropship"), WithPods = o.Flag("pods") }]
        : Family.All.SelectMany(f => Enum.GetValues<ShipClass>().SelectMany(c => f.Designs(c) is { Count: > 0 } d ? d.Select(k => new ShipRecipe(f.Key, c, o.Seed(), k)) : [new ShipRecipe(f.Key, c, o.Seed())])).ToList();
    bool inside = o.Flag("interior");
    var rows = recipes.Select(r =>
    {
        var s = Family.Build(r); if (inside && s.SupportsInterior) s.BuildInterior(); var walk = s.Interior is { IsVehicle: false } im ? new Walker(im).Report() : null; var (lo, hi) = s.Bounds(); float back = new Renderer(s, 64).BackfaceRatio();
        var big = s.Interior is { Named: true, IsVehicle: false } n ? new Walker(n, n.Body).Report() : null; var dock = DockCheck.Run(s);
        bool finite = s.SubMeshes.All(m => m.Vertices.All(v => float.IsFinite(v.Position.LengthSquared()) && float.IsFinite(v.Normal.LengthSquared())));
        return new CheckRow(s.Name, r.Family, r.Class.ToString().ToLowerInvariant(), s.Mesh.TriangleCount, MathF.Round(back, 4), finite, back < .01f && finite && walk?.Ok != false && big?.Ok != false && dock?.Ok != false, walk, big, dock);
    }).ToList();
    return new CheckReport(rows.All(r => r.Ok), rows);
}

sealed record CheckRow(string Name, string Family, string Class, int Triangles, float BackfaceRatio, bool Finite, bool Ok, WalkReport? Walk = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] WalkReport? BulkyWalk = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DockReport? Dock = null);
sealed record CheckReport(bool Ok, List<CheckRow> Ships);

sealed class Options
{
    private readonly Dictionary<string, string> _v = []; private readonly HashSet<string> _used = [];
    public Options(string[] a)
    {
        for (int i = 0; i < a.Length; i++)
        {
            if (!a[i].StartsWith("--")) throw new ArgumentException($"Unexpected argument '{a[i]}'.");
            bool hasValue = i + 1 < a.Length && !a[i + 1].StartsWith("--");
            _v[a[i][2..]] = hasValue ? a[++i] : "true";
        }
    }
    public bool Has(string k) { _used.Add(k); return _v.ContainsKey(k); }
    public string? Text(string k) => Has(k) ? _v[k] : null;
    public bool Flag(string k) => Text(k) is "true";
    public int Int(string k, int d) => Text(k) is { } t ? int.Parse(t) : d;
    public float Float(string k, float d) => Text(k) is { } t ? float.Parse(t) : d;
    public Vector3 Vector(string k) { var p = (Text(k) ?? throw new ArgumentException($"--{k} x,y,z is required")).Split(','); return p.Length == 3 ? new(float.Parse(p[0]), float.Parse(p[1]), float.Parse(p[2])) : throw new ArgumentException($"--{k} must be x,y,z"); }
    public ulong Seed() => Text("seed") is { } t ? ulong.Parse(t) : 1;
    public T Enum<T>(string k, T d) where T : struct, System.Enum =>
        Text(k) is not { } t ? d : System.Enum.TryParse<T>(t, true, out var v) && System.Enum.IsDefined(v) ? v : throw new ArgumentException($"--{k} must be one of: {string.Join(", ", System.Enum.GetNames<T>()).ToLowerInvariant()}");
    public void EnsureAllUsed() { var x = _v.Keys.Except(_used).ToList(); if (x.Count > 0) Console.Error.WriteLine("warning: ignored option(s): " + string.Join(", ", x.Select(k => "--" + k))); }
}
