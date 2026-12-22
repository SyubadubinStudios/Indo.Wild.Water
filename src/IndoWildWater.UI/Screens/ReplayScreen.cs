using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using IndoWildWater.Game;
using static IndoWildWater.UI.Ui;

namespace IndoWildWater.UI.Screens;

/// <summary>The run once more, from the bank, the air and the water.</summary>
public sealed class ReplayScreen : Screen
{
    private static readonly CameraMode[] Views = [CameraMode.Cinematic, CameraMode.Drone, CameraMode.Close, CameraMode.Chase, CameraMode.FirstPerson];
    private int _view;
    private bool _slow;

    public override Backdrop Backdrop => Backdrop.Run;

    public override void Build()
    {
        Control bar = Wrap(8,
        [
            Button(T("replay.camera"), Turn, "dark"), Button(T("replay.slow"), Slow, "dark"), Button(T("run.photo"), () => Shell.Open(new PhotoScreen()), "dark"), Button(T("run.leave"), Shell.EndSession, "dark"),
        ]);
        Content = Layers(new Border { Child = Text(T("run.replay"), "h2 light") }.Styled("plate").At(HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(24, 22, 0, 0)),
            bar.At(HorizontalAlignment.Center, VerticalAlignment.Bottom, new Thickness(0, 0, 0, 26)));
    }

    public override void Enter()
    {
        Shell.Session!.Paused = false;
        Shell.Session.Stage.Mode = Views[_view];
    }

    public override void Update(float dt)
    {
        if (Shell.Session is { ReplayEnded: true })
        {
            Shell.EndSession();
        }
    }

    private void Turn()
    {
        _view = (_view + 1) % Views.Length;
        Shell.Session!.Stage.Mode = Views[_view];
        Shell.Session.Stage.Rig.Reset();
    }

    private void Slow()
    {
        _slow = !_slow;
        Shell.Session!.Pace = _slow ? 0.3f : 1f;
    }

    public override bool Handle(Command command)
    {
        switch (command)
        {
            case Command.Back or Command.Pause:
                Shell.EndSession();
                break;
            case Command.Camera:
                Turn();
                break;
            case Command.Accept:
                Slow();
                break;
            case Command.Photo:
                Shell.Open(new PhotoScreen());
                break;
        }

        return true;
    }
}
