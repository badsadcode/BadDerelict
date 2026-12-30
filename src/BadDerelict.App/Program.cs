using System.Globalization;
using Avalonia;

namespace BadDerelict.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // The window is in English and recipes use decimal points, whatever the PC is set to
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}
