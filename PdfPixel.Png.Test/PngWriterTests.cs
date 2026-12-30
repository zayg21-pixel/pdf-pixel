using System;
using System.IO;
using System.IO.Compression;
using PdfPixel.Png;
using Xunit;

namespace PdfPixel.Png.Test;

/// <summary>
/// Encoding tests for the PNG writer. Corpus images are decoded, written back with each filtering choice and
/// interlace method, and the written file must decode to the same samples and, with its palette and transparency
/// applied, to the corpus golden.
/// </summary>
public class PngWriterTests
{
    private const string PngFolder = "png";

    /// <summary>
    /// Every color type and bit depth, with adaptive filtering on and off, stored progressively and in Adam7 passes.
    /// </summary>
    [Theory]
    [InlineData("gray1.png")]
    [InlineData("gray2.png")]
    [InlineData("gray4.png")]
    [InlineData("gray8.png")]
    [InlineData("gray16.png")]
    [InlineData("rgb8.png")]
    [InlineData("rgb16.png")]
    [InlineData("palette1.png")]
    [InlineData("palette2.png")]
    [InlineData("palette4.png")]
    [InlineData("palette8.png")]
    [InlineData("graya8.png")]
    [InlineData("graya16.png")]
    [InlineData("rgba8.png")]
    [InlineData("rgba16.png")]
    [InlineData("gray8-trns.png")]
    [InlineData("rgb16-trns.png")]
    [InlineData("palette8-trns.png")]
    [InlineData("rgb8-adam7-odd.png")]
    [InlineData("gray4-adam7-3x3.png")]
    public void RoundTrip_ReproducesSamples(string fileName)
    {
        byte[] data = File.ReadAllBytes(Path.Combine(PngFolder, fileName));
        (PngImageInfo sourceInfo, byte[] samples) = ReadSamples(data);

        foreach (bool adaptiveFiltering in new[] { false, true })
        {
            foreach (PngInterlaceMethod interlaceMethod in new[] { PngInterlaceMethod.None, PngInterlaceMethod.Adam7 })
            {
                string variant = $"{fileName}, adaptive filtering {adaptiveFiltering}, interlace {interlaceMethod}";

                PngImageInfo writtenInfo = CopyHeader(sourceInfo);
                writtenInfo.InterlaceMethod = interlaceMethod;

                byte[] writtenBytes = WriteSamples(writtenInfo, samples, new PngWritingParameters { UseAdaptiveFiltering = adaptiveFiltering });

                (PngImageInfo readBackInfo, byte[] readBackSamples) = ReadSamples(writtenBytes);
                Assert.Equal(interlaceMethod, readBackInfo.InterlaceMethod);
                Assert.True(samples.AsSpan().SequenceEqual(readBackSamples), $"Samples differ after writing {variant}.");

                AssertDecodesToGolden(writtenBytes, fileName, variant);
            }
        }
    }

    /// <summary>
    /// The ICC profile, significant bits, background, pixel dimensions and Exif are written and read back.
    /// </summary>
    [Fact]
    public void Metadata_RoundTrips()
    {
        byte[] data = File.ReadAllBytes(Path.Combine(PngFolder, "rgb8-metadata.png"));
        (PngImageInfo sourceInfo, byte[] samples) = ReadSamples(data);

        byte[] writtenBytes = WriteSamples(sourceInfo, samples, new PngWritingParameters { CompressionLevel = CompressionLevel.Fastest });
        (PngImageInfo readBackInfo, _) = ReadSamples(writtenBytes);

        Assert.Equal(sourceInfo.IccProfileName, readBackInfo.IccProfileName);
        Assert.Equal(sourceInfo.IccProfile, readBackInfo.IccProfile);
        Assert.Equal(sourceInfo.SignificantBits, readBackInfo.SignificantBits);
        Assert.Equal(sourceInfo.BackgroundColor?.Red, readBackInfo.BackgroundColor?.Red);
        Assert.Equal(sourceInfo.BackgroundColor?.Green, readBackInfo.BackgroundColor?.Green);
        Assert.Equal(sourceInfo.BackgroundColor?.Blue, readBackInfo.BackgroundColor?.Blue);
        Assert.Equal(sourceInfo.PhysicalDimensions?.PixelsPerUnitX, readBackInfo.PhysicalDimensions?.PixelsPerUnitX);
        Assert.Equal(sourceInfo.PhysicalDimensions?.PixelsPerUnitY, readBackInfo.PhysicalDimensions?.PixelsPerUnitY);
        Assert.Equal(sourceInfo.PhysicalDimensions?.Unit, readBackInfo.PhysicalDimensions?.Unit);
        Assert.Equal(sourceInfo.Exif, readBackInfo.Exif);
    }

    /// <summary>
    /// An indexed-color image cannot be written without its palette.
    /// </summary>
    [Fact]
    public void IndexedColorWithoutPalette_Throws()
    {
        PngImageInfo info = new() { Width = 2, Height = 2, BitDepth = 8, ColorType = PngColorType.IndexedColor };
        byte[] samples = new byte[4];

        Assert.Throws<ArgumentException>(() => WriteSamples(info, samples, PngWritingParameters.Default));
    }

    /// <summary>
    /// Reads every chunk of a file and its rows into one buffer of packed rows.
    /// </summary>
    private static (PngImageInfo Info, byte[] Samples) ReadSamples(byte[] data)
    {
        using MemoryStream input = new(data);
        using PngRowReader reader = new(input, PngReadingParameters.Default);
        var rowBuffer = new byte[reader.RowBytes];
        var samples = new byte[reader.RowBytes * reader.Height];

        while (reader.TryReadRow(rowBuffer))
        {
            rowBuffer.CopyTo(samples, (reader.CurrentRow - 1) * reader.RowBytes);
        }

        Assert.Equal(reader.Height, reader.CurrentRow);

        return (reader.Info, samples);
    }

    private static byte[] WriteSamples(PngImageInfo info, byte[] samples, PngWritingParameters parameters)
    {
        using MemoryStream output = new();
        using PngRowWriter writer = new(output, info, parameters);

        for (int row = 0; row < info.Height; row++)
        {
            writer.WriteRow(samples.AsSpan(row * writer.RowBytes, writer.RowBytes));
        }

        writer.Finish();

        return output.ToArray();
    }

    /// <summary>
    /// Copies the header, palette and transparency of an image into a new info.
    /// </summary>
    private static PngImageInfo CopyHeader(PngImageInfo source)
    {
        return new PngImageInfo
        {
            Width = source.Width,
            Height = source.Height,
            BitDepth = source.BitDepth,
            ColorType = source.ColorType,
            Palette = source.Palette,
            PaletteAlpha = source.PaletteAlpha,
            TransparentGray = source.TransparentGray,
            TransparentColor = source.TransparentColor
        };
    }

    /// <summary>
    /// Decodes a written file and requires it to match the golden of the corpus file it came from.
    /// </summary>
    private static void AssertDecodesToGolden(byte[] png, string fileName, string variant)
    {
        using MemoryStream input = new(png);
        using PngRowReader reader = new(input, PngReadingParameters.Default);
        PngDecodingTests.DecodedImage decoded = PngDecodingTests.Decode(reader);
        PngDecodingTests.DecodedImage golden = PngDecodingTests.LoadGolden(PngDecodingTests.ResolveGolden(fileName));

        Assert.Equal(golden.Width, decoded.Width);
        Assert.Equal(golden.Height, decoded.Height);
        Assert.True(golden.Pixels.AsSpan().SequenceEqual(decoded.Pixels), $"Pixels differ from the golden after writing {variant}.");
    }
}
