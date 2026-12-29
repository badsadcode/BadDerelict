using System.Globalization;
using System.Text;

namespace BadDerelict.Core.Export;

/// <summary>Top-down plans of every level as one SVG, bow to the right. Good for humans, diffable for everyone else.</summary>
public static class DeckPlan
{
    public static string Svg(ShipModel ship)
    {
        var m = ship.Interior ?? throw new ArgumentException("Build the interior first."); const float k = 9;
        static string N(float v) => v.ToString("0.#", CultureInfo.InvariantCulture);
        var floors = m.Rooms.Where(r => !(r.Kind is "stairs" or "lift")).Select(r => MathF.Round(r.Floor, 1)).Distinct().OrderDescending().ToList();
        float z0 = m.Rooms.Min(r => r.Box.Min.Z) - 3, z1 = m.Rooms.Max(r => r.Box.Max.Z) + 3, x0 = m.Rooms.Min(r => r.Box.Min.X) - 3, x1 = m.Rooms.Max(r => r.Box.Max.X) + 3, h = (x1 - x0) * k + 26, w = (z1 - z0) * k;
        var s = new StringBuilder($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {N(w)} {N(h * floors.Count + 30)}\" font-family=\"sans-serif\" font-size=\"10\"><rect width=\"100%\" height=\"100%\" fill=\"#14181d\"/><text x=\"12\" y=\"20\" font-size=\"15\" fill=\"#e8e4d8\">{ship.Name}, seed {ship.Recipe.Seed}</text>");
        for (int i = 0; i < floors.Count; i++)
        {
            float y = floors[i], oy = 30 + i * h; float X(float z) => (z - z0) * k; float Y(float x) => oy + 20 + (x - x0) * k;
            string Rect(Interiors.Box b, string style) => $"<rect x=\"{N(X(b.Min.Z))}\" y=\"{N(Y(b.Min.X))}\" width=\"{N(b.Size.Z * k)}\" height=\"{N(b.Size.X * k)}\" {style}/>";
            s.Append($"<text x=\"12\" y=\"{N(oy + 12)}\" fill=\"#8fa3b5\">Floor at {N(y)} m</text>");
            var here = m.Rooms.Where(r => MathF.Abs(r.Floor - y) < .2f || m.Doors.Any(d => (d.A == r.Id || d.B == r.Id) && MathF.Abs(d.Position.Y - y) < .2f)).ToList();
            foreach (var r in here) s.Append(Rect(r.Box, $"fill=\"{Colour(r)}\" stroke=\"#c9d2da\" stroke-width=\"1\""));
            foreach (var r in here) foreach (var f in r.Furniture.Where(f => f.Min.Y < y + 1 && f.Max.Y > y + .1f)) s.Append(Rect(f, "fill=\"#0b0e12\" fill-opacity=\".5\""));
            foreach (var win in m.Windows.Where(q => here.Any(r => r.Id == q.Room))) s.Append(Rect(win.Tunnel, "fill=\"#7fd4ff\" fill-opacity=\".7\""));
            foreach (var d in m.Doors.Where(d => MathF.Abs(d.Position.Y - y) < .2f)) { bool alongX = MathF.Abs(d.Normal.X) > .5f; float a = d.Width * k, t = 4; s.Append($"<rect x=\"{N(X(d.Position.Z) - (alongX ? a : t) / 2)}\" y=\"{N(Y(d.Position.X) - (alongX ? t : a) / 2)}\" width=\"{N(alongX ? a : t)}\" height=\"{N(alongX ? t : a)}\" fill=\"#ffb454\"/>"); }
            foreach (var r in here) { bool turn = r.Box.Size.Z * k < r.Kind.Length * 5.5f; float cx = X(r.Box.Centre.Z), cy = Y(r.Box.Centre.X); s.Append($"<text x=\"{N(cx)}\" y=\"{N(cy + 3)}\" text-anchor=\"middle\" fill=\"#fff\"{(turn ? $" transform=\"rotate(-90 {N(cx)} {N(cy)})\"" : "")}>{(r.Area < 5 ? "" : r.Kind)}</text>"); }
        }
        return s.Append("</svg>").ToString();
    }

    private static string Colour(Interiors.Room r) => r.Kind switch
    {
        "corridor" or "lobby" or "cargo passage" => "#39424c", "stairs" or "lift" => "#59636e", "bridge" or "briefing" or "server room" => "#2f5f86",
        "crew cabin" or "officer cabin" or "captain" => "#5c5088", "mess hall" or "galley" or "lounge" or "observation" or "gym" or "washroom" => "#3d7362", "med bay" => "#8a4a57",
        "cargo hold" or "loading bay" or "storage" or "cargo office" => "#776038", _ => "#7c4f33",
    };
}
