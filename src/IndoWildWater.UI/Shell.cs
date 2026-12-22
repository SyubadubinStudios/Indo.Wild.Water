using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Core.Localization;
using IndoWildWater.Core.Profile;
using IndoWildWater.Game;
using IndoWildWater.Game.Audio;
using IndoWildWater.Game.Stages;
using IndoWildWater.UI.Controls;
using IndoWildWater.UI.Screens;
using ThreeNet;
using ThreeNet.Avalonia;
using Key = Avalonia.Input.Key;
using Stage = IndoWildWater.Core.Profile.Stage;

namespace IndoWildWater.UI;

/// <summary>A page of the game. It lives as long as it is on the stack; its content is rebuilt when the language changes.</summary>
public abstract class Screen : UserControl
{
    protected Shell Shell => Shell.Current!;

    protected PlayerProfile Profile => Shell.Profile;

    /// <summary>Builds or rebuilds the content.</summary>
    public abstract void Build();

    /// <summary>What the 3D view behind this screen shows.</summary>
    public virtual Backdrop Backdrop => Backdrop.None;

    /// <summary>Called when the screen comes to the front, new or uncovered.</summary>
    public virtual void Enter()
    {
    }

    /// <summary>Called when the screen is closed or covered.</summary>
    public virtual void Leave()
    {
    }

    public virtual void Update(float dt)
    {
    }

    /// <summary>Handles a command before the shell does.</summary>
    public virtual bool Handle(Command command) => false;
}

public enum Backdrop
{
    None,
    Showroom,
    Run,
}

/// <summary>
/// The whole game on one control: the 3D view at the bottom, the current screen on top of it, and the loop
/// that drives both.
/// </summary>
public sealed class Shell : Panel
{
    private readonly ThreeNetView _view;
    private readonly ContentControl _host = new();
    private readonly LayoutTransformControl _scaler;
    private readonly Megamendung _tide;
    private readonly TextBlock _loadingText;
    private readonly Panel _loading;
    private readonly Border _toast;
    private readonly TextBlock _toastText;
    private readonly TextBlock _fps;
    private readonly DispatcherTimer _idle;
    private readonly List<Screen> _stack = [];
    private readonly Stopwatch _idleClock = Stopwatch.StartNew();
    private Showroom? _showroom;
    private float _toastLeft;
    private float _loadClock;
    private readonly Pace _pace = new();
    private double _leastScale;
    private QualityLevel _level;
    private bool _attached;
    private GameSession? _shown;
    private bool _judged;
    private bool _asleep;
    private int _starting;

    public Shell(Platform platform)
    {
        Current = this;
        Platform = platform;
        Store = ProfileStore.Default;
        Profile = Store.Load();
        Strings.Language = Profile.Settings.Language;
        Audio = new GameAudio(Profile.Settings);
        Background = Brand.Foam;
        ClipToBounds = true;
        TextElement.SetFontFamily(this, Brand.Text);
        TextElement.SetFontWeight(this, FontWeight.Medium);
        TextElement.SetForeground(this, Brand.Ink);

        _view = new ThreeNetView { IsRendering = false, IsVisible = false, EnableInteraction = false, MaxFramesPerSecond = 120, PipelinedReadback = true };
        _view.Frame += (_, frame) => OnFrame(frame);
        _view.RenderFailed += (_, message) => Problem(message);
        _view.RendererCreated += (_, _) =>
        {
            _attached = false;
            if (!Profile.Welcomed && !_judged && _view.Renderer is { } renderer)
            {
                // Somebody new: start them on a level their machine can carry.
                _judged = true;
                QualityLevel level = Quality.Suggest(renderer.AdapterName, Platform.Touch);
                Dispatcher.UIThread.Post(() => ChangeQuality(level));
            }
        };

        _scaler = new LayoutTransformControl { Child = _host };
        _loadingText = Ui.Text("", "h2 light");
        _tide = new Megamendung { Shape = Megamendung.Billow, Count = 6, Deep = false, Fill = 0.2, Step = 10, Core = Brand.Ink, IsHitTestVisible = false };
        _loading = Ui.Layers(_tide, _loadingText.At(Avalonia.Layout.HorizontalAlignment.Center, Avalonia.Layout.VerticalAlignment.Center));
        _loading.Background = Brand.Foam;
        _loading.IsVisible = false;
        _toastText = Ui.Text("", "h3 light");
        _toast = new Border { Child = _toastText, IsHitTestVisible = false, Opacity = 0, IsVisible = false }.Styled("plate")
            .At(Avalonia.Layout.HorizontalAlignment.Center, Avalonia.Layout.VerticalAlignment.Bottom, new Thickness(0, 0, 0, 34));
        _toast.Background = Brand.Ink;
        _fps = Ui.Text("", "small light figure").At(Avalonia.Layout.HorizontalAlignment.Left, Avalonia.Layout.VerticalAlignment.Bottom, new Thickness(12, 0, 0, 6));
        _fps.IsHitTestVisible = false;
        Children.AddRange([_view, _scaler, _loading, _toast, _fps]);

        _idle = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Input, (_, _) => OnIdle());
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel);
        Focusable = true;
        XYFocus.SetNavigationModes(this, XYFocusNavigationModes.Enabled);
        _level = Profile.Settings.Quality;
    }

    public static Shell? Current { get; private set; }

    /// <summary>False keeps the ornaments still, for tests and for anybody who asked their system for less motion.</summary>
    public static bool Motion { get; set; } = true;

    public Platform Platform { get; }

    public ProfileStore Store { get; }

    public PlayerProfile Profile { get; }

    public GameAudio Audio { get; }

    public Pilot Pilot { get; } = new();

    public GameSession? Session { get; private set; }

    /// <summary>The campaign stage being played, if any.</summary>
    public string? StageId { get; private set; }

    public ThreeNetView View => _view;

    public Showroom? Showroom => _showroom;

    public Screen? Top => _stack.Count > 0 ? _stack[^1] : null;

    public Quality Quality => Quality.Of(_level);

    /// <summary>Frames per second, smoothed.</summary>
    public float FrameRate => 1f / _pace.FrameTime;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _idle.Start();
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            if (top is Window window)
            {
                window.Deactivated += (_, _) => Hold();
            }

            top.BackRequested += (_, back) =>
            {
                back.Handled = true;
                Obey(UI.Command.Back);
            };
        }

        if (_stack.Count == 0)
        {
            Audio.PlayMusic(MusicTheme.Bali);
            Audio.Relax();
            Open(new TitleScreen());
            if (App.StartWith is { } setup)
            {
                Play(Equip(setup));
            }
            else if (!Profile.Welcomed)
            {
                Open(new CharacterScreen(true));
            }
        }

        Focus();
    }

    /// <summary>Nobody is at the controls: let go of everything and open the pause menu.</summary>
    private void Hold()
    {
        Pilot.Release();
        if (Session is { IsReplay: false, Paused: false, Run.Phase: RunPhase.Running or RunPhase.Countdown })
        {
            Top?.Handle(UI.Command.Pause);
        }
    }

    /// <summary>The app went to the background: no drawing, no sound, no battery.</summary>
    public void Sleep()
    {
        Hold();
        _asleep = _view.IsRendering;
        _view.IsRendering = false;
        _idle.Stop();
        Audio.Silence(true);
        Save();
    }

    public void Wake()
    {
        Audio.Silence(false);
        _view.IsRendering |= _asleep;
        _asleep = false;
        _idle.Start();
    }

    /// <summary>
    /// Laid out for 1280 by 740 and scaled from there, so a phone gets the same screens, not smaller type.
    /// Decided while measuring: a scale that changes while arranging leaves the first frame laid out for the old one.
    /// </summary>
    protected override Size MeasureOverride(Size availableSize)
    {
        double scale = Math.Clamp(Math.Min(availableSize.Width / 1280, availableSize.Height / 740), 0.62, 2.4);
        if (_scaler.LayoutTransform is not ScaleTransform now || Math.Abs(now.ScaleX - scale) > 0.004)
        {
            _scaler.LayoutTransform = new ScaleTransform(scale, scale);
        }

        return base.MeasureOverride(availableSize);
    }

    // ------------------------------------------------------------ navigation

    public void Open(Screen screen)
    {
        Top?.Leave();
        screen.Build();
        _stack.Add(screen);
        Show(screen);
    }

    /// <summary>Puts a screen in the place of the current one.</summary>
    public void Replace(Screen screen)
    {
        Top?.Leave();
        if (_stack.Count > 0)
        {
            _stack.RemoveAt(_stack.Count - 1);
        }

        screen.Build();
        _stack.Add(screen);
        Show(screen);
    }

    public void Back()
    {
        if (_stack.Count <= 1)
        {
            return;
        }

        Audio.Play(Sound.Back, 0.5f);
        Top!.Leave();
        _stack.RemoveAt(_stack.Count - 1);
        Top!.Build();
        Show(Top!);
    }

    private void Show(Screen screen)
    {
        _host.Content = screen;
        Set(screen.Backdrop);
        screen.Enter();
        Dispatcher.UIThread.Post(() =>
        {
            if (Top == screen && TopLevel.GetTopLevel(this)?.FocusManager is { } focus && screen.Backdrop != Backdrop.Run)
            {
                // Ready for arrow keys and a controller, without drawing a ring until one is used.
                focus.FindNextElement(NavigationDirection.Next, new FindNextElementOptions { SearchRoot = screen, FocusedElement = screen })?.Focus(NavigationMethod.Unspecified);
            }
        }, DispatcherPriority.Loaded);
    }

    /// <summary>Rebuilds everything that shows text.</summary>
    public void ChangeLanguage(Language language)
    {
        Profile.Settings.Language = language;
        Strings.Language = language;
        Save();
        Top?.Build();
    }

    public void Save()
    {
        Audio.Settings = Profile.Settings;
        if (!Store.Save(Profile))
        {
            Toast(Ui.T("photo.failed"));
        }
    }

    public void Toast(string message)
    {
        _toastText.Text = message;
        _toast.IsVisible = true;
        _toast.Opacity = 1;
        _toastLeft = 3.2f;
    }

    // ------------------------------------------------------------ the 3D view

    private void Set(Backdrop backdrop)
    {
        _attached = false;
        switch (backdrop)
        {
            case Backdrop.None:
                _view.IsRendering = false;
                _view.IsVisible = false;
                break;
            case Backdrop.Showroom:
                _showroom ??= new Showroom(Platform.Assets, Quality.Of(_level));
                // One person on a jetty costs a computer little, so it gets smooth edges at every level. A phone feels it.
                RendererOptions options = Quality.Of(_level).Renderer(_showroom.Air);
                Present(_showroom.Scene, _showroom.Camera, Platform.Touch ? options : options with { MsaaSamples = 4 }, Platform.Touch ? 0.0 : 1.0);
                break;
            case Backdrop.Run when Session is { } session:
                Present(session.Stage.Scene, session.Stage.Camera, Quality.Of(_level).Renderer(session.Stage.Air));
                break;
        }
    }

    private void Present(Scene scene, Node camera, RendererOptions options, double leastScale = 0.0)
    {
        _leastScale = leastScale;
        _pace.Reset();
        if (!_view.RendererOptions.Equals(options))
        {
            _view.RendererOptions = options;
        }

        _view.Camera = camera;
        _view.Scene = scene;
        Rescale();
        _view.IsVisible = true;
        _view.IsRendering = true;
    }

    /// <summary>Picks the resolution of the 3D picture: what the level allows, less what the machine cannot keep up with.</summary>
    private void Rescale()
    {
        Quality quality = Quality.Of(_level);
        double lines = Math.Max(_view.Bounds.Height * (TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0), 1);
        double wanted = Math.Min(Math.Max(quality.RenderScale, _leastScale), Math.Max(quality.MaxLines, _leastScale * 1080) / lines);
        double scale = Math.Round(Math.Max(wanted * (Profile.Settings.AdaptiveResolution ? _pace.Scale : 1f), Math.Min(wanted, quality.MinScale * quality.MaxLines / lines * 0.7)), 2);
        if (Math.Abs(_view.RenderScale - scale) > 0.011)
        {
            _view.RenderScale = scale;
        }
    }

    private void Adapt(float dt)
    {
        if (!_pace.Step(dt, Quality.Of(_level).MinScale) || !Profile.Settings.AdaptiveResolution)
        {
            return;
        }

        Rescale();
    }

    /// <summary>Applies a new graphics level to whatever is on screen.</summary>
    public void ChangeQuality(QualityLevel level)
    {
        Profile.Settings.Quality = level;
        Save();
        if (level == _level)
        {
            return;
        }

        _level = level;
        if (_showroom is { } old)
        {
            // The view lets go of the old scene before it is freed.
            _view.IsRendering = false;
            _view.Scene = null;
            _showroom = null;
            old.Dispose();
            if (Top is { Backdrop: Backdrop.Showroom } top)
            {
                // It is on screen right now: build the new one and dress it again.
                Set(Backdrop.Showroom);
                top.Enter();
            }
        }
    }

    private void Problem(string message)
    {
        Profile.Settings.Quality = QualityLevel.Low;
        _loading.IsVisible = false;
        Toast(message);
    }

    // ------------------------------------------------------------ playing

    /// <summary>Builds an arena in the background and goes there.</summary>
    public async void Play(RunSetup setup, string? stage = null)
    {
        GhostTrack? ghost = Profile.Settings.ShowGhost && setup.Seed == 0 && setup.Mode is GameMode.TimeAttack or GameMode.RiverRace or GameMode.FloodRush
            ? Store.LoadGhost(PlayerProfile.Key(setup.Arena, setup.Mode))
            : null;
        StageId = stage;
        await Load(options => GameSession.Start(setup, options with { Ghost = ghost }), new RunScreen());
    }

    public async void Watch(Recording recording) => await Load(options => GameSession.Replay(recording, options), new ReplayScreen());

    /// <summary>The setup of a run with everything the player has chosen filled in.</summary>
    public RunSetup Equip(RunSetup setup) => setup with
    {
        Handling = Profile.Settings.Handling,
        Upgrade = Profile.Fitted.GetValueOrDefault(setup.Craft, "none"),
        Skills = SkillBook.Effects(Profile.Skills),
    };

    private async Task Load(Func<StageOptions, GameSession> make, Screen screen)
    {
        int ticket = ++_starting;
        _loadingText.Text = Ui.T("run.loading");
        _loading.IsVisible = true;
        _loadClock = 0f;
        _level = Profile.Settings.Quality;
        StageOptions options = new(Platform.Assets, Quality.Of(_level), Profile.Look) { Shake = Profile.Settings.CameraShake };
        try
        {
            GameSession session = await Task.Run(() => make(options));
            if (ticket != _starting)
            {
                session.Dispose();
                return;
            }

            GameSession? old = Session;
            Session = session;
            session.Pace = Profile.Settings.SlowerPace ? 0.8f : 1f;
            session.Stage.Thunder += near => Audio.Play(Sound.Thunder, near, 0.9f + (near * 0.2f));
            Audio.PlayMusic(session.Run.Arena.Music);
            if (Top is RunScreen or ReplayScreen or ResultScreen)
            {
                Replace(screen);
            }
            else
            {
                Open(screen);
            }

            old?.Dispose();
            // The loading picture stays until the first frame is on the screen: see OnFrame.
        }
        catch (Exception error) when (error is ThreeNetException or IOException or ArgumentException or KeyNotFoundException)
        {
            Toast(error.Message);
            if (ticket == _starting)
            {
                _loading.IsVisible = false;
            }
        }
    }

    /// <summary>True until the first frame of an arena is on the screen.</summary>
    public bool IsLoading => _loading.IsVisible;

    /// <summary>Leaves the water and goes back to where the run was started from.</summary>
    public void EndSession()
    {
        GameSession? old = Session;
        Session = null;
        _shown = null;
        StageId = null;
        Audio.Relax();
        while (_stack.Count > 1 && Top is RunScreen or ReplayScreen or ResultScreen or PhotoScreen)
        {
            Top!.Leave();
            _stack.RemoveAt(_stack.Count - 1);
        }

        _view.IsRendering = false;
        _view.Scene = null;
        Top!.Build();
        Show(Top!);
        old?.Dispose();
    }

    // ------------------------------------------------------------ the loop

    private void OnFrame(FrameEventArgs frame)
    {
        float dt = Math.Clamp(frame.DeltaSeconds, 0.0005f, 0.1f);
        float aspect = (float)(_view.Bounds.Width / Math.Max(_view.Bounds.Height, 1));
        Adapt(frame.DeltaSeconds);
        (PlayerInput input, Command commands) = Pilot.Read(dt);
        if (Top?.Backdrop == Backdrop.Run && Session is { } session)
        {
            if (!_attached)
            {
                _attached = true;
                session.Stage.Attach(frame.Renderer);
            }
            else if (_loading.IsVisible && ReferenceEquals(session, _shown))
            {
                _loading.IsVisible = false;
            }

            _shown = session;

            session.Update(dt, input, aspect);
            foreach (GameEvent item in session.Events)
            {
                if (item.Kind is EventKind.Hit or EventKind.Land or EventKind.Wipeout or EventKind.Capsize)
                {
                    Pilot.Rumble(item.Strength);
                }
            }
        }
        else if (_showroom is { } room)
        {
            if (!_attached)
            {
                _attached = true;
                room.Attach(frame.Renderer);
            }

            room.Update(dt, aspect);
        }

        Tick(dt, commands);
        if (Profile.Settings.ShowFps)
        {
            _fps.Text = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{FrameRate:0} FPS  {frame.Renderer.Width}x{frame.Renderer.Height}  {frame.Renderer.Stats.DrawCalls} draws");
        }

        _fps.IsVisible = Profile.Settings.ShowFps;
    }

    /// <summary>Keeps sound, controllers and messages alive while nothing is drawn in 3D.</summary>
    private void OnIdle()
    {
        float dt = Math.Clamp((float)_idleClock.Elapsed.TotalSeconds, 0f, 0.1f);
        _idleClock.Restart();
        if (_loading.IsVisible)
        {
            // The bands widen for as long as it takes, quick at first.
            _loadClock += dt;
            _tide.Step = 10 + ((Bounds.Width / 9) * (1 - Math.Exp(-_loadClock * 0.9)));
        }

        if (_view is { IsRendering: true, IsVisible: true })
        {
            return;
        }

        _fps.IsVisible = false;
        (_, Command commands) = Pilot.Read(dt);
        Tick(dt, commands);
    }

    private void Tick(float dt, Command commands)
    {
        Audio.Update(Top?.Backdrop == Backdrop.Run ? Session : null, dt);
        Top?.Update(dt);
        for (int bit = 1; bit <= (int)UI.Command.Right; bit <<= 1)
        {
            if (((int)commands & bit) != 0)
            {
                Obey((Command)bit);
            }
        }

        if (_toastLeft > 0f)
        {
            _toastLeft -= dt;
            _toast.Opacity = Math.Clamp(_toastLeft * 3f, 0f, 1f);
            _toast.IsVisible = _toastLeft > 0f;
        }
    }

    // ------------------------------------------------------------ keys and controllers

    private void Obey(Command command)
    {
        if (_loading.IsVisible || Top is not { } top || top.Handle(command) || top.Backdrop == Backdrop.Run)
        {
            return;
        }

        if (TopLevel.GetTopLevel(this)?.FocusManager is not { } focus)
        {
            return;
        }

        NavigationDirection? way = command switch
        {
            UI.Command.Up => NavigationDirection.Up,
            UI.Command.Down => NavigationDirection.Down,
            UI.Command.Left => NavigationDirection.Left,
            UI.Command.Right => NavigationDirection.Right,
            _ => null,
        };
        if (way is { } direction)
        {
            focus.FindNextElement(direction, new FindNextElementOptions { SearchRoot = top })?.Focus(NavigationMethod.Directional);
        }
        else if (command == UI.Command.Accept)
        {
            Press(focus.GetFocusedElement());
        }
        else if (command == UI.Command.Back)
        {
            Back();
        }
    }

    private static void Press(IInputElement? element)
    {
        if (element is Button { IsEffectivelyEnabled: true } button)
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        else if (element is ToggleSwitch toggle)
        {
            toggle.IsChecked = toggle.IsChecked != true;
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        bool playing = Top is RunScreen { InMenu: false } or ReplayScreen or PhotoScreen;
        bool typing = e.Source is TextBox;
        if (!typing)
        {
            Pilot.KeyDown(e.Key);
        }

        Command command = e.Key switch
        {
            Key.Escape => playing ? UI.Command.Pause : UI.Command.Back,
            Key.C when playing => UI.Command.Camera,
            Key.P when playing => UI.Command.Photo,
            Key.F11 => UI.Command.None,
            _ => UI.Command.None,
        };
        if (e.Key == Key.F11 && Platform.Fullscreen is { } fullscreen)
        {
            Profile.Settings.Fullscreen = !Profile.Settings.Fullscreen;
            fullscreen(Profile.Settings.Fullscreen);
            Save();
            e.Handled = true;
        }

        if (command != UI.Command.None)
        {
            Obey(command);
            e.Handled = true;
        }
        else if (playing && !typing)
        {
            // Space and arrows steer the boat, not the buttons on top of it.
            e.Handled = true;
        }
    }

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        Pilot.KeyUp(e.Key);
        if (Top is RunScreen { InMenu: false } or ReplayScreen or PhotoScreen)
        {
            e.Handled = true;
        }
    }

    /// <summary>Lets go of everything native, in the order it was made.</summary>
    public void Shutdown()
    {
        _idle.Stop();
        Store.Save(Profile);
        _view.IsRendering = false;
        _view.Scene = null;
        Session?.Dispose();
        Session = null;
        _showroom?.Dispose();
        _showroom = null;
        Pilot.Dispose();
        Audio.Dispose();
    }
}
