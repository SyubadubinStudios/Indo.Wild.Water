using System.Runtime.InteropServices;
using Avalonia;
using IndoWildWater.Core.Profile;
using IndoWildWater.UI;

namespace IndoWildWater.Desktop;

/// <summary>
/// Windows, macOS and Linux. Options for development: <c>--profile folder</c> keeps the progress somewhere else,
/// <c>--play arena:mode:craft</c> goes straight to the water, <c>--bench seconds</c> measures frames there and quits.
/// </summary>
internal static class Program
{
    private static double _bench;

    [STAThread]
    public static void Main(string[] args)
    {
        for (int i = 0; i + 1 < args.Length; i++)
        {
            switch (args[i])
            {
                case "--profile":
                    ProfileStore.DefaultFolder = Path.GetFullPath(args[i + 1]);
                    break;
                case "--bench" when double.TryParse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture, out double seconds):
                    _bench = seconds;
                    break;
                case "--play":
                    App.StartWith = App.Parse(args[i + 1]);
                    break;
            }
        }

        if (OperatingSystem.IsWindows())
        {
            // Windows wakes a sleeping thread on a grid of 15.6 ms unless asked for better, and Avalonia's frame loop
            // sleeps between frames: every frame that just misses the grid is shown a whole step later.
            _ = BeginTimerPeriod(1);
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static extern uint BeginTimerPeriod(uint milliseconds);

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace()
        // Not the default order. ANGLE draws the interface with Direct3D 11 while Three.Net draws the water with
        // Direct3D 12, and on an Intel UHD 620 the two kept waiting for each other: 3 frames a second, against a
        // steady 60 with OpenGL (measured with --bench).
        .With(new Win32PlatformOptions
        {
            RenderingMode = [Win32RenderingMode.Wgl, Win32RenderingMode.AngleEgl, Win32RenderingMode.Software],
        })
        .AfterSetup(builder =>
        {
            if (_bench > 0)
            {
                Bench.Start(_bench, line =>
                {
                    Console.WriteLine(line);
                    Shell.Current?.Platform.Quit?.Invoke();
                });
            }
        });
}
