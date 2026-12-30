using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using BadDerelict.Core;
using BadDerelict.Core.Families;
using BadDerelict.Core.Interiors;
using BadDerelict.Viewport;

namespace BadDerelict.App;

/// <summary>The panel on the left: which ship, which seed, in or out. Every change leads to <see cref="Choose"/> and a new ship.</summary>
public sealed partial class MainWindow : Window
{
    private const string SeedDecides = "Seed decides";
    private readonly StartOptions start; private ShipRecipe wanted; private bool building, filling;

    /// <summary>A list entry for a room; ships with many cabins number them.</summary>
    private sealed record RoomEntry(Room Room, string Text) { public override string ToString() => Text; }

    public MainWindow() : this(StartOptions.Parse([])) { } // for the designer

    public MainWindow(StartOptions options)
    {
        InitializeComponent(); start = options; wanted = options.Recipe;
        Yard.ItemsSource = Family.All.Select(f => f.Name).ToList(); Class.ItemsSource = Enum.GetNames<ShipClass>();
        Yard.SelectionChanged += (_, _) => { if (!filling) Choose(Plain with { Family = Family.All[Yard.SelectedIndex].Key }); };
        Class.SelectionChanged += (_, _) => { if (!filling) Choose(Plain with { Class = (ShipClass)Class.SelectedIndex }); };
        Design.SelectionChanged += (_, _) => { if (!filling && Design.SelectedItem is string d) Choose(Plain with { Design = d == SeedDecides ? null : d }); };
        Previous.Click += (_, _) => Step(-1); Next.Click += (_, _) => Step(1); Surprise.Click += (_, _) => Choose(wanted with { Seed = (ulong)Random.Shared.Next(1, 1_000_000) });
        Seed.KeyDown += (_, e) => { if (e.Key == Key.Enter) { TypedSeed(); e.Handled = true; } }; Seed.LostFocus += (_, _) => TypedSeed();
        Walk.Click += (_, _) => { if (View.Inside) View.StepOut(); else View.StepIn(); };
        Rooms.SelectionChanged += (_, _) => { if (!filling && Rooms.SelectedItem is RoomEntry r) { View.StepIn(r.Room); filling = true; Rooms.SelectedItem = null; filling = false; } };
        Gate.IsCheckedChanged += (_, _) => { View.GateOpen = Gate.IsChecked == true; Gate.Content = Gate.IsChecked == true ? "Close hangar doors" : "Open hangar doors"; };
        Ramp.IsCheckedChanged += (_, _) => { View.RampLowered = Ramp.IsChecked == true; Ramp.Content = Ramp.IsChecked == true ? "Raise ramp" : "Lower ramp"; };
        Launch.IsCheckedChanged += (_, _) => { View.PodsLaunched = Launch.IsChecked == true; Launch.Content = Launch.IsChecked == true ? "Call escape pods back" : "Launch escape pods"; };
        CarDoors.IsCheckedChanged += (_, _) => { View.DoorsOpen = CarDoors.IsChecked == true; CarDoors.Content = CarDoors.IsChecked == true ? "Close doors" : "Open doors"; };
        Roll.IsCheckedChanged += (_, _) => { View.Rolling = Roll.IsChecked == true; Roll.Content = Roll.IsChecked == true ? "Stop wheels" : "Roll wheels"; };
        // To the left is positive, but a slider to the left should steer left
        Steer.ValueChanged += (_, e) => View.Drive = View.Drive with { Steer = -(float)e.NewValue }; Bounce.ValueChanged += (_, e) => View.Drive = View.Drive with { Bounce = -(float)e.NewValue };
        Craft.IsCheckedChanged += (_, _) => { if (!filling) Choose(wanted with { WithDropship = Craft.IsChecked == true }); }; Pods.IsCheckedChanged += (_, _) => { if (!filling) Choose(wanted with { WithPods = Pods.IsChecked == true }); };
        AddHandler(KeyDownEvent, (_, e) => { if (e.Key is Key.PageUp or Key.PageDown) { Step(e.Key == Key.PageUp ? -1 : 1); e.Handled = true; } }, RoutingStrategies.Tunnel);
        View.InsideChanged += ShowState; View.LookingChanged += ShowState; View.Failed += Fail; View.ShotTaken += Close;
        View.PlaceChanged += (room, ride) => { RoomName.Text = Capital(room); RoomNote.IsVisible = room != null; RideText.Text = ride; RideNote.IsVisible = ride != null; };
        RoomNote.IsVisible = RideNote.IsVisible = false; ShowState(); Opened += (_, _) => Choose(wanted);
    }

    /// <summary>What is wanted, without the choices that only make sense for the present design.</summary>
    private ShipRecipe Plain => wanted with { Design = null, Parts = null, WithDropship = false, WithPods = false };
    private static string Capital(string? kind) => string.IsNullOrEmpty(kind) ? "" : char.ToUpperInvariant(kind[0]) + kind[1..];
    private string Thing => wanted.Class == ShipClass.Vehicle ? "vehicle" : "ship";
    private void Step(int by) { if (by > 0 || wanted.Seed > 0) Choose(wanted with { Seed = by > 0 ? wanted.Seed + 1 : wanted.Seed - 1 }); }
    private void TypedSeed() { if (ulong.TryParse(Seed.Text, out ulong s)) { if (s != wanted.Seed) Choose(wanted with { Seed = s }); } else Seed.Text = wanted.Seed.ToString(); }

    /// <summary>Builds a ship in the background. Asked again meanwhile, it skips to the latest wish.</summary>
    private async void Choose(ShipRecipe recipe)
    {
        wanted = recipe; ShowChoice(); if (building) return; building = true; Busy.IsVisible = true;
        try
        {
            while (true)
            {
                var now = wanted; BusyText.Text = $"Building the {Thing}…";
                try { var scene = await Task.Run(() => new ShipScene(now)); if (now == wanted) Show(scene); }
                catch (Exception e) { if (now == wanted) { Fail(e.Message); return; } }
                if (now == wanted) break;
            }
            Busy.IsVisible = false;
        }
        finally { building = false; }
    }

    private void Fail(string message) { BusyText.Text = message; Busy.IsVisible = true; if (start.Shot != null) { Console.Error.WriteLine(message); Environment.Exit(1); } }

    /// <summary>Makes the lists say what is wanted.</summary>
    private void ShowChoice()
    {
        filling = true; var family = Family.Find(wanted.Family); var designs = family.Designs(wanted.Class).ToList();
        Yard.SelectedIndex = Family.All.ToList().FindIndex(f => f.Key == wanted.Family); Class.SelectedIndex = (int)wanted.Class; Seed.Text = wanted.Seed.ToString();
        Design.ItemsSource = designs.Prepend(SeedDecides).ToList(); Design.SelectedItem = wanted.Design ?? SeedDecides; Design.IsVisible = DesignLabel.IsVisible = designs.Count > 0;
        Extras.IsVisible = wanted.Design == Family.Mothership; Craft.IsChecked = wanted.WithDropship; Pods.IsChecked = wanted.WithPods; filling = false;
    }

    private void Show(ShipScene scene)
    {
        Gate.IsChecked = Ramp.IsChecked = Launch.IsChecked = CarDoors.IsChecked = Roll.IsChecked = false; Steer.Value = Bounce.Value = 0; View.Show(scene); var ship = scene.Ship; var m = ship.Interior;
        ShipName.Text = ship.Name; Facts.Text = $"{(m?.IsVehicle == true ? $"{scene.Size.Z:0.0}" : $"{scene.Size.Z:0}")} m long, {(m is null ? "no rooms" : m.IsVehicle ? $"{m.Crew} seats, {m.Wheels.Count} wheels" : $"{m.Rooms.Count} rooms")}, {scene.Triangles / 1000f:0} thousand triangles";
        PartsPart.IsVisible = ship.Parts.Count > 0; PartsList.Text = string.Join("\n", ship.Parts.Select(p => $"{Capital(p.Key)}: {p.Value}"));
        Gate.IsVisible = m?.Movers.Any(v => v.Kind == "hangar_door") == true; Ramp.IsVisible = m?.Ramps.Count > 0; Launch.IsVisible = m?.Pods.Count > 0; if (m?.DockTaken == true) Ramp.IsChecked = true;
        GearPart.IsVisible = m?.IsVehicle == true; filling = true; Rooms.ItemsSource = m is null ? null : Entries(m); filling = false; ShowState();
        if (start.Walk && !started) if (m?.IsVehicle == true && start.Room == "seat") View.SitDown(); else View.StepIn(start.Room is { } kind ? m?.Rooms.FirstOrDefault(r => r.Kind == kind || r.Name == kind) : null);
        if (start.Gate && !started) Gate.IsChecked = true; if (start.Ramp && !started) Ramp.IsChecked = true; if (start.Launch && !started) Launch.IsChecked = true; if (m?.IsVehicle == true && !started) { CarDoors.IsChecked = start.Doors; Steer.Value = -start.Drive.Steer; Bounce.Value = -start.Drive.Bounce; }
        if (start.Shot is { } file && !started) View.TakeShot(file); started = true;
    }
    private bool started;

    private static List<RoomEntry> Entries(InteriorModel m)
    {
        var rooms = m.Rooms.Where(r => m.Lifts.All(l => l.Room != r.Id) && m.Doors.Any(d => d.A == r.Id || d.B == r.Id)).ToList(); var several = rooms.GroupBy(r => r.Kind).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(); var count = new Dictionary<string, int>();
        return rooms.OrderBy(r => r.Kind).ThenBy(r => r.Id).Select(r => new RoomEntry(r, Capital(r.Kind) + (several.Contains(r.Kind) ? $" {count[r.Kind] = count.GetValueOrDefault(r.Kind) + 1}" : ""))).ToList();
    }

    /// <summary>What can be done right now, in words.</summary>
    private void ShowState()
    {
        bool rooms = View.Explorer != null, car = View.Scene?.Ship.Interior?.IsVehicle == true; Walk.IsEnabled = rooms; Walk.Content = car ? View.Inside ? "Back to the overview" : "Walk up to it" : View.Inside ? "Leave the ship" : "Walk inside"; RoomsPart.IsVisible = rooms && !car; Dot.IsVisible = View.Looking;
        WalkNote.IsVisible = View.Scene != null && !rooms;
        WalkNote.Text = Family.Find(wanted.Family).IsAssembled(View.Scene?.Ship.Recipe.Design) ? "This ship is too narrow for rooms. About one warship seed in four has them." : "This design has no rooms yet.";
        Keys.Text = !View.Inside ? "Drag to turn, right-drag to move, wheel to zoom, double-click to centre"
            : View.Looking ? "WASD to walk, Shift to run, Esc to free the mouse" : MouseLook.Supported ? "Click to look around with the mouse, WASD to walk, Esc to leave" : "Drag to look around, WASD to walk, Esc to leave";
    }
}
