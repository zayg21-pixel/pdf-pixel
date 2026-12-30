using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Transform;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PdfPixel.Imaging.Export;

/// <summary>
/// Writes <see cref="PdfImageSamples"/> to PSD files.
/// </summary>
public static class PdfImageSamplesPsdExport
{
    private const int BitsPerByte = 8;
    private const int ShortBitsPerComponent = 16;
    private const int MaximumSize = 30000;
    private const int MaximumChannelCount = 56;
    private const int MaximumNameLength = 255;

    private const ushort Version = 1;
    private const ushort GrayColorMode = 1;
    private const ushort RgbColorMode = 3;
    private const ushort CmykColorMode = 4;

    private const ushort ResolutionResource = 1005;
    private const ushort ChannelNamesResource = 1006;
    private const ushort ChannelDisplayResource = 1007;
    private const ushort IccProfileResource = 1039;
    private const ushort UnicodeChannelNamesResource = 1045;

    private const ushort PixelsPerInch = 1;
    private const ushort Inches = 1;
    private const ushort CmykDisplayColor = 2;
    private const byte SpotChannelKind = 2;
    private const ushort NoCompression = 0;

    /// <summary>
    /// Writes <paramref name="samples"/> as a PSD file in gray, RGB or CMYK, uncompressed at their own bit depth, 8 or
    /// 16 bits, with a spot channel for each of <see cref="PdfImageSamplesPsdOptions.SpotColorants"/> they hold and
    /// their alpha, unpremultiplied, as the last channel. Any other named channel is left out. Samples in an ICCBased
    /// color space are written with its profile.
    /// </summary>
    /// <param name="samples">
    /// The samples to write. Those with named channels alone are CMYK and hold Cyan, Magenta, Yellow and Black.
    /// </param>
    /// <param name="output">Stream the file is written to, left open.</param>
    /// <param name="colorSpace">
    /// The color space of the gray, RGB or CMYK channels, or <see langword="null"/> for samples holding only named
    /// colorants and alpha.
    /// </param>
    /// <param name="options">Options of the file.</param>
    /// <exception cref="ArgumentException">The samples hold no pixels, or the resolution is not valid.</exception>
    /// <exception cref="NotSupportedException">
    /// A PSD file cannot hold the size, format, bit depth or channels of the samples.
    /// </exception>
    public static void Write(PdfImageSamples samples, Stream output, PdfColorSpaceConverter? colorSpace, PdfImageSamplesPsdOptions options)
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

        if (!(options.Resolution > 0 && options.Resolution <= short.MaxValue))
        {
            throw new ArgumentException($"The resolution {options.Resolution} is not valid.", nameof(options));
        }

        if (samples.Width == 0 || samples.Height == 0)
        {
            throw new ArgumentException("The samples hold no pixels.", nameof(samples));
        }

        if (samples.Width > MaximumSize || samples.Height > MaximumSize)
        {
            throw new NotSupportedException($"A PSD file holds at most {MaximumSize}x{MaximumSize} pixels.");
        }

        if (samples.Format != PdfImageSampleFormat.Integer
            || (samples.BitsPerComponent != BitsPerByte && samples.BitsPerComponent != ShortBitsPerComponent))
        {
            throw new NotSupportedException("A PSD file is written from integer samples of 8 or 16 bits only.");
        }

        PdfImageExportChannels channels = PdfImageExportChannels.Match(samples, colorSpace);
        ushort colorMode = GetColorMode(channels);
        List<PdfNamedColorant> spotColorants = GetSpotColorants(channels, options.SpotColorants);
        int channelCount = channels.Channels.Count + spotColorants.Count;

        if (samples.HasAlpha)
        {
            channelCount++;
        }

        if (channelCount > MaximumChannelCount)
        {
            throw new NotSupportedException($"A PSD file holds at most {MaximumChannelCount} channels, the samples need {channelCount}.");
        }

        byte[] resources = CreateResources(channels, spotColorants, colorSpace, options);

        using MemoryStream header = new();
        WriteAscii(header, "8BPS");
        WriteUInt16(header, Version);
        header.Write(new byte[6], 0, 6);
        WriteUInt16(header, (ushort)channelCount);
        WriteUInt32(header, (uint)samples.Height);
        WriteUInt32(header, (uint)samples.Width);
        WriteUInt16(header, (ushort)samples.BitsPerComponent);
        WriteUInt16(header, colorMode);

        // No color mode data, then the image resources, then no layers.
        WriteUInt32(header, 0);
        WriteUInt32(header, (uint)resources.Length);
        header.Write(resources, 0, resources.Length);
        WriteUInt32(header, 0);
        WriteUInt16(header, NoCompression);
        header.WriteTo(output);

        bool holdsInk = channels.ColorModel == PdfImageExportColorModel.Cmyk;

        foreach (PdfImageChannel channel in channels.Channels)
        {
            WriteChannel(samples, channel, holdsInk, output);
        }

        foreach (PdfNamedColorant colorant in spotColorants)
        {
            WriteChannel(samples, PdfImageChannel.Colorant(colorant.Name ?? PdfString.Empty), holdsInk: true, output);
        }

        if (samples.HasAlpha)
        {
            WriteChannel(samples, PdfImageChannel.Alpha, holdsInk: false, output);
        }
    }

    private static ushort GetColorMode(PdfImageExportChannels channels)
    {
        switch (channels.ColorModel)
        {
            case PdfImageExportColorModel.Gray:
            {
                return GrayColorMode;
            }
            case PdfImageExportColorModel.Rgb:
            {
                return RgbColorMode;
            }
            case PdfImageExportColorModel.Cmyk:
            {
                return CmykColorMode;
            }
            default:
            {
                if (channels.MissingColorants.Count > 0)
                {
                    throw new NotSupportedException($"The samples hold no channel for {string.Join(", ", channels.MissingColorants)}.");
                }

                throw new NotSupportedException("A PSD file is written from gray, RGB or CMYK samples only.");
            }
        }
    }

    /// <summary>
    /// Returns those of <paramref name="spotColorants"/> the samples hold a channel of, in the order of the samples.
    /// </summary>
    private static List<PdfNamedColorant> GetSpotColorants(PdfImageExportChannels channels, IReadOnlyList<PdfNamedColorant> spotColorants)
    {
        List<PdfNamedColorant> heldColorants = [];

        foreach (PdfImageChannel channel in channels.Colorants)
        {
            PdfNamedColorant? heldColorant = null;

            for (int index = 0; index < spotColorants.Count && heldColorant == null; index++)
            {
                if (spotColorants[index].Name == channel.ColorantName)
                {
                    heldColorant = spotColorants[index];
                }
            }

            if (heldColorant != null)
            {
                heldColorants.Add(heldColorant);
            }
        }

        return heldColorants;
    }

    private static byte[] CreateResources(
        PdfImageExportChannels channels,
        List<PdfNamedColorant> spotColorants,
        PdfColorSpaceConverter? colorSpace,
        PdfImageSamplesPsdOptions options)
    {
        using MemoryStream resources = new();

        WriteResource(resources, ResolutionResource, CreateResolution(options.Resolution));

        if (spotColorants.Count > 0)
        {
            PdfColorSpaceConverter displayColorSpace = PdfDeviceCmykColorSpaceConverter.Instance;

            if (channels.ColorModel == PdfImageExportColorModel.Cmyk
                && colorSpace is PdfIccColorSpaceConverter iccColorSpace
                && iccColorSpace.Components == PdfTintColorSpaceConverter.CmykColorantNames.Count)
            {
                displayColorSpace = iccColorSpace;
            }

            WriteResource(resources, ChannelNamesResource, CreateChannelNames(spotColorants));
            WriteResource(resources, UnicodeChannelNamesResource, CreateUnicodeChannelNames(spotColorants));
            WriteResource(resources, ChannelDisplayResource, CreateChannelDisplay(spotColorants, displayColorSpace));
        }

        byte[]? profileData = channels.GetProfileData(colorSpace);

        if (profileData != null)
        {
            WriteResource(resources, IccProfileResource, profileData);
        }

        return resources.ToArray();
    }

    /// <summary>
    /// Writes one resource without a name, padded to an even length.
    /// </summary>
    private static void WriteResource(MemoryStream resources, ushort identifier, byte[] data)
    {
        WriteAscii(resources, "8BIM");
        WriteUInt16(resources, identifier);
        WriteUInt16(resources, 0);
        WriteUInt32(resources, (uint)data.Length);
        resources.Write(data, 0, data.Length);

        if (data.Length % 2 != 0)
        {
            resources.WriteByte(0);
        }
    }

    private static byte[] CreateResolution(float resolution)
    {
        // A 16.16 fixed-point number of pixels per inch.
        var fixedResolution = (uint)Math.Round(resolution * 65536d);

        using MemoryStream data = new();

        for (int axis = 0; axis < 2; axis++)
        {
            WriteUInt32(data, fixedResolution);
            WriteUInt16(data, PixelsPerInch);
            WriteUInt16(data, Inches);
        }

        return data.ToArray();
    }

    private static byte[] CreateChannelNames(List<PdfNamedColorant> spotColorants)
    {
        using MemoryStream data = new();

        foreach (PdfNamedColorant colorant in spotColorants)
        {
            byte[] name = (colorant.Name ?? PdfString.Empty).Value.ToArray();
            int length = Math.Min(name.Length, MaximumNameLength);

            data.WriteByte((byte)length);
            data.Write(name, 0, length);
        }

        return data.ToArray();
    }

    private static byte[] CreateUnicodeChannelNames(List<PdfNamedColorant> spotColorants)
    {
        using MemoryStream data = new();

        foreach (PdfNamedColorant colorant in spotColorants)
        {
            // The length counts the terminating zero.
            string name = (colorant.Name ?? PdfString.Empty).ToString() + '\0';
            byte[] characters = Encoding.BigEndianUnicode.GetBytes(name);

            WriteUInt32(data, (uint)name.Length);
            data.Write(characters, 0, characters.Length);
        }

        return data.ToArray();
    }

    private static byte[] CreateChannelDisplay(List<PdfNamedColorant> spotColorants, PdfColorSpaceConverter displayColorSpace)
    {
        using MemoryStream data = new();

        foreach (PdfNamedColorant colorant in spotColorants)
        {
            WriteUInt16(data, CmykDisplayColor);

            foreach (float component in GetSolidColor(colorant, displayColorSpace))
            {
                // Ink is stored as the light it leaves.
                float light = 1 - Math.Min(Math.Max(component, 0f), 1f);
                WriteUInt16(data, (ushort)Math.Round(light * ushort.MaxValue));
            }

            // The solidity in percent: the ink is transparent.
            WriteUInt16(data, 0);
            data.WriteByte(SpotChannelKind);
            data.WriteByte(0);
        }

        return data.ToArray();
    }

    /// <summary>
    /// Returns the color of <paramref name="colorant"/> at full tint in <paramref name="targetColorSpace"/>: through the
    /// Separation space showing it alone when it has one, the space naming it otherwise.
    /// </summary>
    private static float[] GetSolidColor(PdfNamedColorant colorant, PdfColorSpaceConverter targetColorSpace)
    {
        PdfTintColorSpaceConverter colorSpace = colorant.ColorSpace;
        int component = colorant.Component;

        if (colorant.Separation != null)
        {
            colorSpace = colorant.Separation;
            component = 0;
        }

        IPdfColorTransform transform = PdfColorTransformFactory.Create(
            colorSpace,
            PdfDeviceColorMapping.None,
            targetColorSpace,
            PdfDeviceColorMapping.None,
            PdfRenderingIntent.RelativeColorimetric,
            useBlackPointCompensation: true);

        var tints = new float[colorSpace.Components];
        tints[component] = 1;

        var color = new float[transform.OutputComponentCount];
        transform.Transform(tints, color);

        return color;
    }

    /// <summary>
    /// Writes the rows of one channel, unpremultiplied, ink as the light it leaves.
    /// </summary>
    private static void WriteChannel(PdfImageSamples samples, in PdfImageChannel channel, bool holdsInk, Stream output)
    {
        List<PdfImageChannel> rowChannels = [channel];

        if (samples.HasAlpha && !channel.IsAlpha)
        {
            rowChannels.Add(PdfImageChannel.Alpha);
        }

        PdfImageSamples layout = new(samples.Width, 1, samples.Format, samples.BitsPerComponent, [.. rowChannels], isPremultiplied: false);
        PdfImageSamplesConverter converter = new(samples, layout);
        Span<byte> row = layout.GetRow(0);
        int sampleBytes = samples.BitsPerComponent / BitsPerByte;
        int pixelBytes = sampleBytes * rowChannels.Count;
        var channelRow = new byte[samples.Width * sampleBytes];

        for (int rowIndex = 0; rowIndex < samples.Height; rowIndex++)
        {
            converter.Convert(samples.GetRow(rowIndex), row);

            for (int column = 0; column < samples.Width; column++)
            {
                row.Slice(column * pixelBytes, sampleBytes).CopyTo(channelRow.AsSpan(column * sampleBytes));
            }

            if (holdsInk)
            {
                for (int index = 0; index < channelRow.Length; index++)
                {
                    channelRow[index] = (byte)~channelRow[index];
                }
            }

            output.Write(channelRow, 0, channelRow.Length);
        }
    }

    private static void WriteAscii(MemoryStream stream, string text)
    {
        byte[] characters = Encoding.ASCII.GetBytes(text);
        stream.Write(characters, 0, characters.Length);
    }

    private static void WriteUInt16(MemoryStream stream, ushort value)
    {
        stream.WriteByte((byte)(value >> 8));
        stream.WriteByte((byte)value);
    }

    private static void WriteUInt32(MemoryStream stream, uint value)
    {
        WriteUInt16(stream, (ushort)(value >> 16));
        WriteUInt16(stream, (ushort)value);
    }
}
