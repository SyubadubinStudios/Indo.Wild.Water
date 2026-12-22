using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using IndoWildWater.Core.Localization;
using IndoWildWater.Core.Profile;
using IndoWildWater.Game;
using IndoWildWater.UI;
using IndoWildWater.UI.Screens;
using Screen = IndoWildWater.UI.Screen;

namespace IndoWildWater.Tests;

/// <summary>The screens, laid out for real but without a window.</summary>
public sealed class UiTests
{
    private static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(UiTests));

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    public static TheoryData<double, double, bool, Language> Devices => new()
    {
        { 1366, 738, false, Language.Indonesian },
        { 1088, 605, false, Language.English },
        { 1920, 1050, false, Language.Indonesian },
        { 2560, 1080, false, Language.English },
        { 915, 412, true, Language.Indonesian },
        { 800, 360, true, Language.English },
        { 1280, 800, true, Language.English },
    };

    /// <summary>
    /// Whatever can be pressed must be on the screen, or inside something that scrolls. A window, a small laptop,
    /// a wide monitor, two phones and a tablet.
    /// </summary>
    [Theory]
    [MemberData(nameof(Devices))]
    public Task EveryButtonIsWithinReach(double width, double height, bool touch, Language language) => With(width, height, touch, true, (shell, window) =>
    {
        shell.ChangeLanguage(language);
        List<string> lost = [];
        Screen[] screens = [new CharacterScreen(true), new CharacterScreen(false), new ArenaScreen(), new StoryScreen(), new ChallengeScreen(), new GarageScreen(), new SkillScreen(), new SettingsScreen(), new CreditsScreen()];
        Check(shell.Top!);
        foreach (Screen screen in screens)
        {
            shell.Open(screen);
            // Only the layout is of interest, and a 3D loop would keep the dispatcher busy.
            shell.View.IsRendering = false;
            Check(screen);
        }

        Assert.True(lost.Count == 0, string.Join(Environment.NewLine, lost));

        void Check(Screen screen)
        {
            window.UpdateLayout();
            Rect whole = new Rect(window.ClientSize).Inflate(1.5);
            foreach (Button button in screen.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.FindAncestorOfType<ScrollViewer>() is null && b is not RepeatButton))
            {
                Matrix to = button.TransformToVisual(window) ?? throw new InvalidOperationException("not in the window");
                Rect at = new Rect(button.Bounds.Size).TransformToAABB(to);
                if (!whole.Contains(at) || at.Width < 8)
                {
                    lost.Add($"{screen.GetType().Name}: \"{button.Content as string ?? button.GetType().Name}\" at {at}");
                }
            }
        }
    });

    /// <summary>The first start picks a graphics level while the jetty is on screen; the jetty must survive that.</summary>
    [Fact]
    public Task TheJettySurvivesANewGraphicsLevel() => With(1366, 738, false, false, (shell, window) =>
    {
        Assert.IsType<CharacterScreen>(shell.Top);
        Assert.NotNull(shell.Showroom);
        Showroom before = shell.Showroom;
        shell.ChangeQuality(QualityLevel.Low);
        Assert.NotNull(shell.Showroom);
        Assert.NotSame(before, shell.Showroom);
        Assert.Same(shell.Showroom.Scene, shell.View.Scene);
        Assert.True(shell.View.IsRendering, "the picture stands still");
        shell.View.IsRendering = false;
    }, QualityLevel.Medium);

    /// <summary>Everything can be reached without a mouse.</summary>
    [Fact]
    public Task KeysOpenAScreenAndComeBack() => With(1366, 738, false, true, (shell, window) =>
    {
        Assert.IsType<TitleScreen>(shell.Top);
        window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        window.KeyRelease(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Assert.IsNotType<TitleScreen>(shell.Top);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Assert.IsType<TitleScreen>(shell.Top);
    });

    /// <summary>
    /// A machine that needs <paramref name="cost"/> milliseconds at full size, behind a 60 Hz display that only ever
    /// shows whole refreshes: the resolution must settle where it holds the refresh, and near the best it can.
    /// </summary>
    [Theory]
    [InlineData(9f, 0.99f, 1f)]
    [InlineData(24f, 0.62f, 0.86f)]
    [InlineData(40f, 0.45f, 0.66f)]
    [InlineData(62f, 0.45f, 0.52f)]
    public void TheResolutionSettlesWhereTheDisplayIsMet(float cost, float least, float most)
    {
        Pace pace = new();
        const float refresh = 1f / 60f;
        int late = 0, frames = 0;
        float sum = 0f;
        for (float time = 0f; time < 120f;)
        {
            float work = (2f + ((cost - 2f) * pace.Scale * pace.Scale)) / 1000f;
            float dt = MathF.Ceiling(work / refresh) * refresh;
            time += dt;
            pace.Step(dt, 0.45f);
            if (time > 30f)
            {
                frames++;
                late += dt > refresh * 1.5f ? 1 : 0;
                sum += pace.Scale;
            }
        }

        Assert.InRange(sum / frames, least, most);
        Assert.True(late < frames * 0.08f, $"{late} of {frames} frames came late");
    }

    /// <summary>When something other than the pixels is slow, the picture must not go soft for nothing.</summary>
    [Fact]
    public void TheResolutionStaysWhenItIsNotTheProblem()
    {
        Pace pace = new();
        float sum = 0f;
        int frames = 0;
        for (float time = 0f; time < 120f; frames++)
        {
            // Every other frame is late, at any resolution.
            float dt = frames % 2 == 0 ? 1f / 60f : 1f / 30f;
            time += dt;
            pace.Step(dt, 0.45f);
            sum += pace.Scale;
        }

        Assert.True(sum / frames > 0.8f, $"{sum / frames:0.00} on average");
    }

    /// <summary>A hiccup now and then is no reason either.</summary>
    [Fact]
    public void TheResolutionIgnoresTheOddLateFrame()
    {
        Pace pace = new();
        for (int i = 0; i < 6000; i++)
        {
            pace.Step(i % 10 == 0 ? 1f / 30f : 1f / 60f, 0.45f);
            Assert.Equal(1f, pace.Scale);
        }
    }

    private static Task With(double width, double height, bool touch, bool welcomed, Action<Shell, Window> test, QualityLevel level = QualityLevel.Low) => Session.Dispatch(() =>
    {
        string home = Path.Combine(Path.GetTempPath(), "iww-ui-tests-" + Guid.NewGuid().ToString("N"));
        ProfileStore.DefaultFolder = home;
        PlayerProfile profile = new() { Welcomed = welcomed };
        (profile.Settings.MasterVolume, profile.Settings.Quality) = (0f, level);
        ProfileStore.Default.Save(profile);
        App.Platform = new Platform { Assets = FolderAssets.Locate(), Pictures = home, Touch = touch, Quit = () => { }, Fullscreen = _ => { } };
        Shell.Motion = false;
        Shell shell = new(App.Platform);
        Window window = new() { Width = width, Height = height, Content = shell };
        try
        {
            window.Show();
            test(shell, window);
        }
        finally
        {
            shell.View.IsRendering = false;
            shell.Shutdown();
            window.Close();
            Directory.Delete(home, true);
        }
    }, CancellationToken.None);
}
