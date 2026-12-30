using System.Globalization;
using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Interiors;
using BadDerelict.Core.Materials;

namespace BadDerelict.Core.Families;

public abstract partial class Family
{
    /// <summary>The design every yard offers twice, unarmed as a freighter and armed as a warship: a home for a small crew, with a hangar.</summary>
    protected const string Mothership = "mothership";

    /// <summary>
    /// What all motherships share: the menu of parts, the size of the craft, levels of detail and the rooms from <see cref="Planner.Mothership"/>.
    /// A yard derives from this and draws its own outside in <see cref="Shape"/>. What it draws has to
    /// enclose the rooms (tested), have side walls where windows go, and leave the way out of the hangar free (tested by <see cref="DockCheck"/>).
    /// </summary>
    private protected abstract partial class MothershipYard
    {
        protected const float Low = MothershipPlan.Low;
        protected readonly Rng rng; protected readonly ShipModel ship; protected readonly MeshBuilder b;
        private readonly Dictionary<string, string> _pins;

        protected MothershipYard(ShipRecipe recipe, Palette paint, string[] names, float texScale)
        {
            rng = new Rng(recipe.Seed).Fork(recipe.Family + Mothership + (recipe.Class == ShipClass.Warship ? "war" : "")); _pins = ShipRecipe.ParseParts(recipe.Parts);
            ship = new ShipModel(recipe, rng.Fork("name").Pick(names), paint, texScale); b = ship.Mesh; b.MinSize = recipe.Detail switch { 0 => 0, 1 => 1.1f, 2 => 2.6f, _ => 4 };
        }

        protected int Detail => ship.Recipe.Detail;
        protected bool Fine => Detail == 0;
        /// <summary>Hull number, 10 to 99.</summary>
        protected ulong Number => ship.Recipe.Seed % 90 + 10;

        public ShipModel Build() { Shape(); ship.BuildInterior(); return ship; } // without its rooms this ship would have neither windows nor a hangar

        /// <summary>Draws the ship: Choose every part, then Plan, then the hull, then Rooms.</summary>
        protected abstract void Shape();

        protected string Choose(string slot, params string[] options)
        {
            string pick = rng.Fork("choose " + slot).Pick(options);
            if (_pins.Remove(slot, out var pin)) pick = options.Contains(pin) ? pin : throw new ArgumentException($"'{pin}' is not a {slot} that fits here. Available: {string.Join(", ", options)}");
            ship.Parts[slot] = pick; return pick;
        }

        /// <summary>Settles the sizes that hull and rooms share. Call after the last <see cref="Choose"/>: whatever is still pinned then is an error.</summary>
        /// <param name="gate">bow, port or starboard.</param>
        protected MothershipPlan Plan(Rng r, string gate, float tube)
        {
            string slots = string.Join(", ", ship.Parts.Keys);
            var p = new MothershipPlan(CraftSize(), gate switch { "bow" => V(0, 0, 1), "port" => V(1, 0, 0), _ => V(-1, 0, 0) }, r.Chance(.5f) ? 1 : -1, r.Range(6.2f, 7.4f), r.Range(10.5f, 13), tube);
            if (_pins.Count > 0) throw new ArgumentException($"Unknown part slot '{_pins.Keys.First()}'. Available: {slots}, craft");
            return p;
        }

        /// <summary>Room for the visiting craft: width, height, length. Written as length x width x height in metres.</summary>
        private Vector3 CraftSize()
        {
            var d = MothershipPlan.DefaultCraft; if (!_pins.Remove("craft", out var t)) return d;
            var p = t.Split('x').Select(q => float.TryParse(q, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0).ToArray();
            if (p.Length != 3 || p[0] is < 5 or > 18 || p[1] is < 3 or > 14 || p[2] is < 1.5f or > 4.5f) throw new ArgumentException("craft is length x width x height in metres, such as craft=13x9.4x4.4. Limits: 5-18, 3-14, 1.5-4.5");
            ship.Parts["craft"] = t; return V(p[1], p[2], p[0]);
        }

        /// <summary>Puts the rooms in. The house has to enclose the two lower decks, the tower the bridge deck.</summary>
        /// <param name="skin">Where the hangar's doors go, along the gate's direction.</param>
        protected void Rooms(MothershipPlan p, Hull house, Hull tower, float skin, Vector3 lamp) => ship.InteriorPlan = () =>
        {
            var m = new Planner(ship, new Rng(ship.Recipe.Seed).Fork("plan"), [house, tower], .8f, .75f).Mothership(p, house, tower, skin); m.LampColor = lamp; return m;
        };

        /// <summary>A style reduced to what is still visible at this level of detail.</summary>
        protected Style Simple(Style s) => Detail switch { 0 => s, 1 => s with { Panel = 9, Bay = 0, Vent = 0, Hatch = 0, Split = 0 }, _ => s with { Panel = 999, Plate = 0, Bay = 0, Vent = 0, Hatch = 0, Split = 0, TintSpread = 0 } };

        /// <summary>Machinery on an end face, at full detail only.</summary>
        protected void Machinery(string id, Vector3 p, float w, float h, float depth, bool bow = false) { if (Fine) EndDetail(b, rng.Fork(id), p, w, h, depth, bow); }

        /// <summary>Outermost point of a flank over the height of the gate, plus a little: the doors have to clear the bulge.</summary>
        protected static float Flank(Hull h, MothershipPlan p, params float[] zs)
        {
            float x = 0; foreach (float z in zs) for (int i = 0; i <= 8; i++) x = MathF.Max(x, h.HalfWidthAt(z, Low + p.GateTall * i / 8)); return x + .1f;
        }

        /// <summary>Draws something around the hangar opening as if it faced the bow, with z = <paramref name="skin"/> where the doors are.</summary>
        protected void AtGate(MothershipPlan p, float skin, Action frame)
        {
            void Draw() { frame(); ship.Socket("hangar", V(0, Low + p.GateTall / 2, skin), Vector3.UnitZ, p.GateWide); }
            if (p.ToBow) Draw(); else b.With(Matrix4x4.CreateRotationY(MathF.Sign(p.Gate.X) * MathF.PI / 2) * Matrix4x4.CreateTranslation(0, 0, .1f + p.HangarLen / 2), Draw);
        }
    }
}
