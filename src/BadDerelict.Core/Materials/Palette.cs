using System.Numerics;
using BadDerelict.Core.Geometry;

namespace BadDerelict.Core.Materials;

public enum TexSet { None, Plating, Machinery, BareMetal, Shell }

/// <summary>PBR material in linear colour. Emissive may exceed 1 and is exported via KHR_materials_emissive_strength.</summary>
public sealed record Material(Vector3 Color, float Metallic, float Roughness, TexSet Tex = TexSet.None, Vector3 Emissive = default);

/// <summary>Maps surface roles to materials. Swapping the palette re-themes a ship without touching geometry.</summary>
public sealed class Palette
{
    private readonly Dictionary<Surf, Material> _m;

    public Palette(Material hull, Material accent, Material dark, Vector3 glow, Vector3 window, float glowPower = 9)
    {
        _m = new()
        {
            [Surf.Hull] = hull, [Surf.Accent] = accent, [Surf.Dark] = dark,
            [Surf.Metal] = new(new(.42f, .41f, .40f), .9f, .42f, TexSet.BareMetal),
            [Surf.Mech] = new(new(.16f, .16f, .17f), .7f, .5f, TexSet.Machinery),
            [Surf.Glass] = new(new(.012f, .018f, .025f), .0f, .06f),
            [Surf.Window] = new(new(.05f, .05f, .05f), 0, .2f, Emissive: window),
            [Surf.Glow] = new(new(.02f, .02f, .02f), 0, .5f, Emissive: glow * glowPower),
            [Surf.GlowSoft] = new(new(.05f, .05f, .05f), .3f, .5f, Emissive: glow * glowPower * .11f),
            [Surf.LightRed] = new(new(.1f, 0, 0), 0, .4f, Emissive: new(9, .35f, .2f)),
            [Surf.LightGreen] = new(new(0, .1f, 0), 0, .4f, Emissive: new(.3f, 8, .9f)),
            [Surf.LightWhite] = new(new(.1f, .1f, .1f), 0, .4f, Emissive: new(8, 8, 7.5f)),
            [Surf.Decal] = new(new(.75f, .74f, .70f), 0, .6f, TexSet.Plating),
        };
    }

    public Material this[Surf s] { get => _m[s]; init => _m[s] = value; }

    /// <summary>sRGB hex to linear.</summary>
    public static Vector3 Hex(uint rgb)
    {
        static float L(uint c) { float v = (c & 255) / 255f; return v <= .04045f ? v / 12.92f : MathF.Pow((v + .055f) / 1.055f, 2.4f); }
        return new(L(rgb >> 16), L(rgb >> 8), L(rgb));
    }
}
