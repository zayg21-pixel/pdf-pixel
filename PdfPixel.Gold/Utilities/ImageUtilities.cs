using PdfPixel.Color.ColorSpace;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Export;
using PdfPixel.Png;

namespace PdfPixel.Gold.Utilities;

/// <summary>
/// Reads, writes and compares the PNG snapshots of rendered pages.
/// </summary>
internal static class ImageUtilities
{
    private const int BytesPerPixel = 4;
    private const int PngComponentCount = 3;
    private const int BitsPerComponent = 8;
    private const int ChannelTolerance = 3;

    // A PNG stores opaque pages as RGB; they are read back into the premultiplied RGBA layout pages are
    // rendered in, so a page written to disk and read back gives the exact same bytes.
    private static readonly PdfImageChannel[] RgbChannels = [PdfImageChannel.Component(0), PdfImageChannel.Component(1), PdfImageChannel.Component(2)];
    private static readonly PdfImageChannel[] RgbaChannels = [PdfImageChannel.Component(0), PdfImageChannel.Component(1), PdfImageChannel.Component(2), PdfImageChannel.Alpha];

    /// <summary>
    /// Writes a rendered page as a PNG, replacing any file already there.
    /// </summary>
    public static void SavePng(PdfImageSamples samples, string path)
    {
        using FileStream output = File.Create(path);
        samples.WritePng(output, PdfDeviceRgbColorSpaceConverter.Instance, PdfImageSamplesPngOptions.Default);
    }

    /// <summary>
    /// Reads an 8-bit RGB PNG written by an earlier run as opaque 8-bit RGBA samples.
    /// </summary>
    public static PdfImageSamples LoadPng(string path)
    {
        using FileStream png = File.OpenRead(path);
        using PngRowReader rows = new(png, PngReadingParameters.Default);

        if (rows.ColorType != PngColorType.Truecolor
            || rows.ComponentCount != PngComponentCount
            || rows.BitsPerComponent != BitsPerComponent)
        {
            throw new InvalidDataException($"{path} is not an 8-bit RGB PNG.");
        }

        PdfImageSamples pngRow = new(rows.Width, 1, PdfImageSampleFormat.Integer, BitsPerComponent, RgbChannels, isPremultiplied: false);
        PdfImageSamples samples = CreateRgbaSamples(rows.Width, rows.Height);
        PdfImageSamplesConverter converter = new(pngRow, samples);

        for (int row = 0; row < rows.Height; row++)
        {
            if (!rows.TryReadRow(pngRow.GetRow(0)))
            {
                throw new InvalidDataException($"{path} ends before row {row}.");
            }

            converter.Convert(pngRow.GetRow(0), samples.GetRow(row));
        }

        return samples;
    }

    /// <summary>
    /// Number of pixels that differ by more than the channel tolerance between two pages of the same size.
    /// </summary>
    public static int CountDifferentPixels(PdfImageSamples golden, PdfImageSamples rendered)
    {
        ReadOnlySpan<byte> goldenPixels = golden.Span;
        ReadOnlySpan<byte> renderedPixels = rendered.Span;

        if (goldenPixels.SequenceEqual(renderedPixels))
        {
            return 0;
        }

        int differentPixels = 0;

        for (int offset = 0; offset + BytesPerPixel <= goldenPixels.Length; offset += BytesPerPixel)
        {
            if (!PixelsMatch(goldenPixels, renderedPixels, offset))
            {
                differentPixels++;
            }
        }

        return differentPixels;
    }

    /// <summary>
    /// Builds a diff image the same size as <paramref name="golden"/>: white where it matches
    /// <paramref name="rendered"/>, solid magenta where the two differ.
    /// </summary>
    public static PdfImageSamples CreateDiffImage(PdfImageSamples golden, PdfImageSamples rendered)
    {
        ReadOnlySpan<byte> goldenPixels = golden.Span;
        ReadOnlySpan<byte> renderedPixels = rendered.Span;
        PdfImageSamples diff = CreateRgbaSamples(golden.Width, golden.Height);

        for (int row = 0; row < diff.Height; row++)
        {
            Span<byte> diffRow = diff.GetRow(row);
            int rowOffset = row * diff.RowBytes;

            for (int offset = 0; offset + BytesPerPixel <= diffRow.Length; offset += BytesPerPixel)
            {
                bool matches = PixelsMatch(goldenPixels, renderedPixels, rowOffset + offset);

                diffRow[offset] = 255;
                diffRow[offset + 1] = matches ? (byte)255 : (byte)0;
                diffRow[offset + 2] = 255;
                diffRow[offset + 3] = 255;
            }
        }

        return diff;
    }

    private static PdfImageSamples CreateRgbaSamples(int width, int height) => new(width, height, PdfImageSampleFormat.Integer, BitsPerComponent, RgbaChannels, isPremultiplied: true);

    private static bool PixelsMatch(ReadOnlySpan<byte> goldenPixels, ReadOnlySpan<byte> renderedPixels, int offset)
    {
        for (int channel = offset; channel < offset + BytesPerPixel; channel++)
        {
            if (Math.Abs(goldenPixels[channel] - renderedPixels[channel]) > ChannelTolerance)
            {
                return false;
            }
        }

        return true;
    }
}
