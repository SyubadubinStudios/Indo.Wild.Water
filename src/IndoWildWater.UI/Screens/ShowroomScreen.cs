using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace IndoWildWater.UI.Screens;

/// <summary>A panel on the left and the jetty on the right, which can be turned by dragging.</summary>
public abstract class ShowroomScreen : Screen
{
    private double _grab;
    private float _from;
    private float _turn;

    public override Backdrop Backdrop => Backdrop.Showroom;

    /// <summary>The panel, and what stands under the subject on the right.</summary>
    protected void Compose(Control panel, double width, Control? foot = null)
    {
        Panel stage = new() { Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.SizeWestEast) };
        stage.PointerPressed += (_, e) =>
        {
            _grab = e.GetPosition(this).X;
            _from = _turn;
            e.Pointer.Capture(stage);
        };
        stage.PointerMoved += (_, e) =>
        {
            if (e.Pointer.Captured == stage && Shell.Showroom is { } room)
            {
                room.Turn = _turn = _from + (float)((e.GetPosition(this).X - _grab) * 0.011);
            }
        };
        stage.PointerReleased += (_, e) => e.Pointer.Capture(null);
        stage.PointerWheelChanged += (_, e) =>
        {
            if (Shell.Showroom is { } room)
            {
                room.Near = Math.Clamp(room.Near + ((float)e.Delta.Y * 0.2f), 0f, 1f);
            }
        };
        if (foot is not null)
        {
            stage.Children.Add(foot.At(HorizontalAlignment.Center, VerticalAlignment.Bottom, new Thickness(0, 0, 0, 30)));
        }

        Border sheet = new() { Background = Brand.Foam, Child = panel, CornerRadius = new CornerRadius(0, 44, 44, 0), ClipToBounds = true };
        Border rim = new() { Background = Brand.Bands[1], CornerRadius = new CornerRadius(0, 52, 52, 0), Child = sheet, Padding = new Thickness(0, 0, 12, 0) };
        Border outer = new() { Background = Brand.Bands[3], CornerRadius = new CornerRadius(0, 60, 60, 0), Child = rim, Padding = new Thickness(0, 0, 12, 0) };
        Content = Ui.Columns($"{width.ToString(System.Globalization.CultureInfo.InvariantCulture)},*", outer, stage);
    }
}
