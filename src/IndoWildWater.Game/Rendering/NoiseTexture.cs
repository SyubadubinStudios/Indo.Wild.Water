using System.Runtime.CompilerServices;
using ThreeNet;

namespace IndoWildWater.Game.Rendering;

/// <summary>
/// Random numbers for <c>iww_noise</c> in <see cref="Shaders"/>, one texture per scene. Green repeats red 37 columns
/// and 239 rows further on, which is where the shader looks for the next layer up.
/// </summary>
internal static class NoiseTexture
{
    private const int Cells = 256;
    private const int Side = Cells + 1;
    private static readonly byte[] Pixels = Build();
    private static readonly ConditionalWeakTable<Scene, Texture> Made = [];

    public static Texture Of(Scene scene) => Made.GetValue(scene, static owner =>
    {
        Texture texture = owner.CreateTexture(Side, Side, Pixels, TextureFormat.Rgba8Unorm);
        texture.SetSampler(WrapMode.ClampToEdge, WrapMode.ClampToEdge, linearFilter: true, mipmaps: false, anisotropy: 1);
        return texture;
    });

    private static byte[] Build()
    {
        byte[] random = new byte[Cells * Cells];
        new Random(20270).NextBytes(random);
        byte[] pixels = new byte[Side * Side * 4];
        for (int y = 0; y < Side; y++)
        {
            // The last row and column are the first ones again, so that filtering runs over the edge.
            for (int x = 0; x < Side; x++)
            {
                int at = ((y * Side) + x) * 4;
                pixels[at] = random[(y % Cells * Cells) + (x % Cells)];
                pixels[at + 1] = random[((y + 239) % Cells * Cells) + ((x + 37) % Cells)];
                pixels[at + 3] = 255;
            }
        }

        return pixels;
    }
}
