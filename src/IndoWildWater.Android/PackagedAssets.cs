using Android.Content.Res;
using IndoWildWater.Game;

namespace IndoWildWater.Droid;

/// <summary>Assets out of the package. Scenes are built on a background thread, and the asset manager allows that.</summary>
public sealed class PackagedAssets(AssetManager assets) : IAssetSource
{
    public bool Has(string path)
    {
        try
        {
            using Stream? stream = assets.Open(path);
            return stream is not null;
        }
        catch (Java.IO.IOException)
        {
            return false;
        }
    }

    public byte[] Read(string path)
    {
        // Compressed entries do not know their length, so there is nothing to size an array by.
        using Stream stream = assets.Open(path);
        using MemoryStream copy = new();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
