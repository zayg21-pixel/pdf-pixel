using PdfPixel.Color.ColorSpace;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Png;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace PdfPixel.Imaging.Export;

/// <summary>
/// Writes <see cref="PdfImageSamples"/> to PNG files.
/// </summary>
public static class PdfImageSamplesPngExport
{
    private const int BitsPerByte = 8;
    private const int ShortBitsPerComponent = 16;
    private const string IccProfileName = "ICC Profile";

    /// <summary>
    /// Writes <paramref name="samples"/> as a PNG file with unpremultiplied alpha, at their own bit depth: 1, 2, 4, 8 or
    /// 16 bits for gray and 8 or 16 for RGB and for samples with alpha. The alpha of samples opaque everywhere is left out.
    /// A single ink is written as gray, white where there is none, and alpha alone as the alpha of black. Gray and RGB
    /// samples in an ICCBased color space are written with its profile.
    /// </summary>
    /// <param name="samples">The samples to write.</param>
    /// <param name="output">Stream the file is written to, left open.</param>
    /// <param name="colorSpace">
    /// The color space of the color components the samples hold, or <see langword="null"/> for samples holding only named
    /// colorants and alpha.
    /// </param>
    /// <param name="options">Options of the file.</param>
    /// <exception cref="ArgumentException">The samples hold no pixels.</exception>
    /// <exception cref="NotSupportedException">A PNG file cannot hold the format, bit depth or channels of the samples.</exception>
    public static void Write(PdfImageSamples samples, Stream output, PdfColorSpaceConverter? colorSpace, PdfImageSamplesPngOptions options)
    {
        if (samples == null)
        {
            throw new ArgumentNullException(nameof(samples));
        }

        if (output == null)
        {
            throw new ArgumentNullException(nameof(output));
        }

        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        if (samples.Width == 0 || samples.Height == 0)
        {
            throw new ArgumentException("The samples hold no pixels.", nameof(samples));
        }

        if (samples.Format != PdfImageSampleFormat.Integer)
        {
            throw new NotSupportedException("A PNG file holds integer samples only.");
        }

        PdfImageExportChannels channels = PdfImageExportChannels.Match(samples, colorSpace);

        bool holdsInks = channels.ColorModel == PdfImageExportColorModel.Cmyk || channels.ColorModel == PdfImageExportColorModel.Inks;

        if (holdsInks && channels.Channels.Count > 1)
        {
            throw new NotSupportedException($"A PNG file holds a single ink, the samples hold {channels.Channels.Count + channels.Colorants.Count}.");
        }

        if (channels.Colorants.Count > 0)
        {
            throw new NotSupportedException("A PNG file holds no colorants besides gray or RGB.");
        }

        bool hasAlpha = samples.HasAlpha && (channels.ColorModel == PdfImageExportColorModel.None || !IsOpaque(samples));
        PngColorType colorType = GetColorType(channels.ColorModel, hasAlpha);

        if (!IsSupportedDepth(samples.BitsPerComponent, colorType))
        {
            throw new NotSupportedException($"A PNG file of color type {colorType} does not hold samples of {samples.BitsPerComponent} bits.");
        }

        PngImageInfo info = new()
        {
            Width = samples.Width,
            Height = samples.Height,
            BitDepth = samples.BitsPerComponent,
            ColorType = colorType
        };

        byte[]? profileData = channels.GetProfileData(colorSpace);

        if (profileData != null)
        {
            info.IccProfileName = IccProfileName;
            info.IccProfile = profileData;
        }

        PngWritingParameters parameters = new() { CompressionLevel = options.CompressionLevel };
        using PngRowWriter writer = new(output, info, parameters);

        if (channels.ColorModel == PdfImageExportColorModel.None)
        {
            WriteAlphaRows(samples, writer);
        }
        else
        {
            WriteColorRows(samples, channels, hasAlpha, writer);
        }

        writer.Finish();
    }

    private static void WriteColorRows(PdfImageSamples samples, PdfImageExportChannels channels, bool hasAlpha, PngRowWriter writer)
    {
        List<PdfImageChannel> rowChannels = [.. channels.Channels];

        if (hasAlpha)
        {
            rowChannels.Add(PdfImageChannel.Alpha);
        }

        PdfImageSamples layout = new(samples.Width, 1, samples.Format, samples.BitsPerComponent, [.. rowChannels], isPremultiplied: false);
        PdfImageSamplesConverter converter = new(samples, layout);
        Span<byte> row = layout.GetRow(0);

        for (int rowIndex = 0; rowIndex < samples.Height; rowIndex++)
        {
            converter.Convert(samples.GetRow(rowIndex), row);

            if (channels.ColorModel == PdfImageExportColorModel.Inks)
            {
                InvertInk(row, samples.BitsPerComponent, hasAlpha);
            }

            writer.WriteRow(row);
        }
    }

    /// <summary>
    /// Writes gray and alpha sample pairs, every gray sample 0.
    /// </summary>
    private static void WriteAlphaRows(PdfImageSamples samples, PngRowWriter writer)
    {
        int sampleBytes = samples.BitsPerComponent / BitsPerByte;
        var row = new byte[samples.RowBytes * 2];

        for (int rowIndex = 0; rowIndex < samples.Height; rowIndex++)
        {
            ReadOnlySpan<byte> alpha = samples.GetRow(rowIndex);

            for (int offset = 0; offset < alpha.Length; offset += sampleBytes)
            {
                alpha.Slice(offset, sampleBytes).CopyTo(row.AsSpan((offset * 2) + sampleBytes));
            }

            writer.WriteRow(row);
        }
    }

    /// <summary>
    /// Turns the amounts of ink of a row into amounts of light, leaving alpha as it is.
    /// </summary>
    private static void InvertInk(in Span<byte> row, int bitsPerComponent, bool hasAlpha)
    {
        if (hasAlpha)
        {
            int sampleBytes = bitsPerComponent / BitsPerByte;

            for (int offset = 0; offset < row.Length; offset += sampleBytes * 2)
            {
                InvertInk(row.Slice(offset, sampleBytes), bitsPerComponent, hasAlpha: false);
            }
        }
        else
        {
            for (int index = 0; index < row.Length; index++)
            {
                row[index] = (byte)~row[index];
            }
        }
    }

    private static bool IsOpaque(PdfImageSamples samples)
    {
        int channelCount = samples.Channels.Count;
        int bitsPerComponent = samples.BitsPerComponent;
        uint opaque = (1u << bitsPerComponent) - 1u;
        int alphaIndex = 0;

        while (!samples.Channels[alphaIndex].IsAlpha)
        {
            alphaIndex++;
        }

        for (int rowIndex = 0; rowIndex < samples.Height; rowIndex++)
        {
            ref byte row = ref MemoryMarshal.GetReference(samples.GetRow(rowIndex));

            for (int column = 0; column < samples.Width; column++)
            {
                if (PdfPackedSamples.Read(ref row, (column * channelCount) + alphaIndex, bitsPerComponent) != opaque)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static PngColorType GetColorType(PdfImageExportColorModel colorModel, bool hasAlpha)
    {
        if (colorModel == PdfImageExportColorModel.Rgb)
        {
            return hasAlpha ? PngColorType.TruecolorAlpha : PngColorType.Truecolor;
        }
        else
        {
            return hasAlpha ? PngColorType.GrayscaleAlpha : PngColorType.Grayscale;
        }
    }

    private static bool IsSupportedDepth(int bitsPerComponent, PngColorType colorType)
    {
        if (bitsPerComponent == BitsPerByte || bitsPerComponent == ShortBitsPerComponent)
        {
            return true;
        }

        return colorType == PngColorType.Grayscale
            && (bitsPerComponent == 1 || bitsPerComponent == 2 || bitsPerComponent == 4);
    }
}
