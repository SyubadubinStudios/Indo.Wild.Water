namespace IndoWildWater.Game;

/// <summary>Where models and pictures come from: a folder on the desktop, the package on Android.</summary>
public interface IAssetSource
{
    bool Has(string path);

    byte[] Read(string path);
}

/// <summary>Assets as files.</summary>
public sealed class FolderAssets(string root) : IAssetSource
{
    public string Root { get; } = root;

    public bool Has(string path) => File.Exists(Path.Combine(Root, path));

    public byte[] Read(string path) => File.ReadAllBytes(Path.Combine(Root, path));

    /// <summary>The assets folder next to the program, or the one of the source tree it was built from.</summary>
    public static FolderAssets Locate()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            // In a macOS bundle they lie in Contents/Resources, next to the folder of the program.
            foreach (string name in (ReadOnlySpan<string>)["assets", "Resources/assets"])
            {
                string candidate = Path.Combine(folder.FullName, name);
                if (File.Exists(Path.Combine(candidate, "models", "palette.json")))
                {
                    return new FolderAssets(candidate);
                }
            }
        }

        throw new DirectoryNotFoundException("The assets folder was not found next to the program.");
    }
}
