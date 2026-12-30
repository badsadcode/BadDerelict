using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

public abstract partial class Family
{
    /// <summary>
    /// Weapons for the armed motherships. Each one is drawn in its own frame, simplifies itself with the level of detail and leaves a socket:
    /// <c>turret</c>, <c>point_defence</c> or <c>weapon</c>. Whoever places them keeps them out of the way out and away from the windows.
    /// </summary>
    private protected abstract partial class MothershipYard
    {
        /// <summary>Turret on a round footing. Stands on y = 0 and aims along +Z.</summary>
        protected void Turret(float size, int barrels, Surf skin, float elevation = .1f, string kind = "turret")
        {
            float s = size; b.Cylinder(Surf.Dark, V(0, -s * .4f, 0), V(0, .04f, 0), s * .74f, 20);
            if (Fine) ShipParts.Turret(b, s, barrels, skin, elevation);
            else { b.Beam(skin, V(0, s * .36f, -s * .48f), V(0, s * .36f, s * .5f), s * .86f, s * .42f, 0); if (Detail == 1) b.Beam(Surf.Metal, V(0, s * .4f, s * .45f), V(0, s * (.4f + elevation), s * 1.75f), s * .24f * barrels, s * .12f, 0); }
            ship.Socket(kind, V(0, s * .4f, 0), Vector3.UnitZ, s);
        }
        /// <summary>The same, standing at a point and turned: 0 aims at the bow, pi at the stern.</summary>
        protected void TurretAt(Vector3 p, float yaw, float size, int barrels, Surf skin, float elevation = .1f, string kind = "turret") => b.With(Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(p), () => Turret(size, barrels, skin, elevation, kind));
        /// <summary>Guns on the outside of a hull, on both sides, standing off the skin and aiming ahead.</summary>
        protected void Battery(Hulls.Hull h, int band, float s, float size, int barrels, Surf skin, IEnumerable<float> zs, string kind = "turret") { foreach (float z in zs) b.Both(() => b.With(h.FrameAt(band, s, z, .15f), () => Turret(size, barrels, skin, .12f, kind))); }

        /// <summary>A long barrel along +Z with its breech at the origin.</summary>
        protected void Cannon(float r, float len, Surf sleeve)
        {
            b.Cylinder(Surf.Dark, V(0, 0, -r), V(0, 0, len * .32f), r * 1.5f, 18); b.Cylinder(sleeve, V(0, 0, len * .07f), V(0, 0, len * .25f), r * 1.8f, 18);
            b.Cylinder(Surf.Metal, V(0, 0, len * .3f), V(0, 0, len * .93f), r, 16); foreach (float t in new[] { .45f, .62f }) b.Cylinder(Surf.Dark, V(0, 0, len * t), V(0, 0, len * (t + .035f)), r * 1.25f, 16);
            b.Cylinder(Surf.Dark, V(0, 0, len * .89f), V(0, 0, len), r * 1.35f, 16); b.Cylinder(Surf.Mech, V(0, 0, len - .05f), V(0, 0, len + .03f), r * .62f, 12);
            ship.Socket("weapon", V(0, 0, len), Vector3.UnitZ, r);
        }

        /// <summary>Launch tubes standing in a deck: a frame at y = 0 with rows of lids along Z.</summary>
        protected void Cells(int across, int along, float pitch, Surf lid)
        {
            float w = across * pitch, l = along * pitch; b.Beam(Surf.Dark, V(0, 0, -l / 2 - .3f), V(0, 0, l / 2 + .3f), w + .6f, .9f, .1f); var c = rng.Fork("lids");
            if (Detail < 2) for (int i = 0; i < across; i++) for (int j = 0; j < along; j++) { b.Tint = c.Range(.8f, 1.15f); b.Beam(c.Chance(.2f) ? Surf.Metal : lid, V((i + .5f) * pitch - w / 2, .5f, (j + .1f) * pitch - l / 2), V((i + .5f) * pitch - w / 2, .5f, (j + .9f) * pitch - l / 2), pitch * .8f, .34f, .1f); b.Tint = 1; }
            ship.Socket("weapon", V(0, .7f, 0), Vector3.UnitY, w / 2);
        }
    }
}
