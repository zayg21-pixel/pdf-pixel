using PdfPixel.Png.Decoding;
using PdfPixel.Png.Parsing;
using PdfPixel.Png.Streams;
using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.IO.Hashing;

namespace PdfPixel.Png.Encoding;

/// <summary>
/// Writes the signature and the chunks of a PNG file.
/// </summary>
internal sealed class PngChunkWriter
{
    private const int MaxKeywordLength = 79;

    private readonly Stream _destination;

    public PngChunkWriter(Stream destination) => _destination = destination;

    /// <summary>
    /// Writes the signature and every chunk <paramref name="info"/> carries before the image data.
    /// </summary>
    public void WriteHeader(PngImageInfo info, CompressionLevel compressionLevel)
    {
        _destination.Write(PngLayout.Signature, 0, PngLayout.Signature.Length);

        WriteChunk(PngChunkType.ImageHeader, BuildImageHeader(info));

        if (info.IccProfile != null)
        {
            WriteChunk(PngChunkType.IccProfile, BuildIccProfile(info.IccProfileName, info.IccProfile, compressionLevel));
        }

        if (info.SignificantBits != null)
        {
            WriteChunk(PngChunkType.SignificantBits, info.SignificantBits);
        }

        if (info.Palette != null)
        {
            WriteChunk(PngChunkType.Palette, info.Palette);
        }

        byte[]? transparency = BuildTransparency(info);
        if (transparency != null)
        {
            WriteChunk(PngChunkType.Transparency, transparency);
        }

        byte[]? background = BuildBackground(info);
        if (background != null)
        {
            WriteChunk(PngChunkType.Background, background);
        }

        if (info.PhysicalDimensions != null)
        {
            WriteChunk(PngChunkType.PhysicalDimensions, BuildPhysicalDimensions(info.PhysicalDimensions.Value));
        }

        if (info.Exif != null)
        {
            WriteChunk(PngChunkType.Exif, info.Exif);
        }
    }

    public void WriteChunk(uint type, byte[] data) => WriteChunk(type, data, data.Length);

    /// <summary>
    /// Writes one chunk of the first <paramref name="count"/> bytes of <paramref name="data"/>: length, type, data, and
    /// the CRC over type and data.
    /// </summary>
    public void WriteChunk(uint type, byte[] data, int count)
    {
        var header = new byte[8];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)count);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), type);
        _destination.Write(header, 0, header.Length);
        _destination.Write(data, 0, count);

        Crc32 crc = new();
        crc.Append(header.AsSpan(4, 4));
        crc.Append(data.AsSpan(0, count));

        var checksum = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(checksum, crc.GetCurrentHashAsUInt32());
        _destination.Write(checksum, 0, checksum.Length);
    }

    private static byte[] BuildImageHeader(PngImageInfo info)
    {
        var data = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(data, (uint)info.Width);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(4), (uint)info.Height);
        data[8] = (byte)info.BitDepth;
        data[9] = (byte)info.ColorType;
        data[12] = (byte)info.InterlaceMethod;

        return data;
    }

    private static byte[] BuildIccProfile(string? name, byte[] profile, CompressionLevel compressionLevel)
    {
        if (name == null || name.Length == 0 || name.Length > MaxKeywordLength)
        {
            throw new ArgumentException("ICC profile name must be 1 to 79 characters.", nameof(name));
        }

        using MemoryStream data = new();

        foreach (char character in name)
        {
            if (character == '\0' || character > 0xFF)
            {
                throw new ArgumentException("ICC profile name must hold Latin-1 characters other than null.", nameof(name));
            }

            data.WriteByte((byte)character);
        }

        data.WriteByte(0); // End of the name.
        data.WriteByte(0); // Compression method: deflate.

        using PngZlibEncoder encoder = new(data, compressionLevel);
        encoder.Write(profile, 0, profile.Length);
        encoder.Finish();

        return data.ToArray();
    }

    private static byte[]? BuildTransparency(PngImageInfo info)
    {
        switch (info.ColorType)
        {
            case PngColorType.Grayscale:
            {
                return (info.TransparentGray != null) ? BuildGray(info.TransparentGray.Value) : null;
            }
            case PngColorType.Truecolor:
            {
                return (info.TransparentColor != null) ? BuildRgbSample(info.TransparentColor.Value) : null;
            }
            case PngColorType.IndexedColor:
            {
                return info.PaletteAlpha;
            }
            default:
            {
                return null;
            }
        }
    }

    private static byte[]? BuildBackground(PngImageInfo info)
    {
        switch (info.ColorType)
        {
            case PngColorType.Grayscale:
            case PngColorType.GrayscaleAlpha:
            {
                return (info.BackgroundGray != null) ? BuildGray(info.BackgroundGray.Value) : null;
            }
            case PngColorType.Truecolor:
            case PngColorType.TruecolorAlpha:
            {
                return (info.BackgroundColor != null) ? BuildRgbSample(info.BackgroundColor.Value) : null;
            }
            default:
            {
                return (info.BackgroundPaletteIndex != null) ? [info.BackgroundPaletteIndex.Value] : null;
            }
        }
    }

    private static byte[] BuildPhysicalDimensions(in PngPhysicalDimensions dimensions)
    {
        var data = new byte[9];
        BinaryPrimitives.WriteUInt32BigEndian(data, (uint)dimensions.PixelsPerUnitX);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(4), (uint)dimensions.PixelsPerUnitY);
        data[8] = (byte)dimensions.Unit;

        return data;
    }

    private static byte[] BuildGray(ushort gray)
    {
        var data = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(data, gray);

        return data;
    }

    private static byte[] BuildRgbSample(in PngRgbSample sample)
    {
        var data = new byte[6];
        BinaryPrimitives.WriteUInt16BigEndian(data, sample.Red);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(2), sample.Green);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(4), sample.Blue);

        return data;
    }
}
