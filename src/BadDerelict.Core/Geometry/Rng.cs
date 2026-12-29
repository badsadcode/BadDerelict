namespace BadDerelict.Core.Geometry;

/// <summary>
/// Small deterministic RNG. We own the algorithm so a seed yields the same ship on every
/// platform and .NET version. Use <see cref="Fork"/> to give each subsystem its own stream:
/// adding a random call in one place then doesn't reshuffle the rest of the ship.
/// </summary>
public sealed class Rng
{
    private readonly ulong _seed;
    private ulong _state;

    public Rng(ulong seed) => _seed = _state = seed;

    public ulong NextU64()
    {
        // splitmix64
        ulong z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    public float Next() => (NextU64() >> 40) * (1f / (1 << 24));
    public float Range(float a, float b) => a + (b - a) * Next();
    /// <summary>Inclusive on both ends.</summary>
    public int Int(int a, int b) => a + (int)(NextU64() % (ulong)(b - a + 1));
    public bool Chance(float p) => Next() < p;
    public T Pick<T>(params T[] items) => items[Int(0, items.Length - 1)];

    /// <summary>Independent stream derived from the seed and a stable name.</summary>
    public Rng Fork(string name)
    {
        ulong h = 14695981039346656037UL;
        foreach (char c in name) h = (h ^ c) * 1099511628211UL;
        return new Rng(new Rng(_seed ^ h).NextU64());
    }
}
