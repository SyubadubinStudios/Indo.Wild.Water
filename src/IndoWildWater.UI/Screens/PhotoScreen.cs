using System.Numerics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using IndoWildWater.Game;
using static IndoWildWater.UI.Ui;
using Vector = Avalonia.Vector;

namespace IndoWildWater.UI.Screens;

/// <summary>Everything holds still and the camera is yours.</summary>
public sealed class PhotoScreen : Screen
{
    private Point _grab;
    private Vector2 _from;

    public override Backdrop Backdrop => Backdrop.Run;

    public override void Build()
    {
        Panel field = new() { Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.SizeAll) };
        field.PointerPressed += (_, e) =>
        {
            _grab = e.GetPosition(this);
            _from = Rig.Orbit;
            e.Pointer.Capture(field);
        };
        field.PointerMoved += (_, e) =>
        {
            if (e.Pointer.Captured == field)
            {
                Vector pull = e.GetPosition(this) - _grab;
                Rig.Orbit = _from + new Vector2((float)(-pull.X * 0.006), (float)(pull.Y * 0.004));
            }
        };
        field.PointerReleased += (_, e) => e.Pointer.Capture(null);
        Slider lens = new() { Minimum = 0.35, Maximum = 2.4, Value = Rig.Zoom, Width = 220 };
        lens.ValueChanged += (_, e) => Rig.Zoom = (float)e.NewValue;
        field.PointerWheelChanged += (_, e) => lens.Value -= e.Delta.Y * 0.09;

        Button back = Button("←", Shell.Back, "round dark");
        AutomationProperties.SetName(back, T("menu.back"));
        Border bar = new Border
        {
            Child = Row(18, Text(T("photo.zoom"), "small light").At(HorizontalAlignment.Left, VerticalAlignment.Center), lens.At(HorizontalAlignment.Left, VerticalAlignment.Center), Button(T("photo.save"), Save, "go")),
        }.Styled("plate");
        Content = Layers(field, back.At(HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(24, 22, 0, 0)),
            Column(8, new Border { Child = Text(T("photo.hint"), "small light") }.Styled("plate").At(HorizontalAlignment.Center, VerticalAlignment.Bottom), bar).At(HorizontalAlignment.Center, VerticalAlignment.Bottom, new Thickness(0, 0, 0, 24)));
    }

    private CameraRig Rig => Shell.Session!.Stage.Rig;

    public override void Enter()
    {
        Shell.Session!.Paused = true;
        Shell.Session.Stage.Mode = CameraMode.Photo;
    }

    public override void Leave()
    {
        if (Shell.Session is { } session)
        {
            session.Paused = false;
            session.Stage.Rig.Orbit = Vector2.Zero;
            session.Stage.Rig.Zoom = 1f;
        }
    }

    public override bool Handle(Command command)
    {
        if (command is Command.Back or Command.Pause or Command.Photo)
        {
            Shell.Back();
        }
        else if (command == Command.Accept)
        {
            Save();
        }

        return true;
    }

    private void Save()
    {
        Shell.Audio.Play(Game.Audio.Sound.Shutter);
        try
        {
            using WriteableBitmap? picture = Shell.View.CaptureFrame();
            if (picture is null)
            {
                return;
            }

            Directory.CreateDirectory(Shell.Platform.Pictures);
            string file = Path.Combine(Shell.Platform.Pictures, $"indo-wild-water-{DateTime.Now:yyyyMMdd-HHmmss}.png");
            picture.Save(file, new PngBitmapEncoderOptions());
            Shell.Toast(T("photo.saved", file));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Shell.Toast(T("photo.failed"));
        }
    }
}
