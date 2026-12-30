using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;

namespace BadDerelict.Core.Families;

public abstract partial class Family
{
    /// <summary>One ship under construction that the seed puts together from a menu of parts, at several levels of detail.</summary>
    private protected abstract class PartsYard
    {
        protected readonly Rng rng; protected readonly ShipModel ship; protected readonly MeshBuilder b;
        /// <summary>Parts asked for by the recipe and not used yet.</summary>
        protected readonly Dictionary<string, string> Pins;

        /// <param name="stream">Names the random stream, so that kinds of ships do not influence each other.</param>
        /// <param name="sizes">Smallest solid worth drawing at each level of detail. See <see cref="MeshBuilder.MinSize"/>.</param>
        protected PartsYard(ShipRecipe recipe, string stream, Palette paint, string[] names, float texScale, float[] sizes)
        {
            rng = new Rng(recipe.Seed).Fork(recipe.Family + stream); Pins = ShipRecipe.ParseParts(recipe.Parts);
            ship = new ShipModel(recipe, rng.Fork("name").Pick(names), paint, texScale); b = ship.Mesh; b.MinSize = sizes[recipe.Detail];
        }

        protected int Detail => ship.Recipe.Detail;
        protected bool Fine => Detail == 0;
        /// <summary>Hull number, 10 to 99.</summary>
        protected ulong Number => ship.Recipe.Seed % 90 + 10;

        protected string Choose(string slot, params string[] options)
        {
            string pick = rng.Fork("choose " + slot).Pick(options);
            if (Pins.Remove(slot, out var pin)) pick = options.Contains(pin) ? pin : throw new ArgumentException($"'{pin}' is not a {slot} that fits here. Available: {string.Join(", ", options)}");
            ship.Parts[slot] = pick; return pick;
        }
    }
}
