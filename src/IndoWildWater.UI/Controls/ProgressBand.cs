using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace IndoWildWater.UI.Controls;

/// <summary>A bar that fills in contour steps.</summary>
public sealed class ProgressBand : Control
{
    private double _value;

    public ProgressBand() => IsHitTestVisible = false;

    public double Value
    {
        get => _value;
        set
        {
            value = Math.Clamp(double.IsFinite(value) ? value : 0, 0, 1);
            if (Math.Abs(value - _value) > 0.002)
            {
                _value = value;
                InvalidateVisual();
            }
        }
    }

    public IBrush Ground { get; set; } = Brand.Bands[0];

    /// <summary>One colour for the filled part instead of the bands.</summary>
    public IBrush? Fill { get; set; }

    public override void Render(DrawingContext context)
    {
        Rect all = new(Bounds.Size);
        double radius = all.Height / 2;
        context.DrawRectangle(Ground, null, all, radius, radius);
        if (_value <= 0)
        {
            return;
        }

        using (context.PushClip(new RoundedRect(all, radius)))
        {
            double width = all.Width * _value;
            if (Fill is { } fill)
            {
                context.DrawRectangle(fill, null, new Rect(0, 0, width, all.Height), radius, radius);
                return;
            }

            for (int i = 0; i < 4; i++)
            {
                double w = width * (1 - (i * 0.22));
                context.DrawRectangle(Brand.Bands[2 + i], null, new Rect(-radius, 0, w + radius, all.Height), radius, radius);
            }
        }
    }
}
