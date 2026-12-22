using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace IndoWildWater.UI.Controls;

/// <summary>Speed in the middle, adrenaline as megamendung bands around it: each full band is a fifth of the boost.</summary>
public sealed class AdrenalineGauge : Control
{
    private const int Rings = 5;
    private const double From = 150, Sweep = 240;
    private float _value = -1f;
    private int _speed = -1;
    private bool _boosting;

    public AdrenalineGauge()
    {
        Width = 178;
        Height = 160;
        IsHitTestVisible = false;
    }

    public void Show(float adrenaline, float metresPerSecond, bool boosting)
    {
        int speed = (int)MathF.Round(metresPerSecond * 3.6f);
        if (MathF.Abs(adrenaline - _value) < 0.004f && speed == _speed && boosting == _boosting)
        {
            return;
        }

        (_value, _speed, _boosting) = (adrenaline, speed, boosting);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        Point middle = new(Bounds.Width / 2, Bounds.Height * 0.55);
        double inner = 38, step = 9.2;
        context.DrawEllipse(Brand.Plate, null, middle, inner + (Rings * step) + 5, inner + (Rings * step) + 5);
        for (int i = 0; i < Rings; i++)
        {
            double radius = inner + (step * (i + 0.5));
            double part = Math.Clamp((_value * Rings) - i, 0, 1);
            context.DrawGeometry(null, new Pen(Brand.PlateLine, 5.5, lineCap: PenLineCap.Round), Arc(middle, radius, 1));
            if (part > 0.01)
            {
                IBrush brush = _boosting ? Brand.White : _value > 0.995f ? Brand.Marigold : Brand.Bands[Math.Max(3 - i, 0)];
                context.DrawGeometry(null, new Pen(brush, 5.5, lineCap: PenLineCap.Round), Arc(middle, radius, part));
            }
        }

        FormattedText number = new(Math.Max(_speed, 0).ToString(System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(Brand.Display, FontStyle.Normal, FontWeight.ExtraBold), 26, Brand.White);
        context.DrawText(number, new Point(middle.X - (number.Width / 2), middle.Y - (number.Height / 2) - 5));
        FormattedText unit = new("km/h", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Brand.Text, FontStyle.Normal, FontWeight.Bold), 11, Brand.Bands[1]);
        context.DrawText(unit, new Point(middle.X - (unit.Width / 2), middle.Y + 12));
    }

    private static StreamGeometry Arc(Point middle, double radius, double part)
    {
        Point On(double degrees)
        {
            (double sin, double cos) = Math.SinCos(degrees * Math.PI / 180);
            return new Point(middle.X + (cos * radius), middle.Y + (sin * radius));
        }

        StreamGeometry arc = new();
        using StreamGeometryContext draw = arc.Open();
        draw.BeginFigure(On(From), false);
        draw.ArcTo(On(From + (Sweep * part)), new Size(radius, radius), 0, Sweep * part > 180, SweepDirection.Clockwise);
        draw.EndFigure(false);
        return arc;
    }
}
