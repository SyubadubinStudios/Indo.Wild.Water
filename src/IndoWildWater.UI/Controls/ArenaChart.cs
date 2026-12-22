using System.Collections.Concurrent;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using IndoWildWater.Core.Arenas;
using IndoWildWater.Core.Localization;
using IndoWildWater.Core.Water;
using ThreeNet.Effects;
using Vector = Avalonia.Vector;

namespace IndoWildWater.UI.Controls;

/// <summary>
/// What a surf report shows: the wave in section, from first swell to barrel, or the river from above with its rapids
/// and drops. Both are drawn from the numbers the simulation runs on.
/// </summary>
public sealed class ArenaChart : Control
{
    private static readonly ConcurrentDictionary<(string, int), RiverCourse> Courses = new();
    private ArenaDefinition? _arena;
    private RiverCourse? _course;
    private int _seed;

    public ArenaChart()
    {
        IsHitTestVisible = false;
        MinHeight = 90;
    }

    /// <summary>Chart on a dark ground.</summary>
    public bool OnDark { get; set; }

    /// <summary>Where a craft is along the river, 0..1, or negative for nowhere.</summary>
    public float Marker { get; set; } = -1f;

    public void Show(ArenaDefinition arena, int seed)
    {
        seed = seed == 0 ? arena.Seed : seed;
        if (_arena == arena && _seed == seed)
        {
            return;
        }

        (_arena, _seed, _course) = (arena, seed, null);
        if (arena.River is { } river)
        {
            if (Courses.TryGetValue((arena.Id, seed), out _course))
            {
                InvalidateVisual();
                return;
            }

            // Laying out a kilometre of river takes a few frames; the list keeps scrolling meanwhile.
            Task.Run(() =>
            {
                RiverCourse course = Courses.GetOrAdd((arena.Id, seed), _ => new RiverCourse(river, seed));
                Dispatcher.UIThread.Post(() =>
                {
                    if (_arena == arena && _seed == seed)
                    {
                        _course = course;
                        InvalidateVisual();
                    }
                });
            });
        }

        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if (_arena?.Surf is { } surf)
        {
            DrawWave(context, surf);
        }
        else if (_course is { } course)
        {
            DrawRiver(context, course);
        }
    }

    private void DrawWave(DrawingContext context, SurfShape surf)
    {
        BreakingWave wave = new() { Height = surf.Height, NominalHeight = surf.Height, BreakX = 0f, Peel = 1f, PhaseLength = 1f, WindowMin = -100f, WindowMax = 100f, CrestZ = 0f };
        double width = Bounds.Width, height = Bounds.Height;
        double ground = height - 20;
        double scale = Math.Min((height - 34) / (surf.Height * 1.12), (width - 60) / (surf.Height * 5.2));
        double origin = width * 0.50;
        IBrush ink = OnDark ? Brand.White : Brand.Ink;

        // The same wave at six moments, one inside the other: that is what a megamendung looks like, too.
        ReadOnlySpan<float> phases = [-1.4f, -0.7f, -0.25f, 0.02f, 0.18f, 0.34f];
        Span<Vector2> points = stackalloc Vector2[BreakingWave.ProfilePoints];
        for (int p = 0; p < phases.Length; p++)
        {
            wave.Profile(-phases[p], points);
            StreamGeometry shape = new();
            using (StreamGeometryContext draw = shape.Open())
            {
                Point At(Vector2 v) => new(origin + (v.X * scale), ground - (v.Y * scale));
                draw.BeginFigure(new Point(Math.Max(0, At(points[0]).X), ground), true);
                draw.LineTo(At(points[0]));
                for (int i = 0; i < points.Length - 1; i++)
                {
                    Vector2 a = points[Math.Max(i - 1, 0)], b = points[i], c = points[i + 1], d = points[Math.Min(i + 2, points.Length - 1)];
                    draw.CubicBezierTo(At(b + ((c - a) / 6f)), At(c - ((d - b) / 6f)), At(c));
                }

                draw.LineTo(new Point(At(points[^1]).X, ground));
                draw.EndFigure(true);
            }

            context.DrawGeometry(Brand.Bands[Math.Min(p + (OnDark ? 0 : 0), 6)], new Pen(Brand.White, 1.2), shape);
        }

        // Somebody 1.7 m tall, for scale: the only way a wave height means anything.
        double person = 1.7 * scale, x = width - 34;
        context.DrawRectangle(ink, null, new Rect(x - (person * 0.10), ground - (person * 0.80), person * 0.20, person * 0.80), person * 0.09, person * 0.09);
        context.DrawEllipse(ink, null, new Point(x, ground - (person * 0.90)), person * 0.095, person * 0.10);
        context.DrawLine(new Pen(ink, 1.4), new Point(0, ground + 0.7), new Point(width, ground + 0.7));

        double top = ground - (surf.Height * scale);
        Pen thin = new(ink, 1.2, new DashStyle([2, 3], 0));
        context.DrawLine(thin, new Point(42, top), new Point(origin, top));
        Label(context, $"{surf.Height.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} m", new Point(0, top - 8), ink, 13);
        Label(context, "1.7 m", new Point(x - 18, ground + 3), ink, 11);
    }

    private void DrawRiver(DrawingContext context, RiverCourse course)
    {
        // Turned so that the way from start to finish runs across the chart.
        Vector3 start = course.CenterAt(0f), end = course.CenterAt(course.Length);
        float angle = MathF.Atan2(end.Z - start.Z, end.X - start.X);
        (float sin, float cos) = MathF.SinCos(-angle);
        int count = Math.Max(24, (int)(course.Length / 9f));
        Point[] line = new Point[count + 1];
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        for (int i = 0; i <= count; i++)
        {
            Vector3 at = course.CenterAt(course.Length * i / count) - start;
            Point p = new((at.X * cos) - (at.Z * sin), (at.X * sin) + (at.Z * cos));
            line[i] = p;
            (minX, minY, maxX, maxY) = (Math.Min(minX, p.X), Math.Min(minY, p.Y), Math.Max(maxX, p.X), Math.Max(maxY, p.Y));
        }

        const double margin = 20;
        double scale = Math.Min((Bounds.Width - (margin * 2)) / Math.Max(maxX - minX, 1), (Bounds.Height - (margin * 2)) / Math.Max(maxY - minY, 1));
        double left = (Bounds.Width - ((maxX - minX) * scale)) / 2, up = (Bounds.Height - ((maxY - minY) * scale)) / 2;
        for (int i = 0; i <= count; i++)
        {
            line[i] = new Point(left + ((line[i].X - minX) * scale), up + ((line[i].Y - minY) * scale));
        }

        PolylineGeometry path = new(line, false);
        double wide = Math.Clamp(course.Shape.HalfWidth * 2 * scale, 4, 16);
        Pen Band(IBrush brush, double extra) => new(brush, wide + extra, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        for (int b = 3; b >= 1; b--)
        {
            context.DrawGeometry(null, Band(Brand.White, (b * 9) + 2.4), path);
            context.DrawGeometry(null, Band(Brand.Bands[OnDark ? 6 - b : 3 - b], b * 9), path);
        }

        context.DrawGeometry(null, Band(Brand.Bands[OnDark ? 2 : 4], 0), path);

        Point Along(float s) => line[Math.Clamp((int)(s / course.Length * count), 0, count)];
        foreach (Rapid rapid in course.Rapids)
        {
            int from = Math.Clamp((int)(rapid.Start / course.Length * count), 0, count - 1), to = Math.Clamp((int)(rapid.End / course.Length * count) + 1, from + 1, count);
            context.DrawGeometry(null, new Pen(Brand.White, wide * 0.65, new DashStyle([0.5, 0.7], 0)), new PolylineGeometry(line[from..(to + 1)], false));
        }

        IBrush ink = OnDark ? Brand.White : Brand.Ink;
        foreach (Drop drop in course.Drops)
        {
            Point at = Along(drop.At), next = Along(MathF.Min(drop.At + 14f, course.Length));
            Vector across = new Vector(-(next.Y - at.Y), next.X - at.X);
            across = across.Length > 0.01 ? across / across.Length * ((wide * 0.5) + 8) : new Vector(0, 12);
            context.DrawLine(new Pen(Brand.Soga, 3.5, lineCap: PenLineCap.Round), at - across, at + across);
        }

        if (Marker < 0f)
        {
            // On the map in the corner of a run, the only marigold dot is the player.
            context.DrawEllipse(Brand.Marigold, new Pen(ink, 2), line[0], 6, 6);
        }

        context.DrawEllipse(Brand.White, new Pen(ink, 2.4), line[^1], 6, 6);
        if (Marker >= 0f)
        {
            context.DrawEllipse(Brand.Marigold, new Pen(Brand.Ink, 2.4), line[Math.Clamp((int)(Marker * count), 0, count)], 7.5, 7.5);
        }
    }

    internal static void Label(DrawingContext context, string text, Point at, IBrush brush, double size, FontWeight weight = FontWeight.Bold)
    {
        FormattedText line = new(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Brand.Text, FontStyle.Normal, weight), size, brush);
        context.DrawText(line, at);
    }

    /// <summary>One line that says what the drawing shows, for the report under it.</summary>
    public static string Describe(ArenaDefinition arena) => arena.Surf is { } surf
        ? $"{Strings.Get("arena.waveheight")} {surf.Height.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} m"
        : $"{Strings.Get("arena.length")} {arena.River!.Length:0} m";
}
