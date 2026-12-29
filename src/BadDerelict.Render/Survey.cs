using BadDerelict.Core;

namespace BadDerelict.Render;

/// <summary>
/// Compares ships by outline alone, seen from the side and from above. Paint and panelling fool the eye
/// into seeing variety; a black shape does not.
/// </summary>
public static class Survey
{
    public const int W = 320, SideH = 130, TopH = 130;

    public sealed record Outline(ShipModel Ship, Image Side, Image Top, bool[] Mask);

    public static Outline Trace(ShipModel s)
    {
        var rd = new Renderer(s, 16);
        var side = rd.Render(new(W, SideH, 90, 0, 1, Look.Silhouette, true)); var top = Turn(rd.Render(new(TopH, W, 0, 89.9f, 1, Look.Silhouette, true)));
        return new(s, side, top, [.. Mask(side), .. Mask(top)]);
    }

    /// <summary>1 = same outline, 0 = nothing in common. Every ship is scaled to fill the frame, so size alone never counts as a difference.</summary>
    public static float Likeness(Outline a, Outline b)
    {
        // Average the views instead of pooling pixels, or the bulkier view would decide alone
        float Part(int from, int to) { int both = 0, any = 0; for (int i = from; i < to; i++) { if (a.Mask[i] && b.Mask[i]) both++; if (a.Mask[i] || b.Mask[i]) any++; } return any == 0 ? 1 : (float)both / any; }
        int cut = W * SideH; return (Part(0, cut) + Part(cut, a.Mask.Length)) / 2;
    }

    private static Image Turn(Image m)
    {
        var t = new Image(m.H, m.W); for (int y = 0; y < m.H; y++) for (int x = 0; x < m.W; x++) for (int c = 0; c < 3; c++) t.Rgb[(x * t.W + y) * 3 + c] = m.Rgb[(y * m.W + x) * 3 + c];
        return t;
    }

    private static IEnumerable<bool> Mask(Image m) => Enumerable.Range(0, m.W * m.H).Select(i => m.Rgb[i * 3] < 110);
}
