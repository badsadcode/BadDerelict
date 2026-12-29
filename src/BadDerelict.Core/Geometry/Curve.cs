namespace BadDerelict.Core.Geometry;

/// <summary>Keyframed scalar over ship length. Linear keys give hard facets, smooth keys give flowing shapes.</summary>
public sealed class Curve(bool smooth, params (float t, float v)[] keys)
{
    public IEnumerable<float> Times => keys.Select(k => k.t);

    public float At(float t)
    {
        if (t <= keys[0].t) return keys[0].v;
        for (int i = 0; i + 1 < keys.Length; i++)
        {
            var (a, b) = (keys[i], keys[i + 1]);
            if (t > b.t) continue;
            float u = (t - a.t) / (b.t - a.t);
            if (!smooth) return a.v + (b.v - a.v) * u;
            // Monotone-ish cubic: slopes vanish at local extremes so shapes never overshoot.
            float m0 = Slope(i), m1 = Slope(i + 1), h = b.t - a.t, u2 = u * u, u3 = u2 * u;
            return (2 * u3 - 3 * u2 + 1) * a.v + (u3 - 2 * u2 + u) * h * m0 + (-2 * u3 + 3 * u2) * b.v + (u3 - u2) * h * m1;
        }
        return keys[^1].v;
    }

    private float Slope(int i)
    {
        float D(int j) => (keys[j + 1].v - keys[j].v) / (keys[j + 1].t - keys[j].t);
        if (i == 0) return D(0);
        if (i == keys.Length - 1) return D(i - 1);
        float a = D(i - 1), b = D(i);
        return a * b <= 0 ? 0 : 2 * a * b / (a + b);
    }
}
