using System.Numerics;
using BadDerelict.Core.Geometry;
using BadDerelict.Core.Hulls;
using BadDerelict.Core.Materials;
using BadDerelict.Core.Parts;

namespace BadDerelict.Core.Families;

/// <summary>
/// Halvorn warships assembled by the seed. A frame arranges the big masses, because those decide the silhouette;
/// then bow, stern, bridge, flanks, belly and deck gear are picked from what fits that frame.
/// To add variety, add an option to a menu here and a case where it is built. Look at 'badderelict survey' afterwards:
/// if ships still look alike in black, new panelling will not save them.
/// </summary>
public sealed partial class Halvorn
{
    /// <summary>What may be combined with a frame. Leaving something out is how bad combinations are rejected.</summary>
    private sealed record Frame(string Bow, string Stern, string Bridge, string Flank, string Belly, string Deck);

    private static readonly Dictionary<string, Frame> Frames = new()
    {
        ["longhull"] = new("blunt wedge spear overhang shovel split maw hammer", "cluster outriggers nacelles bar blades", "aft mid fore offset twin under", "galleries pods wings arch radiators fins none", "keel blade gondola none", "guns spinal runway silos tanks"),
        ["stacked"] = new("blunt wedge spear shovel split maw", "cluster nacelles bar blades", "aft mid fore offset twin", "pods wings fins radiators none", "keel blade none", "guns spinal silos"),
        ["bastion"] = new("blunt wedge spear shovel split maw hammer overhang", "cluster blades bar outriggers nacelles", "aft mid offset twin fore", "wings fins pods radiators none", "keel blade gondola none", "guns runway silos tanks"),
        ["outrigger"] = new("blunt wedge spear overhang maw", "cluster bar blades", "aft mid fore offset", "none", "keel blade gondola none", "guns spinal silos"),
        ["mallet"] = new("dome wedge blunt overhang maw", "outriggers cluster nacelles bar", "aft mid fore under", "arch fins radiators none", "blade none", "guns tanks silos"),
        ["fork"] = new("blunt wedge spear overhang", "cluster outriggers nacelles bar blades", "aft mid offset twin", "pods wings fins none", "keel blade gondola none", "spinal runway guns"),
        ["catamaran"] = new("blunt wedge spear shovel overhang", "cluster blades", "aft mid fore", "none", "none keel blade", "guns silos tanks"),
        ["hammerhead"] = new("blunt wedge maw dome", "bar outriggers nacelles", "fore mid under", "radiators pods arch none", "none gondola blade", "guns tanks"),
        ["cleaver"] = new("blunt wedge spear overhang shovel dome", "cluster outriggers blades nacelles", "aft mid fore", "galleries wings pods fins none", "none keel", "guns none"),
        ["anvil"] = new("blunt wedge spear split maw", "cluster bar blades nacelles", "aft mid offset twin under", "fins galleries none", "gondola keel blade none", "runway guns silos spinal"),
    };

    private static readonly string[] Christened =
    [
        "Terms and Conditions", "Measured Response", "Second Warning", "Read the Room", "Mild Inconvenience", "Per My Last Email", "No Refunds", "Gentle Reminder", "Hold My Coffee",
        "Structural Concerns", "Plan C", "Acceptable Losses", "Loud Disagreement", "Sign Here Please", "Unpaid Invoice", "Do Not Bend", "This Side Up", "Regrettable Necessity", "Wet Paint",
        "Formal Complaint", "It Was Like That", "Heavy Sigh", "Noise Complaint", "Lowest Bidder", "Some Assembly Required", "Escalation Matrix", "Firm Handshake", "Final Notice", "Return to Sender",
        "Not My Department", "Probable Cause", "Tactful Silence", "Load-Bearing Rust", "Polite Cough", "Out of Office", "Within Tolerance",
    ];

    private sealed partial class Yard
    {
        /// <summary>One cross-section of a mass: half width, top and bottom at a point along the ship.</summary>
        private readonly record struct Rib(float Z, float W, float Top, float Bot)
        {
            public float H => Top - Bot;
            public float Y(float t) => float.Lerp(Bot, Top, t);
        }

        // Half profiles as fractions of width and height. Roofs run ridge, shoulder, lip, tuck; bellies tuck, bulge, chine, keel.
        private static readonly Dictionary<string, Vector2[]> Roofs = new()
        {
            ["pitched"] = [new(.15f, 1), new(.74f, .72f), new(1, .1f), new(.82f, 0)], ["flat"] = [new(.70f, 1), new(.93f, .84f), new(1, .1f), new(.86f, 0)],
            ["ridged"] = [new(.05f, 1), new(.46f, .66f), new(1, .14f), new(.86f, 0)], ["upright"] = [new(.42f, 1), new(.86f, .86f), new(1, .08f), new(.84f, 0)],
            // For wide thin ships: a low roof over a rim tall enough for a row of windows
            ["brim"] = [new(.08f, 1), new(.52f, .84f), new(.96f, .56f), new(1, 0)],
        };
        private static readonly Dictionary<string, Vector2[]> Bellies = new()
        {
            ["boxy"] = [new(.84f, 1), new(.93f, .78f), new(.80f, .14f), new(.45f, 0)], ["vee"] = [new(.84f, 1), new(.86f, .74f), new(.42f, .18f), new(.10f, 0)],
            ["flat"] = [new(.86f, 1), new(.96f, .60f), new(.88f, .08f), new(.70f, 0)],
        };

        /// <summary>
        /// A big mass: armour roof above, armour belly below, a belt of machinery showing between them.
        /// The ribs fix its outline from the side and from above.
        /// </summary>
        private sealed class Mass
        {
            public required string Id; public required Rib[] Ribs; public string Roof = "pitched", Belly = "boxy"; public float X, Lip = .42f, Gap = .16f; public int Cuts = 3; public bool Mirrored;
            /// <summary>Coarser panelling for frames with several big masses, to stay within the triangle budget.</summary>
            public float Grain = 1;
            /// <summary>Where the bow treatment starts, so gear stays off the nose.</summary>
            public float NoseAt = float.MaxValue;
            public readonly List<Hull> Tops = [], Keels = []; public Hull? Core;
            public float Z0 => Ribs[0].Z; public float Z1 => Ribs[^1].Z; public float Deck => MathF.Min(Z1, NoseAt);
            public Rib At(float z)
            {
                int i = 0; while (i < Ribs.Length - 2 && z > Ribs[i + 1].Z) i++; var (a, b) = (Ribs[i], Ribs[i + 1]); float t = Math.Clamp((z - a.Z) / MathF.Max(.01f, b.Z - a.Z), 0, 1);
                return new(z, float.Lerp(a.W, b.W, t), float.Lerp(a.Top, b.Top, t), float.Lerp(a.Bot, b.Bot, t));
            }
            public Rib Along(float t) => At(float.Lerp(Z0, Deck, t));
            /// <summary>Roof height at sideways offset x.</summary>
            public float RoofY(float z, float x)
            {
                var r = At(z); var p = Roofs[Roof]; float u = MathF.Abs(x) / r.W, lo = r.Y(Lip + Gap / 2); if (u <= p[0].X) return r.Top;
                for (int i = 0; i < 2; i++) if (u <= p[i + 1].X) return float.Lerp(lo, r.Top, float.Lerp(p[i].Y, p[i + 1].Y, (u - p[i].X) / (p[i + 1].X - p[i].X)));
                return lo;
            }
        }

        private readonly Dictionary<string, string> _pins = ShipRecipe.ParseParts(recipe.Parts);

        /// <summary>Picks one option for a slot, or takes the one the recipe pins.</summary>
        private string Choose(string slot, string menu)
        {
            var options = menu.Split(' '); string pick = rng.Fork("choose " + slot).Pick(options);
            if (_pins.Remove(slot, out var pin)) pick = options.Contains(pin) ? pin : throw new ArgumentException($"'{pin}' is not a {slot} that fits this frame. Available: {string.Join(", ", options)}");
            ship.Parts[slot] = pick; return pick;
        }

        /// <summary>Builds the ship the seed describes.</summary>
        public ShipModel Assemble(string frame)
        {
            Start(rng.Fork("name").Pick(Christened), 28);
            var menu = Frames[frame]; var r = rng.Fork("frame"); string bow = Choose("bow", menu.Bow), stern = Choose("stern", menu.Stern), bridge = Choose("bridge", menu.Bridge), flank = Choose("flank", menu.Flank), belly = Choose("belly", menu.Belly), deck = Choose("deck", menu.Deck);
            if (_pins.Count > 0) throw new ArgumentException($"Unknown part slot '{_pins.Keys.First()}'. Available: bow, stern, bridge, flank, belly, deck");
            string roof = r.Pick("pitched", "flat", "ridged", "upright"), under = r.Pick("boxy", "vee", "flat");
            var masses = new List<Mass>(); Mass main, lead, tail; var links = new List<Action>();
            Mass Add(string id, float x, bool mirrored, int cuts, params Rib[] ribs) { var m = new Mass { Id = id, Ribs = ribs, X = x, Mirrored = mirrored, Cuts = cuts, Roof = roof, Belly = under, Lip = r.Range(.34f, .5f), Gap = r.Range(.10f, .22f), Grain = mirrored ? 1.75f : frame == "stacked" ? 1.35f : 1 }; masses.Add(m); return m; }

            switch (frame)
            {
                case "longhull":
                {
                    float l = r.Range(250, 420), w = r.Range(24, 42), h = r.Range(42, 80), b = -h * r.Range(.4f, .6f), z = -l / 2;
                    // The top line decides a lot: level, humped somewhere, stepped down, or pinched at the waist
                    main = r.Pick("level", "hump", "steps", "waist") switch
                    {
                        "hump" when r.Range(.1f, .55f) is var c => Add("hull", 0, false, r.Int(3, 5), new(z, w * .9f, b + h * .72f, b), new(z + l * c, w, b + h * .78f, b), new(z + l * (c + .06f), w, b + h * 1.2f, b), new(z + l * (c + .3f), w, b + h * 1.2f, b), new(z + l * (c + .4f), w * .92f, b + h * .74f, b), new(z + l, w * .82f, b + h * .66f, b + h * .08f)),
                        "steps" when r.Chance(.5f) => Add("hull", 0, false, 4, new(z, w * 1.1f, b + h * 1.3f, b), new(z + l * .3f, w * 1.1f, b + h * 1.3f, b), new(z + l * .33f, w, b + h * .95f, b), new(z + l * .62f, w * .95f, b + h * .95f, b), new(z + l * .65f, w * .8f, b + h * .6f, b), new(z + l, w * .7f, b + h * .55f, b + h * .06f)),
                        "waist" => Add("hull", 0, false, 5, new(z, w * 1.1f, b + h, b), new(z + l * .28f, w * 1.1f, b + h, b), new(z + l * .36f, w * .55f, b + h * .72f, b + h * .2f), new(z + l * .52f, w * .55f, b + h * .72f, b + h * .2f), new(z + l * .6f, w, b + h * .95f, b + h * .03f), new(z + l, w * .95f, b + h * .9f, b + h * .05f)),
                        _ => Add("hull", 0, false, r.Int(3, 5), new(z, w * .92f, b + h * .95f, b), new(z + l * .15f, w, b + h, b), new(z + l, w * r.Range(.7f, 1), b + h * r.Range(.75f, 1), b + h * .05f)),
                    };
                    lead = tail = main; break;
                }
                case "stacked":
                {
                    float l = r.Range(270, 390), w = r.Range(20, 30), h = r.Range(24, 36), gap = r.Range(5, 14), k = r.Range(.42f, .72f), uw = r.Range(17, 38), uh = r.Range(24, 40); bool aft = r.Chance(.7f); float z = -l / 2, u0 = aft ? z - r.Range(5, 40) : z + l * (1 - k) - r.Range(10, 50), u1 = u0 + l * k;
                    lead = Add("low", 0, false, 4, new(z, w * .9f, 0, -h), new(z + l * .2f, w, 0, -h * 1.05f), new(z + l, w * .85f, -h * .12f, -h * .95f));
                    main = Add("up", 0, false, 3, new(u0, uw * .85f, gap + uh * .85f, gap), new(u0 + 20, uw, gap + uh, gap), new(u1 - 30, uw * .95f, gap + uh * .95f, gap + 1), new(u1, uw * .7f, gap + uh * .6f, gap + uh * .1f));
                    tail = aft ? main : lead;
                    links.Add(() => Core("mid", 9, 2, [[MathF.Max(u0, z) + 8, w * .7f, gap + uh * .35f, w * .72f, gap, w * .72f, -4, w * .6f, -h * .4f], [u1 - 16, w * .6f, gap + uh * .3f, w * .62f, gap, w * .62f, -4, w * .5f, -h * .4f]], .7f)); break;
                }
                case "bastion":
                {
                    float l = r.Range(105, 175), w = r.Range(38, 62), h = r.Range(52, 82), nl = r.Range(130, 250), nw = r.Range(15, 27), nh = r.Range(20, 36), y = r.Range(-.32f, .2f) * h;
                    main = tail = Add("fort", 0, false, r.Int(1, 2), new(-l, w * r.Range(.8f, 1), h * .46f, -h * .46f), new(-l * .8f, w, h * .5f, -h * .5f), new(-l * .2f, w, h * .5f, -h * .5f), new(0, w * r.Range(.6f, .95f), h * r.Range(.25f, .48f), -h * .44f));
                    lead = Add("neck", 0, false, 3, new(-14, nw * 1.15f, y + nh * .55f, y - nh * .55f), new(nl * .5f, nw, y + nh * .5f, y - nh * .5f), new(nl, nw * .85f, y + nh * .42f, y - nh * .5f)); break;
                }
                case "outrigger":
                {
                    float l = r.Range(170, 270), w = r.Range(17, 27), h = r.Range(28, 48), aw = r.Range(9, 17), ah = r.Range(18, 38), x = w + aw + r.Range(7, 30), al = l * r.Range(.7f, 1.35f), a0 = -l / 2 + r.Range(-.15f, .45f) * l, y = r.Pick(-.45f, 0, .45f) * h;
                    main = tail = Add("spine", 0, false, 3, new(-l / 2, w * .9f, h * .45f, -h * .45f), new(-l * .3f, w, h * .5f, -h * .5f), new(l / 2, w * .6f, h * .3f, -h * .3f));
                    lead = Add("arm", x, true, r.Int(2, 4), new(a0, aw * .8f, y + ah * .42f, y - ah * .42f), new(a0 + 14, aw, y + ah * .5f, y - ah * .5f), new(a0 + al, aw * .8f, y + ah * .4f, y - ah * .42f));
                    int n = r.Int(2, 4); float b0 = MathF.Max(a0, -l / 2) + 14, b1 = MathF.Min(a0 + al, l / 2) - 26; links.Add(() => Bridges(n, b0, b1, w * .7f, x - aw * .6f, y * .5f, y, 11)); break;
                }
                case "mallet":
                {
                    float l = r.Range(100, 175), w = r.Range(30, 48), h = r.Range(46, 76), nl = r.Range(50, 130), nr = r.Range(9, 17), bl = r.Range(50, 95), bw = r.Range(20, 36), bh = r.Range(30, 54);
                    main = lead = Add("head", 0, false, r.Int(2, 4), new(0, w * .85f, h * .42f, -h * .42f), new(12, w, h * .5f, -h * .5f), new(l, w * .95f, h * .48f, -h * .5f));
                    tail = Add("block", 0, false, 2, new(-nl - bl, bw * .85f, bh * .45f, -bh * .45f), new(-nl - bl * .7f, bw, bh * .5f, -bh * .5f), new(-nl, bw * .8f, bh * .42f, -bh * .42f));
                    links.Add(() => { Core("neck", 9, 2.2f, [[-nl - 8, nr, nr, nr * 1.3f, nr * .7f, nr * 1.35f, -nr * .6f, nr * .9f, -nr], [8, nr * 1.2f, nr * 1.2f, nr * 1.6f, nr * .8f, nr * 1.6f, -nr * .7f, nr, -nr * 1.2f]], .3f); Pipes(nr * 1.5f, 3, -nl + 2, -2, 1.3f, 4, 2); }); break;
                }
                case "fork":
                {
                    float l = r.Range(130, 200), w = r.Range(32, 52), h = r.Range(32, 56), pw = w * r.Range(.24f, .34f), pl = r.Range(110, 230), ph = h * r.Range(.5f, .95f), px = w - pw * r.Range(.6f, 1.1f);
                    main = tail = Add("body", 0, false, 3, new(-l, w * .85f, h * .45f, -h * .45f), new(-l * .75f, w, h * .5f, -h * .5f), new(0, w * .98f, h * .42f, -h * .45f));
                    lead = Add("prong", px, true, 3, new(-12, pw, ph * .5f, -ph * .5f), new(pl * .5f, pw * .95f, ph * .46f, -ph * .5f), new(pl, pw * .75f, ph * .36f, -ph * .4f));
                    if (r.Chance(.6f)) { float bz = pl * r.Range(.45f, .75f); links.Add(() => Bridges(1, bz, bz, -1, px - pw * .5f, 0, 0, 14)); } break;
                }
                case "catamaran":
                {
                    float l = r.Range(250, 370), w = r.Range(17, 27), h = r.Range(32, 60), l2 = l * r.Range(.42f, .85f), w2 = r.Range(11, 20), h2 = r.Range(20, 42), gap = r.Range(8, 26), side = r.Pick(-1, 1), z2 = -l / 2 + r.Range(-.12f, .5f) * l, y2 = r.Range(-.4f, .3f) * h; const float x1 = 0; float x2 = side * (w + gap + w2); // the big hull stays on the centreline, where decks and rooms live
                    main = lead = tail = Add("major", x1, false, 4, new(-l / 2, w * .85f, h * .45f, -h * .45f), new(-l * .35f, w, h * .5f, -h * .5f), new(l / 2, w * .85f, h * .4f, -h * .45f));
                    var minor = Add("minor", x2, false, 3, new(z2, w2 * .8f, y2 + h2 * .42f, y2 - h2 * .42f), new(z2 + 14, w2, y2 + h2 * .5f, y2 - h2 * .5f), new(z2 + l2, w2 * .8f, y2 + h2 * .4f, y2 - h2 * .4f)); Nose(minor, r.Pick("wedge", "blunt", "spear"), r);
                    _freeSide = -MathF.Sign(side); int n = r.Int(2, 4); links.Add(() => { float a = MathF.Max(z2, -l / 2) + 16, e = MathF.Min(z2 + l2, l / 2) - 34; for (int i = 0; i < n; i++) Strut(new(x1, 0, float.Lerp(a, e, i / MathF.Max(1f, n - 1))), new(x2, y2, float.Lerp(a, e, i / MathF.Max(1f, n - 1))), 13, h2 * .4f); Can(new(x2, y2, z2), MathF.Min(w2, h2 * .5f) * .72f); }); break;
                }
                case "hammerhead":
                {
                    float l = r.Range(220, 340), w = r.Range(11, 19), h = r.Range(20, 34), hw = r.Range(46, 82), hl = r.Range(36, 74), hh = r.Range(18, 36), y = r.Range(-.4f, .4f) * h;
                    main = tail = Add("spine", 0, false, 5, new(-l, w * 1.2f, h * .55f, -h * .55f), new(-l * .8f, w * 1.2f, h * .55f, -h * .55f), new(-l * .7f, w, h * .45f, -h * .45f), new(8, w * .95f, h * .45f, -h * .45f));
                    lead = Add("head", 0, false, 1, new(-hl * r.Range(0, .3f), hw * r.Range(.6f, 1), y + hh * .42f, y - hh * .42f), new(hl * .3f, hw, y + hh * .5f, y - hh * .5f), new(hl, hw * r.Range(.7f, 1), y + hh * .4f, y - hh * .45f)); break;
                }
                case "cleaver":
                {
                    float l = r.Range(200, 320), w = r.Range(13, 21), h = r.Range(88, 145), t0 = r.Range(.55f, 1), b0 = r.Range(.4f, 1), t1 = r.Range(.35f, 1), b1 = r.Range(.35f, 1), c = r.Range(.3f, .6f);
                    main = lead = tail = Add("blade", 0, false, r.Int(3, 4), new(-l / 2, w * .85f, h * .5f * t0, -h * .5f * b0), new(-l / 2 + l * c * .5f, w, h * .5f, -h * .46f), new(-l / 2 + l * c, w, h * .5f, -h * .5f), new(l / 2, w * .75f, h * .5f * t1, -h * .5f * b1)); main.Roof = "upright"; main.Lip = r.Range(.38f, .6f); main.Gap = r.Range(.06f, .12f); break;
                }
                default: // anvil
                {
                    float l = r.Range(180, 280), w = r.Range(62, 98), h = r.Range(24, 40), a = r.Range(.45f, 1), m = r.Range(.75f, 1), e = r.Range(.3f, .95f), c = r.Range(.2f, .7f);
                    main = lead = tail = Add("plate", 0, false, r.Int(3, 4), new(-l / 2, w * a, h * .45f, -h * .45f), new(-l / 2 + l * c, w * m, h * .5f, -h * .5f), new(-l / 2 + l * MathF.Min(.85f, c + .15f), w * m * .98f, h * .5f, -h * .5f), new(l / 2, w * e, h * .34f, -h * .4f)); main.Roof = "brim"; main.Lip = r.Range(.3f, .42f); main.Belly = r.Pick("flat", "vee"); break;
                }
            }

            Nose(lead, bow, r); foreach (var m in masses) Raise(m); foreach (var k in links) k();
            BowGear(lead, bow); Tail(tail, stern); if (!ReferenceEquals(tail, lead) && lead.Mirrored && lead.Z0 < main.Z0 + 60) OnMass(lead, () => Can(new(0, lead.Ribs[0].Y(.5f), lead.Z0), MathF.Min(lead.Ribs[0].W, lead.Ribs[0].H * .5f) * .7f));
            Seat(frame == "hammerhead" && bridge == "fore" ? lead : main, frame, bridge); b.At(V(main.X, 0, 0), () => { Side(main, frame, flank); Below(main, belly); DeckGear(main, lead, deck, bridge); }); Livery(main, lead);
            return ship;
        }

        /// <summary>Runs a build step in a mass's own frame, on both sides when it comes as a pair.</summary>
        private void OnMass(Mass m, Action body) { if (m.Mirrored) b.Both(() => b.At(V(m.X, 0, 0), body)); else b.At(V(m.X, 0, 0), body); }

        // ---------------------------------------------------------------- hulls

        /// <summary>Reshapes the front of a mass.</summary>
        private static void Nose(Mass m, string kind, Rng r)
        {
            var e = m.Ribs[^1]; float z = e.Z, h = e.H, w = e.W, l = MathF.Min((w + h) * r.Range(.55f, .95f), (z - m.Z0) * .42f), c = e.Y(.5f); var keep = m.Ribs.Where(q => q.Z < z - l - 1).ToList(); var s = m.At(z - l);
            Rib R(float t, float kw, float top, float bot) => new(z - l + l * t, s.W * kw, s.Y(top), s.Y(bot));
            Rib[]? tip = kind switch
            {
                "wedge" => [s, R(1, .36f, .42f, .05f)],
                "spear" => [s, R(.5f, .72f, .84f, .15f), R(1.35f, .14f, .56f, .42f)],
                "overhang" => [s, R(.45f, 1, 1, .32f), R(1.1f, .78f, .92f, .52f)],
                "shovel" => [s, R(.55f, .97f, .54f, 0), R(1.2f, .82f, .20f, .02f)],
                "dome" => [s, R(.35f, .94f, .96f, .05f), R(.65f, .78f, .87f, .15f), R(.87f, .56f, .74f, .28f), R(1, .30f, .60f, .40f)],
                _ => null,
            };
            m.NoseAt = tip is null ? z - 4 : z - l; if (tip != null) m.Ribs = [.. keep, .. tip];
        }

        private void Raise(Mass m)
        {
            float x0 = m.X; int decks = ship.Decks.Count, holes = ship.Openings.Count;
            OnMass(m, () =>
            {
                var r = rng.Fork("mass " + m.Id); float big = m.Ribs.Max(q => q.H), wide = m.Ribs.Max(q => q.W), len = m.Z1 - m.Z0; var st = Armour with { Panel = Math.Clamp(MathF.Max(big * .4f, len * .055f * m.Grain), 11, 26), Bay = r.Range(.08f, .35f), Vent = r.Range(.08f, .25f) };
                int part = 0;
                foreach (var (a, e, lift, k, first, last) in Pieces(r, m, m.Cuts, 5))
                {
                    var hull = Slab(m.Id + "roof" + part++, st, Stations(m, Roofs[m.Roof], a, e, m.Lip + m.Gap / 2, 1, lift * big, k, last), null, m.At((a + e) / 2).Y(m.Lip + m.Gap / 2) + 1.5f, m.At((a + e) / 2).Top - 2, .38f); m.Tops.Add(hull);
                    float drop = Math.Clamp(big * .07f, 1.6f, 4.5f); if (e - a > drop * 8) Fringe(hull, 1, a + 5, e - 6, drop);
                }
                // The belly rarely runs the full length: what it leaves uncovered breaks up the underside
                part = 0; var low = r.Fork("low"); float s0 = m.Z0 + len * low.Pick(0, 0, .06f, .14f), s1 = m.Z1 - (m.Z1 - m.Deck) * .15f - len * low.Pick(0, 0, .08f, .2f) * (m.NoseAt < m.Z1 - 5 ? 0 : 1);
                foreach (var (a, e, _, k, _, last) in Pieces(low, m, Math.Max(1, m.Cuts - 2), 9, s0, s1)) m.Keels.Add(Slab(m.Id + "belly" + part++, st with { Bay = .3f }, Stations(m, Bellies[m.Belly], a, e, 0, m.Lip - m.Gap / 2, 0, k, last), [0]));
                float[] C(float z) { var q = m.At(z); float l = q.Y(m.Lip); return [z, q.W * .66f, l + (q.Top - l) * .5f, q.W * .84f, l + (q.Top - l) * .14f, q.W * .84f, l - (l - q.Bot) * .16f, q.W * .68f, l - (l - q.Bot) * .55f]; }
                var zs = m.Ribs.Skip(1).SkipLast(1).Select(q => q.Z).Where(z => z > m.Z0 + 8 && z < m.Z1 - 8); m.Core = Core(m.Id + "core", Math.Clamp(MathF.Max(big * .2f, len * .028f * m.Grain), 7, 13), 2.2f, [C(m.Z0 + 1.5f), .. zs.Select(C), C(m.Z1 - (m.NoseAt < m.Z1 - 5 ? 5 : 1.5f))], .35f);
            });
            // Deck space is recorded on the centreline, so masses beside it keep their windows but reserve nothing
            if (x0 == 0) return;
            for (int i = holes; i < ship.Openings.Count; i++) ship.Openings[i] = ship.Openings[i] with { Deck = -1 }; ship.Decks.RemoveRange(decks, ship.Decks.Count - decks);
        }

        /// <summary>Cuts a stretch into unequal armour lengths with gaps, each a little higher, lower, wider or narrower than the last.</summary>
        private static IEnumerable<(float a, float e, float lift, float k, bool first, bool last)> Pieces(Rng r, Mass m, int n, float gap, float z0 = float.NaN, float z1 = float.NaN)
        {
            if (float.IsNaN(z0)) (z0, z1) = (m.Z0, m.Z1); var w = Enumerable.Range(0, n).Select(_ => r.Range(.55f, 1.5f)).ToArray(); float sum = w.Sum(), z = z0;
            for (int i = 0; i < n; i++) { float e = i == n - 1 ? z1 : z + (z1 - z0) * w[i] / sum; bool last = i == n - 1; yield return (z + (i > 0 ? gap / 2 : 0), e - (last ? 0 : gap / 2), last ? 0 : r.Range(-.05f, .06f), last ? 1 : r.Range(.93f, 1.05f), i == 0, last); z = e; }
        }

        private static float[][] Stations(Mass m, Vector2[] shape, float a, float e, float lo, float hi, float lift, float k, bool last)
        {
            float bevel = MathF.Min(3, (e - a) * .12f);
            float[] S(float z, float shrink) { var q = m.At(z); float y0 = q.Y(lo) + lift, y1 = q.Y(hi) + lift, mid = (y0 + y1) / 2; return [z, .. shape.SelectMany(p => new[] { p.X * q.W * k * shrink, float.Lerp(mid, float.Lerp(y0, y1, p.Y), shrink) })]; }
            return [S(a, .94f), S(a + bevel, 1), .. m.Ribs.Select(q => q.Z).Where(z => z > a + bevel + 1 && z < e - bevel - 1).Select(z => S(z, 1)), S(e - bevel, 1), S(e, .94f)];
        }

        // ---------------------------------------------------------------- connecting structure

        /// <summary>Pairs of thick struts from the centre out to something beside it.</summary>
        private void Bridges(int n, float z0, float z1, float x0, float x1, float y0, float y1, float w) => b.Both(() => { for (int i = 0; i < n; i++) { float z = n == 1 ? z0 : float.Lerp(z0, z1, i / (n - 1f)); Strut(V(x0, y0, z), V(x1, y1, z), w, w * .8f); } });

        private void Strut(Vector3 a, Vector3 e, float w, float h)
        {
            var r = rng.Fork($"strut{a.Z}{e.X}"); b.Beam(Surf.Mech, a, e, w, h * .8f, .1f); var up = Vector3.UnitY;
            foreach (float s in new[] { -1f, 1f }) b.Beam(Surf.Hull, a + up * s * h * .42f, e + up * s * h * .42f, w * 1.1f, h * .22f, .15f);
            foreach (float q in new[] { -.3f, .3f }) b.Beam(Surf.Metal, a + V(0, h * .05f, w * (q + r.Range(-.1f, .1f)) * 1.75f), e + V(0, h * .05f, w * q * 1.75f), 1.1f, 1.1f);
        }

        private void Can(Vector3 p, float q) => b.At(p, () =>
        {
            b.SmoothDegrees = 35; b.Lathe(i => i is 1 or 4 ? Surf.Metal : Surf.Dark, [new(q * .9f, -q * 1.8f), new(q * 1.02f, -q * 1.75f), new(q * 1.02f, -q * 1.3f), new(q * .9f, -q * 1.25f), new(q * .9f, -q * .5f), new(q * 1.06f, -q * .45f), new(q * 1.06f, 2)], 26);
            b.At(V(0, 0, -q * .8f), () => ShipParts.Bell(b, q * .86f, q * 1.1f, 26)); ship.Socket("engine", V(0, 0, -q * 1.9f), -Vector3.UnitZ, q);
        });

        /// <summary>Armoured nacelle around the current origin.</summary>
        private void Pod(ulong seed, float z0, float z1, float w, float h, bool engine, bool mouth = false)
        {
            float l = z1 - z0; float[] S(float z, float k) => [z, .5f * w * k, h * k, w * .9f * k, h * .62f * k, w * k, -h * .4f * k, w * .55f * k, -h * k];
            var p = Hull.FromStations(S(z0, .78f), S(z0 + l * .12f, 1), S(z1 - l * .28f, 1), S(z1, mouth ? .8f : .5f));
            DressAll(b, p, new Rng(seed), Armour with { Panel = Math.Clamp(h, 9, 20), PlateHeight = .35f, BayDepth = 1.2f }, z0, z1); p.Cap(b, false, Surf.Dark, Surf.Mech, (.07f, .6f)); if (mouth) p.Cap(b, true, Surf.Hull, Surf.Dark, (.10f, 1), (.18f, 0), (.24f, -l * .15f)); else p.Cap(b, true, Surf.Hull, Surf.Mech, (.1f, .8f), (.18f, -1.2f));
            if (engine) { b.At(V(0, 0, z0 + 1), () => ShipParts.SlotThruster(b, w * 1.35f, h * 1.25f, h * 1.2f, 4)); ship.Socket("engine", V(0, 0, z0 - h), -Vector3.UnitZ, h); }
        }

        // ---------------------------------------------------------------- bows

        private void BowGear(Mass m, string kind) => OnMass(m, () =>
        {
            var e = m.Ribs[^1]; var r = rng.Fork("bow " + kind); float w = e.W, h = e.H, c = e.Y(.5f), z = e.Z;
            switch (kind)
            {
                case "split":
                {
                    float l = (w + h) * r.Range(.5f, .95f), k = r.Range(.24f, .36f); ulong s = r.NextU64();
                    b.Both(() => b.At(V(w * (1 - k), c, 0), () => Cheek(s, z - 8, z + l, w * k, h * .46f, 1)));
                    b.At(V(0, c, z), () => { foreach (float y in new[] { -.2f, .2f }) b.Beam(Surf.Dark, V(0, h * y, -4), V(0, h * y, l * .45f), w * .5f, h * .12f, .2f); }); Whiskers(z, c, w * .4f, h * .3f, 7, l * .7f); break;
                }
                case "maw":
                {
                    float l = (w + h) * r.Range(.3f, .6f); ulong s = r.NextU64();
                    b.At(V(0, c + h * .33f, 0), () => Cheek(s, z - 8, z + l, w * .96f, h * .17f, 1)); b.At(V(0, c - h * .33f, 0), () => Cheek(s + 1, z - 8, z + l * r.Range(.5f, 1.15f), w * .8f, h * .17f, -1));
                    b.Block(Surf.Dark, V(0, c - h * .15f, z + 1), w * 1.5f, h * .3f, 3); b.Both(() => { for (int i = 0; i < 5; i++) b.Block(Surf.LightWhite, V(w * .62f, c - h * .12f, z + 3 + l * .14f * i), .8f, h * .02f + .3f, 1.6f); }); ship.Socket("landing", V(0, c, z + 3), Vector3.UnitZ, w * .7f); break;
                }
                case "hammer":
                {
                    float ww = w * r.Range(1.35f, 2.1f), l = MathF.Max(24, w * r.Range(.7f, 1.2f)), hh = h * r.Range(.45f, .75f), y = c + r.Range(-.2f, .2f) * h; var hull = Slab("hammer", Armour with { Panel = 16 }, [[z - l * .4f, ww * .55f, y + hh * .4f, ww * .8f, y + hh * .2f, ww * .85f, y - hh * .25f, ww * .5f, y - hh * .4f], [z - l * .1f, ww * .7f, y + hh * .5f, ww * .95f, y + hh * .25f, ww, y - hh * .3f, ww * .6f, y - hh * .5f], [z + l * .4f, ww * .7f, y + hh * .5f, ww * .95f, y + hh * .25f, ww, y - hh * .3f, ww * .6f, y - hh * .5f], [z + l * .6f, ww * .55f, y + hh * .3f, ww * .85f, y + hh * .15f, ww * .9f, y - hh * .25f, ww * .5f, y - hh * .4f]]);
                    Turrets(hull, Hull.Top, .5f, Math.Clamp(hh * .22f, 3, 8), z + l * .15f); Whiskers(z + l * .6f, y, ww * .6f, hh * .25f, 10, 18); break;
                }
                case "spear": Whiskers(z - 1, c, w * .5f, h * .3f, 3, 24); break;
                case "wedge" or "shovel": b.Both(() => b.Block(Surf.LightWhite, V(w * .5f, c, z + .6f), 1.6f, 1, .6f)); break;
                default: Whiskers(z - 1, c, w * .5f, h * .28f, 9, r.Range(14, 28)); if (m.Tops.Count > 0 && m.Tops[^1] is var t && t.Z1 - t.Z0 > 40 && kind == "blunt") Roundels(t, 1, t.Z1 - 26, 2, MathF.Min(4.5f, t.Girth(1, t.Z1 - 20) * .28f)); break;
            }
        });

        /// <summary>A tapering armour horn, part of split and gaping bows. Lean bends its tip up or down.</summary>
        private void Cheek(ulong seed, float z0, float z1, float w, float h, float lean)
        {
            float l = z1 - z0; float[] S(float z, float k, float dy) => [z, .5f * w * k, h * k + dy, w * .92f * k, h * .55f * k + dy, w * k, -h * .5f * k + dy, w * .5f * k, -h * k + dy];
            var p = Hull.FromStations(S(z0, .97f, 0), S(z0 + l * .55f, .95f, 0), S(z1 - 3, .62f, -lean * h * .2f), S(z1, .5f, -lean * h * .25f)); DressAll(b, p, new Rng(seed), Armour with { Panel = 14, PlateHeight = .4f, BayDepth = 1.3f }, z0, z1); foreach (bool bow in new[] { false, true }) p.Cap(b, bow, Surf.Hull, Surf.Mech, (.1f, .7f), (.2f, -1));
        }

        // ---------------------------------------------------------------- sterns

        private void Tail(Mass m, string kind)
        {
            var e = m.Ribs[0]; var r = rng.Fork("stern " + kind); float w = e.W, h = e.H, c = e.Y(.5f), z = e.Z; var drive = r.Pick(Drive.Bells, Drive.Slots); ulong s = r.NextU64();
            b.At(V(m.X, 0, 0), () =>
            {
                if (kind != "bar") { if (h > w * 3.2f) for (int i = -1; i <= 1; i++) b.At(V(0, h * .3f * i, 0), () => Stern(z, c, w * .85f, h * .12f, drive)); else Stern(z, c, w * .8f, h * .4f, drive); }
                switch (kind)
                {
                    case "outriggers":
                    {
                        float px = w + r.Range(14, 34), up = r.Range(.45f, .9f) * MathF.Min(h, px), pw = Math.Clamp(w * .3f, 6, 13), l = r.Range(46, 82), back = r.Range(0, 34);
                        b.Both(() => { foreach (float q in new[] { 1f, -1f }) { b.Blade(Surf.Hull, Vector3.Normalize(V(-up * q, px, 0)), (V(w * .6f, c + up * .4f * q, z + 40), V(w * .6f, c + up * .4f * q, z + 4), 7), (V(px - pw * .5f, c + up * q, z + 18 - back), V(px - pw * .5f, c + up * q, z - 14 - back), 4.5f)); b.At(V(px, c + up * q, z - back), () => Pod(s, -l * .5f, l * .5f, pw, pw, true)); } }); break;
                    }
                    case "nacelles":
                    {
                        float pw = r.Range(9, 17), ph = pw * r.Range(.9f, 1.4f), px = w + pw + r.Range(8, 34), py = c + r.Pick(-.7f, 0, .8f) * h, l = (m.Z1 - m.Z0) * r.Range(.3f, .55f), back = r.Range(.2f, .55f) * l;
                        b.Both(() => { Vane(Vector3.Normalize(V(-(py - c), px, 0)), (V(w * .55f, c, z + 58), V(w * .55f, c, z + 8)), (V(px, py, z + 38), V(px, py, z - 2)), 8, 5, s); b.At(V(px, py, z), () => Pod(s, -back, l - back, pw, ph, true, true)); }); break;
                    }
                    case "bar":
                    {
                        float ww = w * r.Range(1.25f, 1.9f) + 12, hh = MathF.Min(h * .72f, 40), l = r.Range(26, 48); int n = Math.Clamp((int)(ww * 2 / (hh * 1.25f)), 3, 7);
                        Slab("sternbar", Armour with { Panel = 16 }, [[z - l * .55f, ww * .8f, c + hh * .42f, ww * .95f, c + hh * .3f, ww * .95f, c - hh * .3f, ww * .8f, c - hh * .42f], [z - l * .4f, ww * .86f, c + hh * .5f, ww, c + hh * .34f, ww, c - hh * .34f, ww * .86f, c - hh * .5f], [z + l * .3f, ww * .8f, c + hh * .5f, ww * .94f, c + hh * .34f, ww * .94f, c - hh * .34f, ww * .8f, c - hh * .5f], [z + l * .45f, ww * .6f, c + hh * .3f, ww * .7f, c + hh * .2f, ww * .7f, c - hh * .2f, ww * .6f, c - hh * .3f]]);
                        for (int i = 0; i < n; i++) { float x = ww * 1.72f * ((i + .5f) / n - .5f), q = MathF.Min(hh * .36f, ww * .72f / n); b.At(V(x, c, z - l * .55f + 1), () => { if (drive == Drive.Slots) ShipParts.SlotThruster(b, q * 2, q * 1.9f, q * 1.8f, 4); else ShipParts.Bell(b, q, q * 1.5f, 24); }); ship.Socket("engine", V(x, c, z - l * .55f - q * 1.6f), -Vector3.UnitZ, q); } break;
                    }
                    case "blades":
                    {
                        float reach = r.Range(38, 80); int n = r.Int(2, 3); bool vertical = r.Chance(.5f);
                        b.Both(() => { for (int i = 0; i < n; i++) { float y = c + h * (.34f - .68f * i / (n - 1f)), l = reach * (1 - .28f * MathF.Abs(i - (n - 1) / 2f)), x = w * .9f; if (vertical) b.Blade(Surf.Hull, Vector3.UnitX, (V(x, y + 5, z + 34), V(x, y + 5, z - l), 4.5f), (V(x + .5f, y - 5, z + 34), V(x + .5f, y - 5, z - l * .45f), 4.5f)); else b.Blade(Surf.Hull, Vector3.UnitY, (V(w * .7f, y, z + 40), V(w * .7f, y, z + 2), 5), (V(w + reach * .35f, y * 1.25f, z - l * .3f), V(w + reach * .35f, y * 1.25f, z - l), 1.8f)); } }); break;
                    }
                }
            });
        }

        // ---------------------------------------------------------------- bridge

        private void Seat(Mass m, string frame, string place)
        {
            var r = rng.Fork("seat"); var stand = m.Along(.5f); float s = Math.Clamp(MathF.Min(stand.W * r.Range(.36f, .56f), stand.H * r.Range(.34f, .46f)), 7, 19);
            var kind = r.Pick(Citadel.Drum, Citadel.Terraces, Citadel.Tower, Citadel.Terraces); if (stand.H < 30 && kind == Citadel.Tower) kind = Citadel.Terraces;
            float t = place switch { "aft" => r.Range(.14f, .24f), "fore" => r.Range(.72f, .86f), "mid" => r.Range(.4f, .6f), _ => r.Range(.25f, .65f) };
            void Put(Citadel k, float at, float x, float size) { float z = Math.Clamp(m.Along(at).Z, m.Z0 + size * 1.6f, MathF.Max(m.Z0 + size * 1.6f, m.Deck - size * 1.3f)); float y = new[] { -.6f, 0, .6f }.Min(q => m.RoofY(z + q * size * 1.6f, MathF.Abs(x) + size * .5f)); y = MathF.Max(y, m.RoofY(z, x) - size * .5f); b.At(V(m.X, 0, 0), () => { Command(k, x, y + size * .05f, z, size); }); }
            if (place is "aft" or "mid" or "fore" && frame != "outrigger" && m.X == 0 && CrewedCitadel(m, m.Along(t).Z, kind == Citadel.Tower ? Citadel.Terraces : kind)) return;
            switch (place)
            {
                case "offset": Put(kind == Citadel.Drum ? Citadel.Tower : kind, t, r.Pick(-1, 1) * m.Along(t).W * .5f, MathF.Min(s, m.Along(t).W * .36f)); break;
                case "twin": Put(Citadel.Tower, r.Range(.16f, .3f), 0, s * .8f); Put(Citadel.Terraces, r.Range(.62f, .8f), 0, s * .72f); break;
                case "under": { var q = m.Along(t); b.At(V(m.X, q.Bot, q.Z), () => b.With(Matrix4x4.CreateRotationZ(MathF.PI), () => Command(kind == Citadel.Tower ? Citadel.Terraces : kind, 0, -1, 0, s))); break; }
                default: Put(kind, t, 0, s); break;
            }
        }

        /// <summary>Space outside the launch openings that flank gear must leave alone. Null without a hangar.</summary>
        private Interiors.Box? _launch;
        /// <summary>The flank with open space beside it when another hull blocks the other one; 0 when both are free.</summary>
        private int _freeSide;
        private bool BlocksLaunch(float z, float half) => _launch is { } l && z + half > l.Min.Z - 2 && z - half < l.Max.Z + 2;

        /// <summary>Seats a bridge you can walk into, with crew decks, a hangar and an engine room under it. False when the hull is too small for that.</summary>
        private bool CrewedCitadel(Mass m, float want, Citadel kind)
        {
            const float pitch = ShipModel.DeckPitch; bool drum = kind == Citadel.Drum; float s = rng.Fork("citadel size").Range(14, 18), up = drum ? s * .33f : s * .34f * 1.52f; if (m.At(want).W < s * 1.1f) return false;
            // Try the armour lengths nearest to where the bridge was meant to be
            foreach (var host in m.Tops.OrderBy(h => MathF.Abs((h.Z0 + h.Z1) / 2 - want)))
            {
                float z1 = MathF.Min(host.Z1, m.Deck); if (z1 - host.Z0 < 74) continue;
                float z = Math.Clamp(want, host.Z0 + 27, z1 - 40), grid = m.At((host.Z0 + host.Z1) / 2).Y(m.Lip + m.Gap / 2) + 1.5f, skin = float.PositiveInfinity; foreach (float q in new[] { -1.2f, -.6f, 0, .6f, 1.2f }) skin = MathF.Min(skin, Skin(host, z + q * s));
                // The bridge floor has to fall on the same grid as the window rows below it
                float y = grid + pitch * MathF.Floor((skin + 1.2f + up - 1.5f - grid) / pitch) + 1.5f - up;
                Hull[] hulls = [m.Core!, host, .. m.Keels]; const float shell = 2.1f, lid = 1.9f;
                if (new Interiors.Planner(ship, new Rng(0), hulls, shell, lid).FitWarship(host.Z0, z1, z - 5, grid, skin - ShipModel.DeckHeadroom - lid) is not var (roof, decks, hall, launch)) continue;
                var beam = new[] { launch.Min.Z - 4, (launch.Min.Z + launch.Max.Z) / 2, launch.Max.Z + 4 }.Select(q => m.At(q).W).ToList(); if (beam.Max() > beam.Min() * 1.15f) continue; // a waisted hull would flank its own door
                _launch = launch; int doors = _freeSide; Command(kind, 0, y, z, s); var (inner, right, face) = drum ? (z + MathF.Sqrt(s * s * .774f - 49), 7f, z + s) : (z + s * .63f - 2.2f, s * .55f - .4f, z + s * .63f);
                Rooms(0x747C84, 0x343B44, 0x2E3A48, V(.82f, .92f, 1), shell, lid, hulls, p => { var i = p.Warship(host.Z0, z1, z - 5, y + up, inner, right, face, y, roof + .1f, decks, hall, doors); i.Craft = Find("halvorn").Build(ShipClass.Fighter, recipe.Seed).Mesh; return i; });
                return true;
            }
            return false;

            static float Skin(Hull h, float z) => z > h.Z0 && z < h.Z1 ? h.Section(z).Max(q => q.Y) : float.PositiveInfinity;
        }

        // ---------------------------------------------------------------- flanks, belly, deck

        private void Side(Mass m, string frame, string kind)
        {
            var r = rng.Fork("flank " + kind); ulong s = r.NextU64(); float len = m.Deck - m.Z0; var q = m.Along(r.Range(.35f, .6f)); float w = q.W, y = q.Y(m.Lip), under = _launch is { } l0 ? l0.Min.Y : float.MaxValue;
            switch (kind)
            {
                case "galleries": { float a = m.Along(r.Range(.08f, .3f)).Z, e = m.Along(r.Range(.65f, .95f)).Z, x = MathF.Max(m.At(a).W, m.At(e).W), k = Math.Clamp(q.H * .13f, 4, 10); y = MathF.Min(y, under - k * 1.2f); b.Both(() => { b.At(V(x + k * .5f, y, 0), () => Pod(s, a, e, k * 1.1f, k, false)); for (int i = 0; i < 5; i++) { float z = float.Lerp(a + 14, e - 14, i / 4f); b.Beam(Surf.Dark, V(x * .6f, y, z), V(x + k * .5f, y, z), 4, k * .8f); } }); break; }
                case "pods": { int n = r.Int(1, 3); float l = MathF.Min(len * .75f / n, 90), pw = r.Range(8, 16), ph = pw * r.Range(.8f, 1.5f), gap = r.Range(2, 16), dy = r.Range(-.3f, .25f) * q.H; b.Both(() => { for (int i = 0; i < n; i++) { var c = m.Along((i + .5f) / n * .8f + .08f); if (BlocksLaunch(c.Z, l * .44f)) continue; float x = c.W + pw + gap; Strut(V(c.W * .5f, y, c.Z), V(x, y + dy, c.Z), 12, 9); b.At(V(x, y + dy, c.Z), () => Pod(s + (ulong)i, -l * .44f, l * .44f, pw, ph, false, i == n - 1)); } }); break; }
                case "wings":
                {
                    float span = MathF.Max(28, w * r.Range(.8f, 1.7f)), root = len * r.Range(.25f, .42f), tip = root * r.Range(.25f, .6f), sweep = r.Range(-.7f, .7f) * span, rise = r.Range(-.55f, .55f) * span, th = Math.Clamp(q.H * .14f, 4, 9), z = q.Z; if (y > under - th) { y = under - th; rise = -MathF.Abs(rise); } var n = Vector3.Normalize(V(-rise, span, 0)); bool gun = r.Chance(.6f);
                    b.Both(() => { Vane(n, (V(w * .55f, y, z + root / 2), V(w * .55f, y, z - root / 2)), (V(w + span, y + rise, z + tip / 2 - sweep), V(w + span, y + rise, z - tip / 2 - sweep)), th, th * .45f, s);
                        b.At(V(w + span, y + rise, z - sweep), () => { Pod(s, -tip * .75f, tip * .85f, th * .7f, th * .75f, false, gun); }); if (gun) { b.Cylinder(Surf.Metal, V(w + span, y + rise, z - sweep), V(w + span, y + rise, z - sweep + tip * .85f + 26), 1.2f, 10); ship.Socket("weapon", V(w + span, y + rise, z - sweep + tip * .85f + 26), Vector3.UnitZ, 1.2f); } }); break;
                }
                case "arch":
                {
                    float wide = r.Range(16, 30), z = frame == "mallet" ? -r.Range(24, 40) : _launch is { } l1 ? MathF.Min(q.Z, l1.Min.Z - wide * .6f - 2) : q.Z, c = q.Y(.5f), or = MathF.Max(MathF.Max(w, q.H * .55f) + r.Range(10, 24), 42), half = r.Pick(112f, 128, 180); if (frame == "mallet") w = 14; or = MathF.Min(or, 78);
                    b.At(V(0, c, z), () => { b.ArcBand(Surf.Hull, or, or * .17f, wide, -half, half, half > 170 ? 8 : 6); b.ArcBand(Surf.Dark, or - or * .11f, 3, wide * .76f, -half + 4, half - 4, half > 170 ? 8 : 6); b.ArcBand(Surf.Accent, or + or * .09f, 1.2f, 3, -half + 20, half - 20, half > 170 ? 8 : 5); });
                    b.Both(() => { foreach (float a in new[] { .7f, 1.9f }) { var d = V(MathF.Sin(a), MathF.Cos(a), 0); b.Beam(Surf.Dark, d * w * .5f + V(0, c, z), d * (or - 4) + V(0, c, z), 5, 7, .2f); } }); break;
                }
                case "radiators":
                {
                    float h = MathF.Max(26, q.H * r.Range(.7f, 1.3f)), tilt = r.Range(-.5f, .9f), z0 = m.Along(.12f).Z, z1 = m.Along(.85f).Z; int n = Math.Clamp((int)((z1 - z0) / r.Range(24, 44)), 2, 6); float l = (z1 - z0) / n * .74f; var d = V(MathF.Cos(tilt), MathF.Sin(tilt), 0); var nn = V(-d.Y, d.X, 0);
                    b.Both(() => { for (int i = 0; i < n; i++) { float z = float.Lerp(z0, z1, (i + .5f) / n), x = m.At(z).W * .7f; if (BlocksLaunch(z, l / 2)) continue; var a = V(x, y, z); b.Beam(Surf.Dark, a, a + d * (h + x * .4f), 3, 3); foreach (float up in new[] { 1f, -1f }) b.With(Shapes.Frame(a + d * (h * .62f + x * .4f), d * up, nn * up, V(0, 0, 1)), () => { b.Block(Surf.Metal, V(0, -.1f, 0), h * .8f, .7f, l, .3f); for (int k = -2; k <= 2; k++) b.Block(Surf.Dark, V(k * h * .15f, .3f, 0), h * .05f, 1, l * .94f, .1f); }); } }); break;
                }
                case "fins":
                {
                    int n = r.Int(1, 2); float h = MathF.Min(q.H * r.Range(.4f, .85f) + 10, 62), cant = r.Range(-.15f, .8f), root = len * r.Range(.14f, .26f); bool both = r.Chance(.5f);
                    b.Both(() => { for (int i = 0; i < n; i++) foreach (float up in both ? [1f, -1f] : new[] { 1f }) { var c = m.Along(.1f + i * .42f); float x = c.W * .7f, y0 = up > 0 ? m.RoofY(c.Z + root * .4f, x) - 3 : c.Bot + c.H * .2f; Vane(Vector3.Normalize(V(h, -cant * h * up, 0)), (V(x, y0, c.Z + root), V(x, y0, c.Z)), (V(x + cant * h, y0 + up * h, c.Z + root * .1f), V(x + cant * h, y0 + up * h, c.Z - root * .35f)), 4, 1.6f, s); b.Beam(Surf.Accent, V(x + cant * h * .75f + 2, y0 + up * h * .75f, c.Z + root * .2f), V(x + cant * h * .75f + 2, y0 + up * h * .75f, c.Z - root * .1f), 1.6f, 3); } }); break;
                }
            }
        }

        /// <summary>A big flat surface: structural blade with armour leaves on both faces, so it does not read as cardboard.</summary>
        private void Vane(Vector3 n, (Vector3 lead, Vector3 trail) root, (Vector3 lead, Vector3 trail) tip, float t0, float t1, ulong seed)
        {
            b.Blade(Surf.Dark, n, (root.lead, root.trail, t0), (tip.lead, tip.trail, t1)); var r = new Rng(seed); int n1 = Math.Max(2, (int)(Vector3.Distance(root.lead, tip.lead) / 16)), n2 = Math.Clamp((int)(Vector3.Distance(root.lead, root.trail) / 18), 1, 4);
            Vector3 At(float u, float v) => Vector3.Lerp(Vector3.Lerp(root.lead, root.trail, v), Vector3.Lerp(tip.lead, tip.trail, v), u);
            for (int i = 0; i < n1; i++) for (int k = 0; k < n2; k++)
            {
                float u0 = (i + .03f) / n1, u1 = (i + .97f) / n1, v0 = float.Lerp(-.02f, 1.02f, (k + .02f) / n2), v1 = float.Lerp(-.02f, 1.02f, (k + .98f) / n2), t = 1.2f + r.Next() * .5f; b.Tint = r.Range(.82f, 1.14f); if (r.Chance(.07f)) continue;
                b.Blade(r.Chance(.08f) ? Surf.Accent : Surf.Hull, n, (At(u0, v0), At(u0, v1), float.Lerp(t0, t1, u0) + t), (At(u1, v0), At(u1, v1), float.Lerp(t0, t1, u1) + t * .8f));
            }
            b.Tint = 1;
        }

        private void Below(Mass m, string kind)
        {
            var r = rng.Fork("belly " + kind); ulong s = r.NextU64(); var q = m.Along(r.Range(.3f, .6f)); float len = m.Deck - m.Z0;
            switch (kind)
            {
                case "keel": { float a = m.Along(r.Range(.04f, .2f)).Z, e = m.Along(r.Range(.45f, .95f)).Z, w = MathF.Min(q.W * r.Range(.4f, .7f), 34), h = q.H * r.Range(.22f, .4f), y = MathF.Min(m.At(a).Bot, m.At(e).Bot) + 3; Slab("keel", Armour with { Bay = .3f }, [[a, w * .8f, y, w * .95f, y - h * .1f, w * .7f, y - h * .7f, w * .35f, y - h * .85f], [a + 12, w * .84f, y, w, y - h * .1f, w * .8f, y - h * .85f, w * .4f, y - h], [e - 30, w * .8f, y, w * .95f, y - h * .1f, w * .74f, y - h * .8f, w * .35f, y - h * .95f], [e, w * .6f, y, w * .7f, y - h * .08f, w * .5f, y - h * .35f, w * .2f, y - h * .42f]], [0]); break; }
                case "blade": { float h = q.H * r.Range(.5f, 1) + 14, root = len * r.Range(.2f, .36f), sweep = r.Range(-.5f, .8f) * h, y = q.Bot + 3; Vane(Vector3.UnitX, (V(0, y, q.Z + root / 2), V(0, y, q.Z - root / 2)), (V(0, y - h, q.Z + root * .2f - sweep), V(0, y - h, q.Z - root * .2f - sweep)), 8, 3.4f, s); b.At(V(0, y - h, q.Z - sweep), () => Pod(s, -root * .36f, root * .36f, 6, 5, false)); break; }
                case "gondola": { float l = len * r.Range(.25f, .5f), w = Math.Clamp(q.W * .5f, 9, 26), h = w * r.Range(.45f, .7f), d = r.Range(8, 20), y = q.Bot - d - h; foreach (float z in new[] { -.3f, .3f }) b.Beam(Surf.Dark, V(0, q.Bot + 4, q.Z + z * l), V(0, y + h * .5f, q.Z + z * l), 7, 14, .2f); b.At(V(0, y, q.Z), () => { Pod(s, -l / 2, l / 2, w, h, false, r.Chance(.5f)); b.Both(() => { for (int i = 0; i < 6; i++) b.Block(Surf.Window, V(w * .97f, 0, l * (-.3f + i * .1f)), .8f, .6f, 2); }); }); break; }
            }
        }

        private void DeckGear(Mass m, Mass lead, string kind, string bridge)
        {
            var r = rng.Fork("deck " + kind); float w = m.Along(.5f).W, size = Math.Clamp(w * .24f, 4, 9); float Free(float t) => m.Along(t).Z;
            // Stay clear of the bridge
            float[] spots = bridge switch { "fore" => [.2f, .38f, .54f], "mid" => [.14f, .28f, .78f, .92f], "twin" => [.42f, .52f], _ => [.52f, .68f, .84f] };
            void Gun(float t, float k) { float z = Free(t); b.At(V(0, m.RoofY(z, 0) - .8f, z), () => { b.Cylinder(Surf.Dark, V(0, -2, 0), V(0, .6f, 0), size * k * .8f, 18); ShipParts.Turret(b, size * k, 2, Surf.Hull); }); ship.Socket("turret", V(0, m.RoofY(z, 0) + 2, z), Vector3.UnitZ, size * k); }
            switch (kind)
            {
                case "guns": foreach (float t in spots) Gun(t, 1); foreach (var h in m.Tops.Where(h => h.Z1 - h.Z0 > 50)) Turrets(h, 1, .45f, size * .55f, float.Lerp(h.Z0, h.Z1, .35f), float.Lerp(h.Z0, h.Z1, .65f)); break;
                case "spinal":
                {
                    // Lies on the roof, or in the slot when the bow leaves one open
                    bool slot = lead.Mirrored; float l = slot ? (lead.Z1 - m.Z1) * r.Range(.6f, 1.05f) + 40 : (m.Z1 - m.Z0) * r.Range(.4f, .6f), z = slot ? m.Z1 - 26 : Free(.5f), y = slot ? m.Ribs[^1].Y(.5f) : new[] { 0, .3f, .6f }.Max(q => m.RoofY(MathF.Min(m.Deck, z + q * l), 0)) + size * .5f, k = size * .24f;
                    b.At(V(0, y, z), () => { b.At(V(0, -size * .35f, 0), () => Pod(r.NextU64(), -size * 2.4f, size * 2.6f, size * 1.05f, size * .95f, false)); foreach (float q in new[] { -1.2f, .2f, 1.5f }) b.Block(Surf.Dark, V(0, -size * .8f, q * size), size * 2.4f, size * 1.3f, size * .5f, size * .15f); b.At(V(0, size * .56f, 0), () => Greebles.Patch(b, r, size * .9f, size * 2.6f, 1.4f)); b.Beam(Surf.Dark, V(0, 0, 4), V(0, 0, l * .45f), k * 3.4f, k * 3, .3f); b.Cylinder(Surf.Metal, V(0, 0, l * .4f), V(0, 0, l), k, 16); b.Cylinder(Surf.Dark, V(0, 0, l * .92f), V(0, 0, l + 4), k * 1.5f, 16); for (int i = 0; i < 4; i++) b.At(V(0, 0, l * (.5f + i * .1f)), () => b.ArcBand(Surf.Dark, k * 1.3f, k * .7f, 2.4f, 0, 360, 14)); ship.Socket("spinal_weapon", V(0, 0, l + 4), Vector3.UnitZ, k * 1.5f); }); Gun(spots[0], .8f); break;
                }
                case "runway":
                {
                    float z0 = Free(bridge == "mid" ? .66f : .4f), z1 = Free(bridge == "fore" ? .62f : .97f), x = r.Pick(-1, 0, 1) * w * .22f, ww = MathF.Min(w * .5f, 20), y = MathF.Max(m.RoofY(z0, x), m.RoofY(z1, x)) + .8f;
                    b.Block(Surf.Hull, V(x, y - 5, (z0 + z1) / 2), ww + 4, 5, z1 - z0, .8f); b.Block(Surf.Dark, V(x, y, (z0 + z1) / 2), ww, .5f, z1 - z0 - 4, .1f); int n = (int)((z1 - z0) / 11); for (int i = 0; i < n; i++) foreach (float e in new[] { -1f, 1f }) b.Block(Surf.LightWhite, V(x + e * ww * .46f, y + .4f, z0 + 6 + i * 11), .6f, .4f, 1.6f); for (int i = 0; i < n; i += 2) b.Block(Surf.Accent, V(x, y + .45f, z0 + 8 + i * 11), .8f, .1f, 7); ship.Socket("landing", V(x, y + .5f, (z0 + z1) / 2), Vector3.UnitY, ww); break;
                }
                case "silos": foreach (float t in spots) { float z = Free(t); b.At(V(0, m.RoofY(z, w * .2f) - 1, z), () => { b.Block(Surf.Hull, Vector3.Zero, w * .7f, 5, 15, 1); for (int i = 0; i < 3; i++) for (int j = 0; j < 4; j++) { b.Block(Surf.Metal, V(w * .2f * (i - 1), 4.8f, (j - 1.5f) * 3.5f), w * .15f, .8f, 2.7f, .2f); } }); ship.Socket("missile", V(0, m.RoofY(z, 0) + 5, z), Vector3.UnitY, w * .3f); } break;
                case "tanks":
                {
                    float q = Math.Clamp(w * .15f, 3, 6), l = q * r.Range(4, 6.5f); int rows = r.Int(1, 2); bool plain = r.Chance(.5f);
                    foreach (float t in spots) { float z = Free(t); b.Both(() => { for (int i = 0; i < rows; i++) { float x = q * 1.25f + i * q * 2.3f, y = m.RoofY(z, x) + q * .35f; if (x + q > m.At(z).W * .72f) break; b.Tank(plain ? Surf.Metal : Surf.Accent, V(x, y, z - l / 2), V(x, y, z + l / 2), q, 20); foreach (float e in new[] { -.28f, .28f }) b.At(V(x, y, z + e * l), () => b.ArcBand(Surf.Dark, q + .1f, .5f, 1.4f, 0, 360, 20)); b.Block(Surf.Dark, V(x, y - q * 1.3f, z), q * 1.7f, q * .8f, l * .8f, .3f); } }); } break;
                }
            }
        }

        private void Livery(Mass m, Mass lead)
        {
            var r = rng.Fork("livery"); var big = m.Tops.MaxBy(h => h.Z1 - h.Z0)!; float g = big.Girth(1, (big.Z0 + big.Z1) / 2), mid = (big.Z0 + big.Z1) / 2, w = MathF.Min(18, (big.Z1 - big.Z0) * .2f);
            b.At(V(m.X, 0, 0), () =>
            {
                if (big.Z1 - big.Z0 > 45) Chevron(big, 1, mid + r.Range(-6, 6), w, w * r.Range(-.9f, .9f));
                var h = m.Tops[^1]; float size = Math.Clamp(g * .26f, 2.2f, 6), z = MathF.Min(h.Z0 + (h.Z1 - h.Z0) * .3f, m.Deck - size * 2); var rib = m.At(z); if (z - size * 2 > h.Z0) Number(h, z, rib.Y(m.Lip + (1 - m.Lip) * .5f), size);
                Aerials(big, big.Z0 + 6, big.Z1 - 6, 5, r.Range(8, 20)); var e = m.Along(.3f); if (m.X == 0) ship.NavLights(V(e.W + .8f, e.Y(m.Lip), e.Z), 1.5f);
            });
        }
    }
}
