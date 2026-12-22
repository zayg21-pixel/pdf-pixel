using System;
using System.IO;
using PdfPixel.Jpx;
using PdfPixel.Jpx.Packets;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;

namespace PdfPixel.Tests.Imaging.Jpx;

public class JpxDecodingTests
{
    // TODO: [MEDIUM] Cover RGN. opj_compress -ROI writes the RGN segment but leaves the
    // coefficients unshifted, and the region is the whole component: every nonzero coefficient
    // then lies above the Maxshift threshold, so a decoder that ignores RGN decodes it the same.
    // A file that tests RGN needs coefficients shifted inside a region smaller than the component.
    // The ITU conformance codestreams, in the openjpeg-data repository, include such files.
    //
    // TODO: [MEDIUM] Cover component precisions other than 8 bits, grayscale and 4-component
    // images, and signed samples. opj_compress generates all of these from raw input via -F, so
    // only the harness is missing: Decode below rejects anything that is not 8-bit RGB, and the
    // comparison assumes one byte per channel.

    private const string JpxFolder = "jpx";
    private const string SourcePath = "jpx/baboon.png";
    private const string GoldenFolder = "jpx/golden";
    private const string IrreversibleGoldenPath = "jpx/golden/baboon-irreversible.png";
    private const string DecodedFolder = "jpx/decoded";

    private const int BytesPerPixel = 4;
    private const int LossyChannelTolerance = 2;

    private readonly ITestOutputHelper _output;

    public JpxDecodingTests(ITestOutputHelper output) => _output = output;

    [Theory]
    [InlineData("baboon-default.j2k")]
    [InlineData("baboon-tiles-256.j2k")]
    [InlineData("baboon-tiles-ragged.j2k")]
    [InlineData("baboon-tileparts-r.j2k")]
    [InlineData("baboon-tileparts-l.j2k")]
    [InlineData("baboon-tileparts-c.j2k")]
    public void TileGrid_DecodesCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    [Theory]
    [InlineData("baboon-offset-image.j2k")]
    [InlineData("baboon-offset-tile.j2k")]
    public void ReferenceGridOffsets_DecodeCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    [Theory]
    [InlineData("baboon-markers-tlm-plt.j2k")]
    public void InformationalMarkers_DecodeCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    [Theory]
    [InlineData("baboon-levels-0.j2k")]
    [InlineData("baboon-levels-8.j2k")]
    public void DecompositionLevels_DecodesCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    [Theory]
    [InlineData("baboon-prog-rlcp.j2k")]
    [InlineData("baboon-prog-rpcl.j2k")]
    [InlineData("baboon-prog-pcrl.j2k")]
    [InlineData("baboon-prog-cprl.j2k")]
    public void ProgressionOrder_DecodesCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    [Theory]
    [InlineData("baboon-layers-5.j2k")]
    public void QualityLayers_DecodesCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    [Theory]
    [InlineData("baboon-precincts-eph.j2k")]
    [InlineData("baboon-sop-eph.j2k")]
    public void PrecinctsAndMarkers_DecodesCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    [Theory]
    [InlineData("baboon-precincts-rlcp.j2k")]
    [InlineData("baboon-precincts-rpcl.j2k")]
    [InlineData("baboon-precincts-pcrl.j2k")]
    [InlineData("baboon-precincts-cprl.j2k")]
    [InlineData("baboon-precincts-layers.j2k")]
    public void PrecinctsPerProgressionOrder_DecodesCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    [Theory]
    [InlineData("baboon-cblk-16.j2k")]
    [InlineData("baboon-cblk-4.j2k")]
    public void CodeBlockSize_DecodesCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    [Theory]
    [InlineData("baboon-mct-off.j2k")]
    public void ComponentTransform_DecodesCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    [Theory]
    [InlineData("issue12752.jp2")]
    public void ComponentQuantization_DecodesCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    [Theory]
    [InlineData("baboon-irreversible.j2k")]
    [InlineData("baboon-irreversible-layers.j2k")]
    [InlineData("baboon-irreversible-precincts.j2k")]
    public void IrreversibleTransform_DecodesCloseToGolden(string fileName)
        => AssertDecodesCloseTo(fileName, IrreversibleGoldenPath, LossyChannelTolerance);

    [Theory]
    [InlineData("baboon-irreversible-tiles.j2k")]
    public void IrreversibleTiles_DecodeCloseToGolden(string fileName)
        => AssertDecodesCloseToGolden(fileName, LossyChannelTolerance);

    [Theory]
    [InlineData("baboon-subsample-uniform.j2k", 0)]
    [InlineData("baboon-subsample-chroma.j2k", LossyChannelTolerance)]
    public void SubsampledComponents_DecodeCloseToGolden(string fileName, int maximumChannelDifference)
        => AssertDecodesCloseToGolden(fileName, maximumChannelDifference);

    [Theory]
    [InlineData("baboon-mode-bypass.j2k")]
    [InlineData("baboon-mode-reset.j2k")]
    [InlineData("baboon-mode-termall.j2k")]
    [InlineData("baboon-mode-vcausal.j2k")]
    [InlineData("baboon-mode-predterm.j2k")]
    [InlineData("baboon-mode-segsym.j2k")]
    [InlineData("baboon-mode-all.j2k")]
    public void CodeBlockStyle_DecodesCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    [Theory]
    [InlineData("baboon-poc.j2k")]
    [InlineData("baboon-poc-tileparts.j2k")]
    [InlineData("baboon-poc-override.j2k")]
    public void ProgressionOrderChange_DecodesToSource(string fileName) => AssertDecodesCloseTo(fileName, SourcePath);

    [Theory]
    [InlineData("baboon-coc.j2k")]
    public void ComponentCodingStyle_DecodesCloseToGolden(string fileName)
        => AssertDecodesCloseToGolden(fileName, LossyChannelTolerance);

    [Theory]
    [InlineData("baboon-tileparts-coding.j2k")]
    [InlineData("baboon-tileparts-progression.j2k")]
    public void TilePartCodingStyle_DecodesToSource(string fileName) => AssertDecodesCloseTo(fileName, SourcePath);

    [Theory]
    [InlineData("baboon-tileparts-headers.j2k")]
    public void TilePartHeaderSegments_DecodeCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    [Theory]
    [InlineData("baboon-ppm.j2k")]
    [InlineData("baboon-ppt.j2k")]
    [InlineData("baboon-ppm-tileparts.j2k")]
    [InlineData("baboon-ppt-tileparts.j2k")]
    public void PackedPacketHeaders_DecodeToSource(string fileName) => AssertDecodesCloseTo(fileName, SourcePath);

    [Theory(Skip = "pclr and cmap are not implemented")]
    [InlineData("baboon-palette.jp2")]
    public void Palette_DecodesCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    private void AssertDecodesCloseToGolden(string fileName, int maximumChannelDifference = 0)
        => AssertDecodesCloseTo(fileName, ResolveGolden(fileName), maximumChannelDifference);

    private void AssertDecodesCloseTo(string fileName, string goldenPath, int maximumChannelDifference = 0)
    {
        DecodedImage decoded = Decode(fileName);

        string decodedPath = SaveDecoded(fileName, decoded);
        _output.WriteLine($"Decoded {decoded.Width}x{decoded.Height} to {decodedPath}");

        using SKBitmap goldenBitmap = LoadGolden(goldenPath);

        Assert.Equal(goldenBitmap.Width, decoded.Width);
        Assert.Equal(goldenBitmap.Height, decoded.Height);

        if (maximumChannelDifference == 0 && Matches(decoded, goldenBitmap))
        {
            return;
        }

        (int maximumDifference, double meanDifference, int differingPixels) = Measure(decoded, goldenBitmap);

        _output.WriteLine(
            $"Difference from golden: max {maximumDifference}, mean {meanDifference:F4}, {differingPixels} pixel(s) differ.");

        Assert.True(
            maximumDifference <= maximumChannelDifference,
            $"File '{fileName}' differs from its golden image by up to {maximumDifference} per channel "
                + $"(allowed: {maximumChannelDifference}), mean {meanDifference:F4} over {differingPixels} pixel(s). "
                + $"Inspect {decodedPath} against {goldenPath}.");
    }

    private static bool Matches(DecodedImage decoded, SKBitmap golden)
    {
        ReadOnlySpan<byte> goldenPixels = golden.GetPixelSpan();
        ReadOnlySpan<byte> decodedPixels = decoded.Pixels;
        int rowBytes = decoded.Width * BytesPerPixel;

        for (int y = 0; y < decoded.Height; y++)
        {
            ReadOnlySpan<byte> goldenRow = goldenPixels.Slice(y * golden.RowBytes, rowBytes);
            ReadOnlySpan<byte> decodedRow = decodedPixels.Slice(y * rowBytes, rowBytes);

            if (!decodedRow.SequenceEqual(goldenRow))
            {
                return false;
            }
        }

        return true;
    }

    private static string ResolveGolden(string fileName)
    {
        string specificPath = Path.Combine(GoldenFolder, Path.ChangeExtension(fileName, ".png"));

        if (File.Exists(specificPath))
        {
            return specificPath;
        }

        int separatorIndex = fileName.IndexOf('-');
        string sourceName = (separatorIndex > 0) ? fileName.Substring(0, separatorIndex) : Path.GetFileNameWithoutExtension(fileName);
        string sharedPath = Path.Combine(GoldenFolder, sourceName + ".png");

        if (!File.Exists(sharedPath))
        {
            throw new FileNotFoundException($"No golden image for '{fileName}': looked for {specificPath} and {sharedPath}.");
        }

        return sharedPath;
    }

    private static (int MaximumDifference, double MeanDifference, int DifferingPixels) Measure(DecodedImage decoded, SKBitmap golden)
    {
        ReadOnlySpan<byte> goldenPixels = golden.GetPixelSpan();
        ReadOnlySpan<byte> decodedPixels = decoded.Pixels;

        int maximumDifference = 0;
        long totalDifference = 0;
        int differingPixels = 0;

        for (int y = 0; y < decoded.Height; y++)
        {
            int goldenRow = y * golden.RowBytes;
            int decodedRow = y * decoded.Width * BytesPerPixel;

            for (int x = 0; x < decoded.Width; x++)
            {
                int goldenOffset = goldenRow + (x * BytesPerPixel);
                int decodedOffset = decodedRow + (x * BytesPerPixel);

                int redDifference = Math.Abs(decodedPixels[decodedOffset] - goldenPixels[goldenOffset]);
                int greenDifference = Math.Abs(decodedPixels[decodedOffset + 1] - goldenPixels[goldenOffset + 1]);
                int blueDifference = Math.Abs(decodedPixels[decodedOffset + 2] - goldenPixels[goldenOffset + 2]);

                int pixelMaximum = Math.Max(redDifference, Math.Max(greenDifference, blueDifference));

                if (pixelMaximum > 0)
                {
                    differingPixels++;
                }

                maximumDifference = Math.Max(maximumDifference, pixelMaximum);
                totalDifference += redDifference + greenDifference + blueDifference;
            }
        }

        double meanDifference = (double)totalDifference / ((long)decoded.Width * decoded.Height * 3);

        return (maximumDifference, meanDifference, differingPixels);
    }

    private static SKBitmap LoadGolden(string goldenPath)
    {
        using SKBitmap bitmap = SKBitmap.Decode(goldenPath);

        if (bitmap == null)
        {
            throw new InvalidDataException($"Golden image could not be decoded: {goldenPath}");
        }

        SKImageInfo info = new(bitmap.Width, bitmap.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        SKBitmap converted = new(info);

        if (!bitmap.CopyTo(converted, SKColorType.Rgba8888))
        {
            converted.Dispose();
            throw new InvalidDataException($"Golden image could not be converted to RGBA: {goldenPath}");
        }

        return converted;
    }

    private static string SaveDecoded(string fileName, DecodedImage decoded)
    {
        Directory.CreateDirectory(DecodedFolder);

        string decodedPath = Path.GetFullPath(Path.Combine(DecodedFolder, Path.ChangeExtension(fileName, ".png")));

        SKImageInfo info = new(decoded.Width, decoded.Height, SKColorType.Rgba8888, SKAlphaType.Opaque);

        using SKImage image = SKImage.FromPixelCopy(info, decoded.Pixels);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream output = File.Create(decodedPath);
        data.SaveTo(output);

        return decodedPath;
    }

    private static DecodedImage Decode(string fileName)
    {
        string filePath = Path.Combine(JpxFolder, fileName);

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"JPX test file not found: {filePath}");
        }

        byte[] data = File.ReadAllBytes(filePath);
        JpxHeader header = JpxHeader.Parse(data);
        JpxTileReader tileReader = new(header, data.AsMemory(header.CodestreamOffset), JpxArrayAllocator.Instance);
        JpxTileToRowConverter converter = new(header, tileReader);

        // TODO: [MEDIUM] Accept grayscale, four-component and non-8-bit images so the corpus can
        // cover them. Each needs mapping onto the RGBA buffer the comparison and the PNG snapshot
        // use: a single component replicated across the three channels, the fourth component
        // dropped or carried as alpha, and precisions above or below 8 bits scaled to a byte the
        // same way the golden PNG's own precision is scaled.
        if (converter.BitsPerComponent != 8 || converter.ColorComponentCount != 3)
        {
            throw new NotSupportedException(
                $"'{fileName}' decodes to {converter.ColorComponentCount} component(s) at "
                    + $"{converter.BitsPerComponent} bits, and the comparison expects 8-bit RGB.");
        }

        int rowBytes = ((converter.Width * converter.ComponentCount * converter.BitsPerComponent) + 7) / 8;
        byte[] rowBuffer = new byte[rowBytes];
        byte[] pixels = new byte[converter.Width * converter.Height * BytesPerPixel];

        int row = 0;

        while (converter.TryGetNextRow(rowBuffer) && row < converter.Height)
        {
            for (int x = 0; x < converter.Width; x++)
            {
                int source = x * converter.ComponentCount;
                int destination = ((row * converter.Width) + x) * BytesPerPixel;

                pixels[destination] = rowBuffer[source];
                pixels[destination + 1] = rowBuffer[source + 1];
                pixels[destination + 2] = rowBuffer[source + 2];
                pixels[destination + 3] = byte.MaxValue;
            }

            row++;
        }

        return new DecodedImage(converter.Width, converter.Height, pixels);
    }

    private sealed record DecodedImage(int Width, int Height, byte[] Pixels);
}
