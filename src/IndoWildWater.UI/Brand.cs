using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using IndoWildWater.Core.Profile;
using IndoWildWater.Game;

namespace IndoWildWater.UI;

/// <summary>
/// Colours and faces. The seven blues are the bands of a megamendung, the cloud motif of Cirebon batik:
/// always the same hue, one step darker per contour. Marigold means "go" and nothing else.
/// </summary>
public static class Brand
{
    public static readonly Color[] BandColors =
    [
        Color.Parse("#CFEAE6"), Color.Parse("#A3D8D3"), Color.Parse("#66BDBF"), Color.Parse("#2F97A3"), Color.Parse("#157284"), Color.Parse("#0C5163"), Color.Parse("#07303B"),
    ];

    public static readonly IBrush[] Bands = [.. BandColors.Select(c => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(c))];

    public static readonly IBrush Foam = Solid("#E9F5F1");
    public static readonly IBrush Paper = Solid("#F8FCFB");
    public static readonly IBrush Ink = Bands[6];
    public static readonly IBrush SoftInk = Solid("#3E6671");
    public static readonly IBrush Marigold = Solid("#F5A81C");
    public static readonly IBrush Soga = Solid("#A63D24");
    public static readonly IBrush Plate = Solid("#A8062A35");
    public static readonly IBrush PlateLine = Solid("#40CFEAE6");
    public static readonly IBrush White = Solid("#F2FBF8");
    public static readonly IBrush Bronze = Solid("#B5723A");
    public static readonly IBrush Silver = Solid("#9DB2B8");

    public static readonly FontFamily Display = new("avares://IndoWildWater.UI/Assets/Fonts#Unbounded");
    public static readonly FontFamily Text = new("avares://IndoWildWater.UI/Assets/Fonts#Plus Jakarta Sans");

    /// <summary>Digits of one width, so a running clock stands still.</summary>
    public static readonly FontFeatureCollection Figures = [FontFeature.Parse("tnum")];

    private static readonly Dictionary<string, Bitmap?> Pictures = [];

    public static IBrush Solid(string color) => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.Parse(color));

    public static IBrush Of(Swatch swatch) => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.FromRgb(swatch.R, swatch.G, swatch.B));

    public static IBrush Of(Core.Gameplay.Medal medal) => medal switch
    {
        Core.Gameplay.Medal.Gold => Marigold,
        Core.Gameplay.Medal.Silver => Silver,
        Core.Gameplay.Medal.Bronze => Bronze,
        _ => Bands[1],
    };

    /// <summary>A picture out of the assets, kept once loaded. Null when there is none.</summary>
    public static Bitmap? Picture(IAssetSource assets, string path)
    {
        if (!Pictures.TryGetValue(path, out Bitmap? picture))
        {
            picture = assets.Has(path) ? new Bitmap(new MemoryStream(assets.Read(path))) : null;
            Pictures[path] = picture;
        }

        return picture;
    }
}
