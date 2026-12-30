using BadDerelict.Core;

namespace BadDerelict.App;

/// <summary>
/// What to show at the start. Same names as the command line tool: --family, --class, --design, --seed, --parts.
/// --dropship parks one in a mothership's hangar, --pods gives her escape pods; --gate, --ramp and --launch open, lower and launch.
/// On vehicles --doors opens the doors, and --steer and --bounce (-1 to 1) move the running gear; --walk seat sits down at the wheel.
/// --walk starts inside, or in a kind of room: --walk bridge. --shot file.png saves the first good picture and quits, so that
/// scripts and AIs can see what the window shows.
/// </summary>
public sealed record StartOptions(ShipRecipe Recipe, bool Walk, string? Room, string? Shot, bool Gate, bool Ramp, bool Launch, bool Doors, Core.Vehicles.Drive Drive)
{
    public static StartOptions Parse(string[] args)
    {
        var v = new Dictionary<string, string>();
        for (int i = 0; i < args.Length; i++) if (args[i].StartsWith("--")) v[args[i][2..]] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "";
        string? Text(string k) => v.TryGetValue(k, out var t) && t != "" ? t : null;
        float Number(string k) => float.TryParse(Text(k), System.Globalization.CultureInfo.InvariantCulture, out float n) ? Math.Clamp(n, -1, 1) : 0;
        bool asked = Text("family") != null;
        var cls = Enum.TryParse<ShipClass>(Text("class"), true, out var c) ? c : ShipClass.Freighter; ulong seed = ulong.TryParse(Text("seed"), out var s) ? s : 8;
        return new(new(Text("family") ?? "grubb", cls, seed, asked ? Text("design") : "mothership", Text("parts")) { WithDropship = v.ContainsKey("dropship"), WithPods = v.ContainsKey("pods") }, v.ContainsKey("walk"), Text("walk"), Text("shot"), v.ContainsKey("gate"), v.ContainsKey("ramp"), v.ContainsKey("launch"), v.ContainsKey("doors"), new(Number("steer"), Number("bounce"), 0));
    }
}
