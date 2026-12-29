using System.Diagnostics;
using System.Text.Json;
using BadDerelict.Core;
using BadDerelict.Core.Export;
using BadDerelict.Core.Families;
using BadDerelict.Render;

const string Help = """
BadDerelict - procedural spaceship generator

  badderelict list                              families and classes
  badderelict generate --family F --class C     writes <name>.glb and <name>.json
  badderelict render   --family F --class C     writes a PNG
  badderelict lineup                            every family x class on one sheet, plus silhouettes
                     --family F                 instead: every design of one family
  badderelict check                             geometry sanity for one ship, or all without --family

Common options
  --seed N          default 1; same seed, same ship
  --design KEY      pick a layout ('list' shows them); otherwise the seed chooses
  --out PATH        output directory (generate, lineup) or file (render); default out/
  --tex N           texture size, default 1024
Render options
  --look studio|space|silhouette|facing     facing paints inside-out faces red
  --yaw 38 --pitch 18 --zoom 1 --width 1600 --height 900 --samples 48 --ortho

Results are printed to stdout as JSON; errors go to stderr with exit code 1.
""";

if (args.Length == 0 || args[0] is "help" or "--help" or "-h") { Console.WriteLine(Help); return 0; }
try
{
    var o = new Options(args[1..]);
    object result = args[0] switch
    {
        "list" => new { families = Family.All.Select(f => new { key = f.Key, name = f.Name, designs = Enum.GetValues<ShipClass>().ToDictionary(c => c.ToString().ToLowerInvariant(), f.Designs) }), classes = Enum.GetNames<ShipClass>().Select(c => c.ToLowerInvariant()) },
        "generate" => Generate(o),
        "render" => RenderOne(o),
        "lineup" => Lineup(o),
        "check" => Check(o),
        _ => throw new ArgumentException($"Unknown command '{args[0]}'. Run 'badderelict help'."),
    };
    o.EnsureAllUsed();
    Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    return result is CheckReport { Ok: false } ? 1 : 0;
}
catch (Exception e) when (e is ArgumentException or FormatException or IOException) { Console.Error.WriteLine("error: " + e.Message); return 1; }

static ShipModel Ship(Options o) => Family.Build(new(o.Text("family") ?? throw new ArgumentException("--family is required"), o.Enum("class", ShipClass.Freighter), o.Seed(), o.Text("design")));

static string Slug(ShipModel s) => $"{s.Recipe.Family}-{s.Recipe.Class.ToString().ToLowerInvariant()}-{(s.Recipe.Design is { } d ? d + "-" : "")}{s.Recipe.Seed}";

static object Generate(Options o)
{
    var s = Ship(o); var dir = o.Text("out") ?? "out"; int tex = o.Int("tex", 1024);
    Directory.CreateDirectory(dir);
    string glb = Path.Combine(dir, Slug(s) + ".glb"), json = Path.Combine(dir, Slug(s) + ".json");
    File.WriteAllBytes(glb, GlbExporter.Write(s, tex)); File.WriteAllText(json, GlbExporter.Sidecar(s));
    var (lo, hi) = s.Bounds();
    return new { name = s.Name, glb, json, triangles = s.Mesh.TriangleCount, length = MathF.Round(hi.Z - lo.Z, 1), decks = s.Decks.Count, windows = s.Openings.Count, sockets = s.Sockets.Count };
}

static object RenderOne(Options o)
{
    var s = Ship(o); var look = o.Enum("look", Look.Studio);
    string file = o.Text("out") ?? Path.Combine("out", Slug(s) + ".png");
    var shot = new Shot(o.Int("width", 1600), o.Int("height", 900), o.Float("yaw", 38), o.Float("pitch", 18), o.Int("samples", look is Look.Studio or Look.Space ? 48 : 8), look, o.Flag("ortho"), o.Float("zoom", 1),
        new(o.Float("fx", 0), o.Float("fy", 0), o.Float("fz", 0)));
    var sw = Stopwatch.StartNew(); var img = new Renderer(s, o.Int("tex", 1024)).Render(shot);
    if (Path.GetDirectoryName(file) is { Length: > 0 } d) Directory.CreateDirectory(d);
    File.WriteAllBytes(file, img.ToPng());
    return new { name = s.Name, file, triangles = s.Mesh.TriangleCount, seconds = MathF.Round((float)sw.Elapsed.TotalSeconds, 1) };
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

static object Check(Options o)
{
    var recipes = o.Has("family") ? [new ShipRecipe(o.Text("family")!, o.Enum("class", ShipClass.Freighter), o.Seed(), o.Text("design"))]
        : Family.All.SelectMany(f => Enum.GetValues<ShipClass>().SelectMany(c => f.Designs(c) is { Count: > 0 } d ? d.Select(k => new ShipRecipe(f.Key, c, o.Seed(), k)) : [new ShipRecipe(f.Key, c, o.Seed())])).ToList();
    var rows = recipes.Select(r =>
    {
        var s = Family.Build(r); var (lo, hi) = s.Bounds(); float back = new Renderer(s, 64).BackfaceRatio();
        bool finite = s.SubMeshes.All(m => m.Vertices.All(v => float.IsFinite(v.Position.LengthSquared()) && float.IsFinite(v.Normal.LengthSquared())));
        return new CheckRow(s.Name, r.Family, r.Class.ToString().ToLowerInvariant(), s.Mesh.TriangleCount, MathF.Round(back, 4), finite, back < .01f && finite);
    }).ToList();
    return new CheckReport(rows.All(r => r.Ok), rows);
}

sealed record CheckRow(string Name, string Family, string Class, int Triangles, float BackfaceRatio, bool Finite, bool Ok);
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
    public ulong Seed() => Text("seed") is { } t ? ulong.Parse(t) : 1;
    public T Enum<T>(string k, T d) where T : struct, System.Enum =>
        Text(k) is not { } t ? d : System.Enum.TryParse<T>(t, true, out var v) && System.Enum.IsDefined(v) ? v : throw new ArgumentException($"--{k} must be one of: {string.Join(", ", System.Enum.GetNames<T>()).ToLowerInvariant()}");
    public void EnsureAllUsed() { var x = _v.Keys.Except(_used).ToList(); if (x.Count > 0) Console.Error.WriteLine("warning: ignored option(s): " + string.Join(", ", x.Select(k => "--" + k))); }
}
