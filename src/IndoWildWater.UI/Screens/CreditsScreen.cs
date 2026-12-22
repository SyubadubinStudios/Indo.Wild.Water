using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using IndoWildWater.Core.Localization;
using IndoWildWater.UI.Controls;
using static IndoWildWater.UI.Ui;

namespace IndoWildWater.UI.Screens;

public sealed class CreditsScreen : Screen
{
    public override void Build()
    {
        TextBlock credit = Text(Strings.Credit, "h1 light");
        credit.TextAlignment = TextAlignment.Center;
        credit.MaxWidth = 600;
        credit.FontSize = 26;
        credit.LineHeight = 34;
        TextBlock[] rest =
        [
            Text(T("credits.engine"), "light"), Text(T("credits.audio"), "light"), Text("Unbounded · Plus Jakarta Sans (SIL Open Font License 1.1)", "light"),
            Text(T("credits.fiction"), "small light"), Text(T("credits.safety"), "small light"),
        ];
        StackPanel words = Column(12, [credit.Pad(0, 0, 0, 14), .. rest]);
        foreach (TextBlock line in rest)
        {
            line.TextAlignment = TextAlignment.Center;
            line.MaxWidth = 560;
        }

        words.HorizontalAlignment = HorizontalAlignment.Center;
        words.VerticalAlignment = VerticalAlignment.Center;
        Megamendung cloud = new() { Shape = Megamendung.Billow, Count = 6, Step = 30, Fill = 0.92, Middle = new Point(0.5, 0.5), Core = Brand.Ink, Breathes = true, Unfolds = true };
        Content = Layers(cloud, words, Heading(T("menu.credits")).At(HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(24, 22, 0, 0)));
    }
}
