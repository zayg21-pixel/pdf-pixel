using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using PdfPixel.Jpx;
using PdfPixel.Jpx.Packets;
using PdfPixel.Png;
using Xunit;
using Xunit.Abstractions;

namespace PdfPixel.Jpx.Test;

public class JpxDecodingTests
{
    private const string JpxFolder = "jpx";
    private const string SourcePath = "jpx/baboon.png";
    private const string GoldenFolder = "jpx/golden";
    private const string IrreversibleGoldenPath = "jpx/golden/baboon-irreversible.png";
    private const string DecodedFolder = "jpx/decoded";

    private const int DefaultBitsPerComponent = 8;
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

    [Theory]
    [InlineData("baboon-gray.j2k")]
    [InlineData("baboon-components-4.j2k")]
    public void ComponentCount_DecodesToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    [Theory]
    [InlineData("baboon-bits-4.j2k", 4)]
    [InlineData("baboon-bits-12.j2k", 12)]
    [InlineData("baboon-bits-16.j2k", 16)]
    public void ComponentPrecision_DecodesToGolden(string fileName, int bitsPerComponent)
        => AssertDecodesCloseToGolden(fileName, bitsPerComponent: bitsPerComponent);

    [Theory]
    [InlineData("baboon-signed.j2k", 8)]
    [InlineData("baboon-signed-bits-12.j2k", 12)]
    public void SignedComponents_DecodeToGolden(string fileName, int bitsPerComponent)
        => AssertDecodesCloseToGolden(fileName, bitsPerComponent: bitsPerComponent);

    [Theory]
    [InlineData("baboon-palette.jp2")]
    public void Palette_DecodesCloseToGolden(string fileName) => AssertDecodesCloseToGolden(fileName);

    private void AssertDecodesCloseToGolden(string fileName, int maximumChannelDifference = 0, int bitsPerComponent = DefaultBitsPerComponent)
        => AssertDecodesCloseTo(fileName, ResolveGolden(fileName), maximumChannelDifference, bitsPerComponent);

    private void AssertDecodesCloseTo(string fileName, string goldenPath, int maximumChannelDifference = 0, int bitsPerComponent = DefaultBitsPerComponent)
    {
        SampledImage decoded = Decode(fileName);

        string decodedPath = SaveDecoded(fileName, decoded);
        _output.WriteLine($"Decoded {decoded.Width}x{decoded.Height} to {decodedPath}");

        SampledImage golden = LoadGolden(goldenPath);

        Assert.Equal(golden.Width, decoded.Width);
        Assert.Equal(golden.Height, decoded.Height);
        Assert.Equal(golden.ComponentCount, decoded.ComponentCount);
        Assert.Equal(bitsPerComponent, decoded.BitsPerComponent);

        (int maximumDifference, double meanDifference, int differingPixels) = Measure(decoded, golden);

        _output.WriteLine(
            $"Difference from golden: max {maximumDifference}, mean {meanDifference:F4}, {differingPixels} pixel(s) differ.");

        Assert.True(
            maximumDifference <= maximumChannelDifference,
            $"File '{fileName}' differs from its golden image by up to {maximumDifference} per channel "
                + $"(allowed: {maximumChannelDifference}), mean {meanDifference:F4} over {differingPixels} pixel(s). "
                + $"Inspect {decodedPath} against {goldenPath}.");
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

    // Differences are in the decoded image's own sample codes, the golden's samples scaled to its precision.
    private static (int MaximumDifference, double MeanDifference, int DifferingPixels) Measure(SampledImage decoded, SampledImage golden)
    {
        int componentCount = decoded.ComponentCount;
        int maximumDifference = 0;
        long totalDifference = 0;
        int differingPixels = 0;

        for (int pixelOffset = 0; pixelOffset < decoded.Samples.Length; pixelOffset += componentCount)
        {
            int pixelMaximum = 0;

            for (int component = 0; component < componentCount; component++)
            {
                int expected = ScaleSample(golden.Samples[pixelOffset + component], golden.BitsPerComponent, decoded.BitsPerComponent);
                int difference = Math.Abs(decoded.Samples[pixelOffset + component] - expected);

                pixelMaximum = Math.Max(pixelMaximum, difference);
                totalDifference += difference;
            }

            if (pixelMaximum > 0)
            {
                differingPixels++;
            }

            maximumDifference = Math.Max(maximumDifference, pixelMaximum);
        }

        double meanDifference = (double)totalDifference / decoded.Samples.Length;

        return (maximumDifference, meanDifference, differingPixels);
    }

    private static int ScaleSample(int sample, int sourceBits, int targetBits)
    {
        long sourceMaximum = (1L << sourceBits) - 1;
        long targetMaximum = (1L << targetBits) - 1;

        return (int)(((sample * targetMaximum) + (sourceMaximum / 2)) / sourceMaximum);
    }

    private static SampledImage LoadGolden(string goldenPath)
    {
        using FileStream input = File.OpenRead(goldenPath);
        using PngRowReader reader = new(input, PngReadingParameters.Default);
        SampledImage golden = CreateImage(reader.Width, reader.Height, reader.ComponentCount, reader.BitsPerComponent);
        byte[] rowBuffer = new byte[reader.RowBytes];

        for (int row = 0; row < golden.Height; row++)
        {
            Assert.True(reader.TryReadRow(rowBuffer), $"Golden image ends before row {row}: {goldenPath}");
            UnpackRow(rowBuffer, golden, row);
        }

        return golden;
    }

    private static string SaveDecoded(string fileName, SampledImage decoded)
    {
        Directory.CreateDirectory(DecodedFolder);

        string decodedPath = Path.GetFullPath(Path.Combine(DecodedFolder, Path.ChangeExtension(fileName, ".png")));
        int bytesPerSample = (decoded.BitsPerComponent > 8) ? 2 : 1;
        int bitDepth = bytesPerSample * 8;
        byte[] pixels = new byte[decoded.Samples.Length * bytesPerSample];

        for (int index = 0; index < decoded.Samples.Length; index++)
        {
            int sample = ScaleSample(decoded.Samples[index], decoded.BitsPerComponent, bitDepth);

            if (bytesPerSample == 2)
            {
                BinaryPrimitives.WriteUInt16BigEndian(pixels.AsSpan(index * bytesPerSample), (ushort)sample);
            }
            else
            {
                pixels[index] = (byte)sample;
            }
        }

        PngImageInfo info = new()
        {
            Width = decoded.Width,
            Height = decoded.Height,
            BitDepth = bitDepth,
            ColorType = GetColorType(decoded.ComponentCount)
        };

        using FileStream output = File.Create(decodedPath);
        using PngRowWriter writer = new(output, info, new PngWritingParameters { CompressionLevel = CompressionLevel.Fastest });

        for (int row = 0; row < decoded.Height; row++)
        {
            writer.WriteRow(pixels.AsSpan(row * writer.RowBytes, writer.RowBytes));
        }

        writer.Finish();

        return decodedPath;
    }

    private static PngColorType GetColorType(int componentCount)
    {
        return componentCount switch
        {
            1 => PngColorType.Grayscale,
            3 => PngColorType.Truecolor,
            4 => PngColorType.TruecolorAlpha,
            _ => throw new NotSupportedException($"No PNG color type holds {componentCount} component(s).")
        };
    }

    private static SampledImage CreateImage(int width, int height, int componentCount, int bitsPerComponent)
        => new(width, height, componentCount, bitsPerComponent, new ushort[width * height * componentCount]);

    // Reads the samples of one row, packed MSB-first without padding between them.
    private static void UnpackRow(ReadOnlySpan<byte> packedRow, SampledImage image, int row)
    {
        int samplesPerRow = image.Width * image.ComponentCount;
        Span<ushort> samples = image.Samples.AsSpan(row * samplesPerRow, samplesPerRow);
        int bitPosition = 0;

        for (int index = 0; index < samples.Length; index++)
        {
            int sample = 0;

            for (int bit = 0; bit < image.BitsPerComponent; bit++)
            {
                int packedBit = (packedRow[bitPosition >> 3] >> (7 - (bitPosition & 7))) & 1;
                sample = (sample << 1) | packedBit;
                bitPosition++;
            }

            samples[index] = (ushort)sample;
        }
    }

    private static SampledImage Decode(string fileName)
    {
        string filePath = Path.Combine(JpxFolder, fileName);

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"JPX test file not found: {filePath}");
        }

        byte[] data = File.ReadAllBytes(filePath);
        JpxHeader header = JpxHeader.Parse(data);
        JpxTileReader tileReader = new(header, data.AsMemory(header.CodestreamOffset), JpxArrayAllocator.Instance);
        JpxTileToRowConverter converter = new(tileReader);

        SampledImage decoded = CreateImage(converter.Width, converter.Height, converter.ComponentCount, converter.BitsPerComponent);
        byte[] rowBuffer = new byte[tileReader.GetRowBytes(converter.Width)];

        for (int row = 0; row < decoded.Height; row++)
        {
            Assert.True(converter.TryGetNextRow(rowBuffer), $"'{fileName}' ends before row {row}.");
            UnpackRow(rowBuffer, decoded, row);
        }

        return decoded;
    }

    private sealed record SampledImage(int Width, int Height, int ComponentCount, int BitsPerComponent, ushort[] Samples);
}
