using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace IndoWildWater.UI.Controls;

/// <summary>Twelve drops: what the craft has, and what the fitted change gives or takes.</summary>
public sealed class StatBar : Control
{
    private const int Slots = 12;

    public float Base { get; init; }

    public float Change { get; init; }

    public override void Render(DrawingContext context)
    {
        double step = Bounds.Width / Slots, size = Math.Min(Bounds.Height, step - 3);
        for (int i = 0; i < Slots; i++)
        {
            bool had = i < Base, has = i < Base + Change;
            IBrush brush = had && has ? Brand.Bands[4] : has ? Brand.Marigold : had ? Brand.Soga : Brand.Bands[0];
            Rect box = new(i * step, (Bounds.Height - size) / 2, step - 3, size);
            if (had && !has)
            {
                // Lost, not absent: an empty ring.
                context.DrawRectangle(null, new Pen(brush, 2), box.Deflate(1), size / 2, size / 2);
            }
            else
            {
                context.DrawRectangle(brush, null, box, size / 2, size / 2);
            }
        }
    }
}
