using System;
using System.IO;
using PdfPixel.Png;

namespace PdfPixel.Examples;

/// <summary>
/// Decoding PNG images: at full size, an interlaced image at a reduced size, and expanding a palette
/// with its transparency to RGBA.
/// </summary>
internal static class PngExamples
{
    private const string Format = "Png";
    private const string SourceFile = "baboon.png";
    private const string InterlacedSourceFile = "baboon-adam7.png";
    private const string PaletteSourceFile = "baboon-palette.png";

    /// <summary>
    /// Runs every PNG example.
    /// </summary>
    public static void Run()
    {
        Decode(SourceFile, "at full size", "baboon.png", descaleFactor: 1);

        // The descale factor must be 1, 2, 4 or 8. An Adam7 image stores every 8th, 4th and 2nd pixel in
        // its first passes, so a reduced decode inflates only those passes and stops.
        Decode(InterlacedSourceFile, "at a quarter of its size", "baboon-adam7-descale-4.png", descaleFactor: 4);

        ExpandPalette();
    }

    /// <summary>
    /// Decodes a PNG and writes its rows back out as a new PNG.
    /// </summary>
    /// <param name="sourceFileName">Name of the PNG in the input folder.</param>
    /// <param name="description">Text naming this variant on the console.</param>
    /// <param name="outputFileName">Name of the PNG written to the output folder.</param>
    /// <param name="descaleFactor">Reduction (1, 2, 4 or 8) applied to the decoded size.</param>
    private static void Decode(string sourceFileName, string description, string outputFileName, int descaleFactor)
    {
        Console.WriteLine($"[Png] Decoding {sourceFileName} {description}...");

        using FileStream input = File.OpenRead(ExamplePaths.Input(Format, sourceFileName));

        // Reads the chunks before the image data: the image header, palette, transparency and ICC profile.
        // The image data is inflated and unfiltered as rows are reached.
        PngReadingParameters readingParameters = new() { DescaleFactor = descaleFactor };
        using PngRowReader reader = new(input, readingParameters);

        // The output keeps the source's color type and bit depth, at the decoded size and not interlaced.
        PngImageInfo outputInfo = new()
        {
            Width = reader.Width,
            Height = reader.Height,
            BitDepth = reader.BitsPerComponent,
            ColorType = reader.ColorType
        };

        // By default adaptive filtering picks a PNG filter per row before deflating.
        string outputPath = ExamplePaths.Output(Format, outputFileName);
        using FileStream output = File.Create(outputPath);
        using PngRowWriter writer = new(output, outputInfo, PngWritingParameters.Default);

        // Rows are interleaved samples at the file's own bit depth, in the same layout on both sides.
        var rowBuffer = new byte[reader.RowBytes];

        while (reader.TryReadRow(rowBuffer))
        {
            writer.WriteRow(rowBuffer);
        }

        writer.Finish();

        Console.WriteLine($"[Png]   {reader.Width}x{reader.Height} -> {ExamplePaths.Relative(outputPath)}");
    }

    /// <summary>
    /// Decodes an indexed-color PNG and expands its indices to RGBA through the palette and its transparency.
    /// </summary>
    private static void ExpandPalette()
    {
        Console.WriteLine($"[Png] Expanding the palette of {PaletteSourceFile}...");

        using FileStream input = File.OpenRead(ExamplePaths.Input(Format, PaletteSourceFile));
        using PngRowReader reader = new(input, PngReadingParameters.Default);

        // PLTE holds red, green and blue bytes per entry; an indexed-color file always carries one.
        byte[] palette = reader.Info.Palette ?? throw new InvalidDataException($"{PaletteSourceFile} has no palette.");

        // tRNS gives the alpha of the leading palette entries; entries past its end are opaque.
        byte[] paletteAlpha = reader.Info.PaletteAlpha ?? [];

        PngImageInfo outputInfo = new() { Width = reader.Width, Height = reader.Height, BitDepth = 8, ColorType = PngColorType.TruecolorAlpha };

        string outputPath = ExamplePaths.Output(Format, "baboon-palette-rgba.png");
        using FileStream output = File.Create(outputPath);
        using PngRowWriter writer = new(output, outputInfo, PngWritingParameters.Default);

        // An indexed-color image decodes to one palette index per pixel, 8 bits each in this file.
        var indices = new byte[reader.RowBytes];
        var rgba = new byte[writer.RowBytes];

        while (reader.TryReadRow(indices))
        {
            for (int x = 0; x < reader.Width; x++)
            {
                int index = indices[x];
                int target = x * 4;

                rgba[target] = palette[index * 3];
                rgba[target + 1] = palette[(index * 3) + 1];
                rgba[target + 2] = palette[(index * 3) + 2];
                rgba[target + 3] = (index < paletteAlpha.Length) ? paletteAlpha[index] : byte.MaxValue;
            }

            writer.WriteRow(rgba);
        }

        writer.Finish();

        Console.WriteLine($"[Png]   {palette.Length / 3} palette entries, {paletteAlpha.Length} with alpha, {reader.Width}x{reader.Height} -> {ExamplePaths.Relative(outputPath)}");
    }
}
