using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace IndoWildWater.UI.Controls;

/// <summary>
/// The signature of the game: a cloud of rounded lobes with even contour bands around it, as on batik
/// megamendung. The innermost cloud can hold a picture.
/// </summary>
/// <remarks>
/// A band is the same set of lobes, each grown by the same distance. The union of grown circles is exactly
/// the offset of the outline, so the contours stay parallel at any size without any path arithmetic.
/// </remarks>
public sealed class Megamendung : Control
{
    /// <summary>x, y, half width, half height. In units of the cloud's height, from its middle.</summary>
    public readonly record struct Lobe(double X, double Y, double W, double H);

    public static readonly StyledProperty<double> SpreadProperty = AvaloniaProperty.Register<Megamendung, double>(nameof(Spread), 1.0);
    public static readonly StyledProperty<IImage?> PictureProperty = AvaloniaProperty.Register<Megamendung, IImage?>(nameof(Picture));
    public static readonly StyledProperty<double> StepProperty = AvaloniaProperty.Register<Megamendung, double>(nameof(Step), 26.0);

    /// <summary>The big cloud of the title screen.</summary>
    public static readonly Lobe[] Billow =
    [
        new(0.02, 0.04, 0.52, 0.30), new(-0.34, 0.10, 0.24, 0.20), new(-0.16, -0.20, 0.26, 0.24), new(0.18, -0.24, 0.30, 0.25),
        new(0.44, -0.02, 0.26, 0.24), new(0.30, 0.24, 0.34, 0.16), new(-0.14, 0.27, 0.30, 0.13), new(0.72, 0.16, 0.20, 0.11), new(-0.60, 0.19, 0.14, 0.09),
    ];

    /// <summary>A long low bank, for a header.</summary>
    public static readonly Lobe[] Bank =
    [
        new(0.0, 0.05, 0.92, 0.33), new(-0.52, -0.12, 0.34, 0.27), new(0.05, -0.18, 0.42, 0.28), new(0.60, -0.08, 0.36, 0.28), new(0.98, 0.14, 0.24, 0.16), new(-0.98, 0.16, 0.24, 0.15),
    ];

    /// <summary>A drop of cloud, for a medal.</summary>
    public static readonly Lobe[] Puff = [new(0, 0.02, 0.30, 0.30), new(-0.20, 0.10, 0.20, 0.18), new(0.21, 0.09, 0.20, 0.19), new(0.02, -0.17, 0.21, 0.19)];

    private readonly DispatcherTimer _timer;
    private double _clock;
    private DateTime _last;

    static Megamendung()
    {
        AffectsRender<Megamendung>(SpreadProperty, PictureProperty, StepProperty);
    }

    public Megamendung()
    {
        IsHitTestVisible = false;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(40), DispatcherPriority.Background, (_, _) => Breathe());
        _timer.Stop();
    }

    public Lobe[] Shape { get; set; } = Billow;

    /// <summary>How many contours, at most seven.</summary>
    public int Count { get; set; } = 6;

    /// <summary>Height of the innermost cloud as a part of the control.</summary>
    public double Fill { get; set; } = 0.62;

    /// <summary>Where the middle of the cloud sits, 0..1.</summary>
    public Point Middle { get; set; } = new(0.5, 0.5);

    /// <summary>The bands rise and fall like a tide.</summary>
    public bool Breathes { get; set; }

    /// <summary>Rolls the bands out when the control appears.</summary>
    public bool Unfolds { get; set; }

    /// <summary>Darkest outside instead of lightest.</summary>
    public bool Deep { get; set; }

    /// <summary>What fills the innermost cloud when there is no picture.</summary>
    public IBrush? Core { get; set; }

    /// <summary>1 shows the bands at full width, 0 folds them under the cloud.</summary>
    public double Spread
    {
        get => GetValue(SpreadProperty);
        set => SetValue(SpreadProperty, value);
    }

    public IImage? Picture
    {
        get => GetValue(PictureProperty);
        set => SetValue(PictureProperty, value);
    }

    public double Step
    {
        get => GetValue(StepProperty);
        set => SetValue(StepProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if ((Breathes || Unfolds) && Shell.Motion)
        {
            _clock = 0;
            _last = DateTime.UtcNow;
            _timer.Start();
        }
        else
        {
            _clock = 100;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
    }

    private void Breathe()
    {
        DateTime now = DateTime.UtcNow;
        _clock += Math.Min((now - _last).TotalSeconds, 0.1);
        _last = now;
        if (!Breathes && _clock > 1.4)
        {
            _timer.Stop();
        }

        if (IsEffectivelyVisible)
        {
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        double unit = Bounds.Height * Fill;
        if (unit <= 4)
        {
            return;
        }

        Point middle = new(Bounds.Width * Middle.X, Bounds.Height * Middle.Y);
        using DrawingContext.PushedState clip = context.PushClip(new Rect(Bounds.Size));
        for (int band = Count; band >= 1; band--)
        {
            // Outer bands start later: the motif opens from the middle.
            double open = Unfolds ? Ease((_clock - ((band - 1) * 0.07)) / 0.75) : 1.0;
            double breath = Breathes ? Math.Sin((_clock * 0.55) - (band * 0.6)) * 0.10 * Step * band : 0.0;
            double grow = (band * Step * Spread * open) + breath;
            int tone = Math.Clamp(Deep ? band : Count - band, 0, 6);
            // Batik draws every contour with a line of bare cloth.
            Paint(context, Brand.White, middle, unit, grow + 1.6);
            Paint(context, Brand.Bands[tone], middle, unit, grow);
        }

        if (Picture is { } picture)
        {
            Geometry cloud = Outline(middle, unit, 0);
            using (context.PushGeometryClip(cloud))
            {
                Rect box = cloud.Bounds;
                double scale = Math.Max(box.Width / picture.Size.Width, box.Height / picture.Size.Height);
                Size size = picture.Size * scale;
                context.DrawImage(picture, new Rect(picture.Size), new Rect(box.Center.X - (size.Width / 2), box.Center.Y - (size.Height / 2), size.Width, size.Height));
            }
        }
        else if (Core is { } core)
        {
            Paint(context, core, middle, unit, 0);
        }
    }

    private static double Ease(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return 1 - Math.Pow(1 - t, 3);
    }

    private void Paint(DrawingContext context, IBrush brush, Point middle, double unit, double grow)
    {
        foreach (Lobe lobe in Shape)
        {
            Rect box = Box(lobe, middle, unit, grow);
            double radius = Math.Min(box.Width, box.Height) / 2;
            context.DrawRectangle(brush, null, box, radius, radius);
        }
    }

    private GeometryGroup Outline(Point middle, double unit, double grow)
    {
        GeometryGroup group = new() { FillRule = FillRule.NonZero };
        foreach (Lobe lobe in Shape)
        {
            Rect box = Box(lobe, middle, unit, grow);
            double radius = Math.Min(box.Width, box.Height) / 2;
            group.Children.Add(new RectangleGeometry(box, radius, radius));
        }

        return group;
    }

    private static Rect Box(Lobe lobe, Point middle, double unit, double grow)
    {
        double w = (lobe.W * unit) + grow, h = (lobe.H * unit) + grow;
        return new Rect(middle.X + (lobe.X * unit) - w, middle.Y + (lobe.Y * unit) - h, w * 2, h * 2);
    }
}
