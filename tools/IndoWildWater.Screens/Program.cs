using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Localization;
using IndoWildWater.Core.Profile;
using IndoWildWater.Game;
using IndoWildWater.UI;
using IndoWildWater.UI.Screens;

// Photographs the screens of the game without a window, on a profile of its own.
//
//   IndoWildWater.Screens out=folder only=title,arena,run lang=en size=1360x800 touch=1 play=citarik:RiverRace:raft at=14 quality=Medium look=male
//
// The profile is read from a temporary folder, so the player's own is never touched.

Dictionary<string, string> options = args.Select(a => a.Split('=', 2)).Where(a => a.Length == 2).ToDictionary(a => a[0], a => a[1], StringComparer.OrdinalIgnoreCase);
string folder = options.GetValueOrDefault("out", "screens");
string[] only = options.GetValueOrDefault("only", "title,character,arena,story,challenge,garage,skills,settings,credits,run,pause,photo,result").Split(',');
int[] size = [.. options.GetValueOrDefault("size", "1360x800").Split('x').Select(int.Parse)];
string suffix = options.GetValueOrDefault("suffix", "");
Directory.CreateDirectory(folder);

bool male = options.GetValueOrDefault("look") == "male";
string home = Path.Combine(Path.GetTempPath(), "iww-screens-" + Environment.ProcessId);
ProfileStore.DefaultFolder = home;
ProfileStore store = ProfileStore.Default;
PlayerProfile profile = new()
{
    Name = male ? "Bima" : "Nadia", Look = (male ? PlayerLook.Bima : PlayerLook.Nadia) with { Hair = options.GetValueOrDefault("hair", male ? "short" : "long") }, Welcomed = !only.Contains("welcome"), Experience = 5200, EcoPoints = 220,
    Skills = { ["balance"] = 2, ["paddle"] = 1, ["rescue"] = 3, ["discovery"] = 1 },
    Fitted = { ["shortboard"] = "carbon" },
    Stages = { "bali1", "bali2", "bali3", "jabar1" },
};
profile.Records[PlayerProfile.Key("uluwatu", GameMode.FreeSurf)] = new Record(18450, 312f, Medal.Gold);
profile.Records[PlayerProfile.Key("citarik", GameMode.RiverRace)] = new Record(6200, 171.4f, Medal.Silver);
profile.Settings.Quality = Enum.Parse<QualityLevel>(options.GetValueOrDefault("quality", "Low"), true);
profile.Settings.Language = options.GetValueOrDefault("lang", "id") == "en" ? Language.English : Language.Indonesian;
profile.Settings.AdaptiveResolution = false;
(profile.Settings.MasterVolume, profile.Settings.ShowFps) = (0f, false);
store.Save(profile);

App.Platform = new Platform { Assets = FolderAssets.Locate(), Pictures = Path.Combine(home, "pictures"), Touch = options.ContainsKey("touch"), Quit = () => { }, Fullscreen = _ => { } };
Shell.Motion = false;
AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
Shell shell = new(App.Platform);
Window window = new() { Width = size[0], Height = size[1], Content = shell };
window.Show();
Pump(0.4f);

if (only.Contains("welcome"))
{
    // What somebody new sees first.
    Pump(1.5f);
    Shoot("welcome");
}

if (only.Contains("title"))
{
    Shoot("title");
}

Page("character", () => new CharacterScreen(false), 1.2f);
Page("portrait", () => new CharacterScreen(false), 0.4f, () => shell.Showroom!.Near = 1f);
Page("arena", () => new ArenaScreen(), 0.5f);
Page("story", () => new StoryScreen(), 0.3f);
Page("challenge", () => new ChallengeScreen(), 0.6f);
Page("garage", () => new GarageScreen(), 1.2f);
Page("skills", () => new SkillScreen(), 0.3f);
Page("settings", () => new SettingsScreen(), 0.3f);
Page("credits", () => new CreditsScreen(), 0.3f);

if (only.Intersect(["run", "pause", "photo", "result", "loading"]).Any())
{
    string[] play = options.GetValueOrDefault("play", "citarik:RiverRace:raft").Split(':');
    float at = float.Parse(options.GetValueOrDefault("at", "14"), System.Globalization.CultureInfo.InvariantCulture);
    shell.Play(shell.Equip(new RunSetup { Arena = play[0], Mode = Enum.Parse<GameMode>(play[1], true), Craft = play[2] }));
    Pump(0.5f);
    Shot("loading");
    Stopwatch wait = Stopwatch.StartNew();
    while ((shell.Top is not RunScreen || shell.IsLoading) && wait.Elapsed.TotalSeconds < 40)
    {
        Pump(0.1f);
    }

    GameSession session = shell.Session ?? throw new InvalidOperationException("The arena did not open.");
    session.Skip(MathF.Max(at - 1f, 0f), new Autopilot(session.Run).Drive);
    Pump(1.2f);
    Shot("run");
    if (only.Contains("photo"))
    {
        shell.Open(new PhotoScreen());
        Pump(0.6f);
        Shot("photo");
        shell.Back();
        Pump(0.2f);
    }

    shell.Top!.Handle(Command.Pause);
    Pump(0.4f);
    Shot("pause");
    shell.Top!.Handle(Command.Pause);
    if (only.Contains("result"))
    {
        Autopilot pilot = new(session.Run);
        for (int i = 0; i < 400 && session.Run.Phase == RunPhase.Running; i++)
        {
            session.Skip(1f, pilot.Drive);
            if (i == 90 && session.Run is SurfRun surf)
            {
                surf.Leave();
            }
        }

        shell.Replace(new ResultScreen());
        Pump(0.8f);
        Shot("result");
    }
}

shell.Shutdown();
window.Close();
if (Directory.Exists(home) && home.Contains("iww-screens-"))
{
    Directory.Delete(home, true);
}

return;

void Page(string name, Func<Screen> make, float settle, Action? then = null)
{
    if (!only.Contains(name))
    {
        return;
    }

    shell.Open(make());
    Pump(settle);
    if (then is not null)
    {
        then();
        Pump(3f);
    }

    Shoot(name);
    shell.Back();
    Pump(0.1f);
}

void Shot(string name)
{
    if (only.Contains(name))
    {
        Shoot(name);
    }
}

void Shoot(string name)
{
    // Taking the picture drains the queue, and a running 3D loop refills it on every tick: hold the loop meanwhile.
    bool live = shell.View.IsRendering;
    shell.View.IsRendering = false;
    using WriteableBitmap? frame = window.CaptureRenderedFrame();
    shell.View.IsRendering = live;
    string file = Path.Combine(folder, name + suffix + ".png");
    frame?.Save(file, new PngBitmapEncoderOptions());
    Console.WriteLine(file);
}

// Lets timers, background work and the 3D loop run for a while. A real message loop with an end, because
// draining the queue never finishes once a frame takes longer than the render timer's interval.
void Pump(float seconds)
{
    DispatcherFrame frame = new();
    Stopwatch watch = Stopwatch.StartNew();
    DispatcherTimer end = new(TimeSpan.FromMilliseconds(10), DispatcherPriority.Send, (_, _) => frame.Continue = watch.Elapsed.TotalSeconds < seconds);
    end.Start();
    Dispatcher.UIThread.PushFrame(frame);
    end.Stop();
}
