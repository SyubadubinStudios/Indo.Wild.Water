using System.Buffers.Binary;
using System.IO.Compression;

namespace IndoWildWater.Game;

/// <summary>Writes pictures: photos taken in the game and the ones in its documentation.</summary>
public static class PngFile
{
    private static readonly uint[] CrcTable = BuildCrcTable();

    /// <summary>Saves 8-bit RGBA or BGRA pixels, top row first. Alpha is dropped: a photo has none.</summary>
    public static void Save(string path, ReadOnlySpan<byte> pixels, int width, int height, bool bgra = false)
    {
        using FileStream file = File.Create(path);
        Write(file, pixels, width, height, bgra);
    }

    public static void Write(Stream target, ReadOnlySpan<byte> pixels, int width, int height, bool bgra = false)
    {
        if (pixels.Length < width * height * 4)
        {
            throw new ArgumentException("Too few pixels for the size.", nameof(pixels));
        }

        target.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = 8;
        header[9] = 2;
        header[10..].Clear();
        Chunk(target, "IHDR"u8, header);

        using MemoryStream packed = new();
        using (ZLibStream zip = new(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            int stride = width * 3;
            byte[] row = new byte[stride];
            byte[] line = new byte[stride + 1];
            // "Sub": each byte as the difference to the pixel on its left.
            line[0] = 1;
            for (int y = 0; y < height; y++)
            {
                ReadOnlySpan<byte> source = pixels.Slice(y * width * 4, width * 4);
                for (int x = 0; x < width; x++)
                {
                    row[x * 3] = source[(x * 4) + (bgra ? 2 : 0)];
                    row[(x * 3) + 1] = source[(x * 4) + 1];
                    row[(x * 3) + 2] = source[(x * 4) + (bgra ? 0 : 2)];
                }

                for (int i = 0; i < stride; i++)
                {
                    line[i + 1] = (byte)(row[i] - (i >= 3 ? row[i - 3] : 0));
                }

                zip.Write(line);
            }
        }

        Chunk(target, "IDAT"u8, packed.GetBuffer().AsSpan(0, (int)packed.Length));
        Chunk(target, "IEND"u8, default);
    }

    /// <summary>Reads the eight bit grey pictures the shaders use as maps. Anything else is refused.</summary>
    public static byte[] ReadGray(ReadOnlySpan<byte> file, out int width, out int height)
    {
        (width, height) = (0, 0);
        using MemoryStream packed = new();
        for (int at = 8; at + 12 <= file.Length;)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(file[at..]);
            ReadOnlySpan<byte> type = file.Slice(at + 4, 4), data = file.Slice(at + 8, length);
            if (type.SequenceEqual("IHDR"u8))
            {
                (width, height) = (BinaryPrimitives.ReadInt32BigEndian(data), BinaryPrimitives.ReadInt32BigEndian(data[4..]));
                if (data[8] != 8 || data[9] != 0 || data[12] != 0)
                {
                    throw new InvalidDataException("Only eight bit grey pictures without interlacing can be read.");
                }
            }
            else if (type.SequenceEqual("IDAT"u8))
            {
                packed.Write(data);
            }

            at += length + 12;
        }

        packed.Position = 0;
        byte[] pixels = new byte[width * height];
        using ZLibStream zip = new(packed, CompressionMode.Decompress);
        for (int y = 0; y < height; y++)
        {
            int filter = zip.ReadByte();
            Span<byte> row = pixels.AsSpan(y * width, width);
            zip.ReadExactly(row);
            ReadOnlySpan<byte> above = y > 0 ? pixels.AsSpan((y - 1) * width, width) : default;
            for (int x = 0; x < width; x++)
            {
                int a = x > 0 ? row[x - 1] : 0, b = y > 0 ? above[x] : 0, c = x > 0 && y > 0 ? above[x - 1] : 0;
                row[x] += (byte)(filter switch
                {
                    0 => 0,
                    1 => a,
                    2 => b,
                    3 => (a + b) / 2,
                    4 => Paeth(a, b, c),
                    _ => throw new InvalidDataException($"The picture uses an unknown filter: {filter}."),
                });
            }
        }

        return pixels;
    }

    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    private static void Chunk(Stream target, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
        target.Write(word);
        target.Write(type);
        target.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(word, ~Crc(Crc(uint.MaxValue, type), data));
        target.Write(word);
    }

    private static uint Crc(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (byte value in data)
        {
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        return crc;
    }

    private static uint[] BuildCrcTable()
    {
        uint[] table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }

            table[n] = c;
        }

        return table;
    }
}
