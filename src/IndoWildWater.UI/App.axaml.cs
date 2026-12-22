using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Game;

namespace IndoWildWater.UI;

/// <summary>What differs between a computer and a phone.</summary>
public sealed record Platform
{
    public required IAssetSource Assets { get; init; }

    /// <summary>Where photographs go.</summary>
    public required string Pictures { get; init; }

    /// <summary>Show buttons on the screen from the start.</summary>
    public bool Touch { get; init; }

    /// <summary>Ends the program, or null where that is the system's business.</summary>
    public Action? Quit { get; set; }

    public Action<bool>? Fullscreen { get; set; }
}

public partial class App : Application
{
    /// <summary>Set by the head before the application starts.</summary>
    public static Platform? Platform { get; set; }

    /// <summary>A run to begin with instead of the title, for development.</summary>
    public static RunSetup? StartWith { get; set; }

    /// <summary>Reads "arena:mode:craft".</summary>
    public static RunSetup? Parse(string? text) =>
        text?.Split(':') is [string arena, string mode, string craft] && ArenaCatalog.All.Any(a => a.Id == arena) && Enum.TryParse(mode, true, out GameMode chosen)
            ? new RunSetup { Arena = arena, Mode = chosen, Craft = craft }
            : null;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        Platform platform = Platform ??= Desktop();
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Shell shell = new(platform);
            Window window = new()
            {
                Title = "Indo Wild Water", Width = 1360, Height = 800, MinWidth = 960, MinHeight = 560,
                Background = Brand.Foam, Content = shell, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            };
            if (platform.Assets.Has("art/icon.png"))
            {
                window.Icon = new WindowIcon(new MemoryStream(platform.Assets.Read("art/icon.png")));
            }

            if (window.Screens.Primary is { } screen)
            {
                // On a small screen the whole of it is needed anyway.
                Size room = new(screen.WorkingArea.Width / screen.Scaling, screen.WorkingArea.Height / screen.Scaling);
                if (room.Width < window.Width + 40 || room.Height < window.Height + 60)
                {
                    window.Width = Math.Max(room.Width * 0.9, window.MinWidth);
                    window.Height = Math.Max((room.Height * 0.9) - 30, window.MinHeight);
                    window.WindowState = WindowState.Maximized;
                }
            }

            platform.Quit = window.Close;
            platform.Fullscreen = full => window.WindowState = full ? WindowState.FullScreen : WindowState.Normal;
            window.Closed += (_, _) => shell.Shutdown();
            window.Opened += (_, _) =>
            {
                if (shell.Profile.Settings.Fullscreen)
                {
                    platform.Fullscreen(true);
                }
            };
            desktop.MainWindow = window;
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime single)
        {
            single.MainView = new Shell(platform);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static Platform Desktop() => new()
    {
        Assets = FolderAssets.Locate(),
        Pictures = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures, Environment.SpecialFolderOption.Create), "Indo Wild Water"),
    };
}
