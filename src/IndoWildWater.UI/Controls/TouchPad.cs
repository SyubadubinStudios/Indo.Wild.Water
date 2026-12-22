using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace IndoWildWater.UI.Controls;

/// <summary>Thumbs on glass: a stick that appears where the left one lands, and three buttons under the right one.</summary>
public sealed class TouchPad : Panel
{
    private const double Reach = 62;
    private readonly Pilot _pilot;
    private readonly Border _knob;
    private readonly Border _ring;
    private readonly Canvas _stick = new() { Background = Brushes.Transparent };
    private Point _origin;

    public TouchPad(Pilot pilot)
    {
        _pilot = pilot;
        _ring = new Border { Width = 148, Height = 148, CornerRadius = new CornerRadius(74), Background = Brand.Plate, BorderBrush = Brand.PlateLine, BorderThickness = new Thickness(3), Opacity = 0.7 };
        _knob = new Border { Width = 66, Height = 66, CornerRadius = new CornerRadius(33), Background = Brand.Bands[1], Opacity = 0.85 };
        _stick.Children.Add(_ring);
        _stick.Children.Add(_knob);
        _stick.PointerPressed += (_, e) =>
        {
            _origin = e.GetPosition(_stick);
            e.Pointer.Capture(_stick);
            Move(_origin);
        };
        _stick.PointerMoved += (_, e) =>
        {
            if (e.Pointer.Captured == _stick)
            {
                Move(e.GetPosition(_stick));
            }
        };
        _stick.PointerReleased += (_, _) => Rest();
        _stick.PointerCaptureLost += (_, _) => Rest();
        _stick.SizeChanged += (_, _) => Rest();

        Control buttons = Ui.Layers(
            Round("control.action", 104, Brand.Marigold, Brand.Ink, "▲", on => _pilot.Touch.Action = on).At(HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0, 0, 34, 34)),
            Round("control.brace", 78, Brand.Bands[1], Brand.Ink, "▼", on => _pilot.Touch.Brace = on).At(HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0, 0, 152, 26)),
            Round("control.boost", 78, Brand.Bands[4], Brand.White, "»", on => _pilot.Touch.Boost = on).At(HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0, 0, 30, 152)));
        Children.Add(Ui.Columns("*,*", _stick, buttons));
    }

    private void Move(Point to)
    {
        Vector pull = to - _origin;
        if (pull.Length > Reach)
        {
            pull *= Reach / pull.Length;
        }

        Place(_origin, _origin + pull);
        _pilot.Touch.Steer = Curve(pull.X / Reach);
        _pilot.Touch.Drive = Curve(-pull.Y / Reach);
    }

    /// <summary>A small dead middle, then gently steeper.</summary>
    private static float Curve(double value)
    {
        double size = Math.Clamp((Math.Abs(value) - 0.10) / 0.86, 0, 1);
        return (float)(Math.Sign(value) * Math.Pow(size, 1.25));
    }

    private void Rest()
    {
        _pilot.Touch.Steer = _pilot.Touch.Drive = 0f;
        Point home = new(128, Math.Max(_stick.Bounds.Height - 122, 80));
        Place(home, home);
    }

    private void Place(Point ring, Point knob)
    {
        Canvas.SetLeft(_ring, ring.X - 74);
        Canvas.SetTop(_ring, ring.Y - 74);
        Canvas.SetLeft(_knob, knob.X - 33);
        Canvas.SetTop(_knob, knob.Y - 33);
    }

    private static Border Round(string name, double size, IBrush brush, IBrush ink, string sign, Action<bool> held)
    {
        TextBlock mark = new() { Text = sign, FontSize = size * 0.30, LineHeight = size * 0.36, Foreground = ink, FontWeight = FontWeight.ExtraBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Border button = new() { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = brush, Child = mark, Opacity = 0.86, BorderBrush = Brand.White, BorderThickness = new Thickness(2.5) };
        AutomationProperties.SetName(button, Ui.T(name));
        void Set(bool on)
        {
            held(on);
            button.Opacity = on ? 1 : 0.86;
        }

        button.PointerPressed += (_, e) =>
        {
            e.Pointer.Capture(button);
            Set(true);
        };
        button.PointerReleased += (_, _) => Set(false);
        button.PointerCaptureLost += (_, _) => Set(false);
        return button;
    }
}
