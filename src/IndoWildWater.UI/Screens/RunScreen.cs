using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using IndoWildWater.Core.Gameplay;
using IndoWildWater.Game;
using IndoWildWater.UI.Controls;
using static IndoWildWater.UI.Ui;

namespace IndoWildWater.UI.Screens;

/// <summary>On the water.</summary>
public sealed class RunScreen : Screen
{
    private static readonly CameraMode[] Views = [CameraMode.Chase, CameraMode.Close, CameraMode.Drone, CameraMode.FirstPerson];
    private Hud? _hud;
    private Panel? _menu;
    private Button? _resume;
    private TouchPad? _pad;
    private float _over;
    private int _view;

    public override Backdrop Backdrop => Backdrop.Run;

    /// <summary>The pause menu is open, so keys belong to it.</summary>
    public bool InMenu => _menu?.IsVisible == true;

    public override void Build()
    {
        GameSession session = Shell.Session!;
        bool touch = Shell.Platform.Touch;
        _hud = new Hud(session, Shell.Pilot, touch);
        _pad = touch ? new TouchPad(Shell.Pilot) : null;

        bool free = session.Run is SurfRun && session.Run.Standings.Count == 0 && session.Run.TimeLeft is null;
        _resume = Button(T("run.resume"), () => Pause(false), "go");
        StackPanel choices = Column(10,
            Text(T("run.pause"), "h1"),
            Text($"{session.Run.Arena.Name} · {Core.Localization.Strings.Mode(session.Run.Setup.Mode)}", "soft"),
            _resume.Pad(0, 12, 0, 0),
            free ? Button(T("run.finishsession"), Finish) : null,
            Button(T("run.photo"), Photo),
            Button(T("run.restart"), () => Shell.Play(session.Run.Setup, Shell.StageId)),
            Button(T("run.leave"), Shell.EndSession));
        foreach (Control choice in choices.Children.OfType<Button>())
        {
            choice.HorizontalAlignment = HorizontalAlignment.Stretch;
        }

        choices.Width = 330;
        Border card = new Border { Child = choices, Padding = new Thickness(34, 28), Background = Brand.Foam, CornerRadius = new CornerRadius(34) };
        Border rim = new() { Child = card, Background = Brand.Bands[2], CornerRadius = new CornerRadius(44), Padding = new Thickness(11) };
        Border outer = new() { Child = rim, Background = Brand.Bands[4], CornerRadius = new CornerRadius(54), Padding = new Thickness(11) };
        _menu = new Panel { Background = Brand.Solid("#66062A35"), IsVisible = session.Paused };
        _menu.Children.Add(outer.At(HorizontalAlignment.Center, VerticalAlignment.Center));

        Button pause = Button("II", () => Pause(true), "round dark");
        pause.Focusable = false;
        AutomationProperties.SetName(pause, T("control.pause"));
        pause.IsVisible = touch;
        pause.At(HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, 22, 24, 0));
        Button view = Button("◉", () => Handle(Command.Camera), "round dark");
        view.Focusable = false;
        AutomationProperties.SetName(view, T("control.camera"));
        view.IsVisible = touch;
        view.At(HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, 22, 96, 0));

        Panel page = new();
        page.Children.Add(_hud);
        if (_pad is not null)
        {
            page.Children.Add(_pad);
        }

        page.Children.Add(pause);
        page.Children.Add(view);
        page.Children.Add(_menu);
        Content = page;
    }

    public override void Enter()
    {
        Shell.Session!.Paused = InMenu;
        Shell.Session.Stage.Mode = Views[_view];
        Shell.Focus();
    }

    public override void Leave() => Shell.Pilot.Release();

    public override void Update(float dt)
    {
        if (Shell.Session is not { } session)
        {
            return;
        }

        _hud?.Update(dt);
        if (session.Run.Phase is RunPhase.Finished or RunPhase.Failed)
        {
            // A moment to see how it ended.
            _over += dt;
            session.Stage.Mode = CameraMode.Cinematic;
            if (_over > 3.2f)
            {
                Shell.Replace(new ResultScreen());
            }
        }
    }

    public override bool Handle(Command command)
    {
        switch (command)
        {
            case Command.Pause:
                Pause(!InMenu);
                return true;
            case Command.Back:
                Pause(!InMenu);
                return true;
            case Command.Camera when !InMenu:
                _view = (_view + 1) % Views.Length;
                Shell.Session!.Stage.Mode = Views[_view];
                Shell.Session.Stage.Rig.Reset();
                return true;
            case Command.Photo when !InMenu:
                Photo();
                return true;
            case Command.Accept or Command.Up or Command.Down when InMenu:
                return Walk(command);
            default:
                return !InMenu;
        }
    }

    /// <summary>The controller in the pause menu; the shell leaves runs alone.</summary>
    private bool Walk(Command command)
    {
        if (TopLevel.GetTopLevel(this)?.FocusManager is not { } focus)
        {
            return true;
        }

        if (command == Command.Accept)
        {
            (focus.GetFocusedElement() as Button)?.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        }
        else
        {
            focus.FindNextElement(command == Command.Up ? NavigationDirection.Up : NavigationDirection.Down, new FindNextElementOptions { SearchRoot = _menu })?.Focus(NavigationMethod.Directional);
        }

        return true;
    }

    private void Pause(bool pause)
    {
        if (Shell.Session is not { } session || session.Run.Phase is RunPhase.Finished or RunPhase.Failed)
        {
            return;
        }

        _menu!.IsVisible = pause;
        session.Paused = pause;
        Shell.Pilot.Release();
        if (pause)
        {
            _resume!.Focus();
        }
        else
        {
            Shell.Focus();
        }
    }

    private void Photo()
    {
        _menu!.IsVisible = false;
        Shell.Open(new PhotoScreen());
    }

    private void Finish()
    {
        Pause(false);
        (Shell.Session!.Run as SurfRun)?.Leave();
    }
}
