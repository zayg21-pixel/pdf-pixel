using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Icc;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace PdfPixel.Imaging.Export;

/// <summary>
/// The color channels of samples to export, in the order an image file stores them.
/// </summary>
internal sealed class PdfImageExportChannels
{
    private const int RgbChannelCount = 3;

    private PdfImageExportChannels(PdfImageExportColorModel colorModel, List<PdfImageChannel> channels, List<PdfImageChannel> colorants)
    {
        ColorModel = colorModel;
        Channels = channels;
        Colorants = colorants;
    }

    public PdfImageExportColorModel ColorModel { get; }

    /// <summary>
    /// Gets the channels of the color model without alpha: gray; red, green and blue; cyan, magenta, yellow and black; or
    /// the inks in the order of the samples.
    /// </summary>
    public IReadOnlyList<PdfImageChannel> Channels { get; }

    /// <summary>
    /// Gets the channels of the colorants held besides <see cref="Channels"/>, in the order of the samples.
    /// </summary>
    public IReadOnlyList<PdfImageChannel> Colorants { get; }

    /// <summary>
    /// Gets the names of the colorants that inks lack to be CMYK, none for inks of a Separation or DeviceN space.
    /// </summary>
    public IReadOnlyList<PdfString> MissingColorants { get; private set; } = [];

    /// <summary>
    /// Matches the channels of <paramref name="samples"/> with the components of <paramref name="colorSpace"/>.
    /// </summary>
    /// <exception cref="NotSupportedException">The channels are neither gray, RGB nor inks.</exception>
    public static PdfImageExportChannels Match(PdfImageSamples samples, PdfColorSpaceConverter? colorSpace)
    {
        List<PdfImageChannel> channels = [];
        var hasComponents = false;

        foreach (PdfImageChannel channel in samples.Channels)
        {
            if (!channel.IsAlpha)
            {
                channels.Add(channel);
                hasComponents = hasComponents || channel.ComponentIndex != null;
            }
        }

        if (channels.Count == 0)
        {
            return new PdfImageExportChannels(PdfImageExportColorModel.None, [], []);
        }

        var colorModel = PdfImageExportColorModel.Cmyk;

        if (hasComponents)
        {
            if (colorSpace == null)
            {
                throw new NotSupportedException("Channels holding color components need a color space.");
            }

            colorModel = GetColorModel(colorSpace);
        }

        switch (colorModel)
        {
            case PdfImageExportColorModel.Gray:
            {
                return MatchComponents(colorModel, channels, componentCount: 1);
            }
            case PdfImageExportColorModel.Rgb:
            {
                return MatchComponents(colorModel, channels, RgbChannelCount);
            }
            case PdfImageExportColorModel.Cmyk:
            {
                return MatchCmyk(channels);
            }
            case PdfImageExportColorModel.Inks:
            {
                return new PdfImageExportChannels(colorModel, channels, []);
            }
            default:
            {
                throw new NotSupportedException($"Samples in {colorSpace} cannot be exported.");
            }
        }
    }

    /// <summary>
    /// Returns whether the alpha of the first <paramref name="rowCount"/> rows of <paramref name="samples"/> is opaque.
    /// </summary>
    /// <param name="samples">Integer samples with an alpha channel.</param>
    /// <param name="rowCount">Number of rows to look at.</param>
    public static bool IsOpaque(PdfImageSamples samples, int rowCount)
    {
        int channelCount = samples.Channels.Count;
        int bitsPerComponent = samples.BitsPerComponent;
        uint opaque = (1u << bitsPerComponent) - 1u;
        int alphaIndex = 0;

        while (!samples.Channels[alphaIndex].IsAlpha)
        {
            alphaIndex++;
        }

        for (int rowIndex = 0; rowIndex < rowCount; rowIndex++)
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

    /// <summary>
    /// Returns the ICC profile describing the channels in <paramref name="colorSpace"/>, or <see langword="null"/> when
    /// it has none for their color model.
    /// </summary>
    public byte[]? GetProfileData(PdfColorSpaceConverter? colorSpace)
    {
        if (ColorModel != PdfImageExportColorModel.Inks
            && colorSpace is PdfIccColorSpaceConverter iccColorSpace
            && iccColorSpace.Profile?.ChannelsCount == iccColorSpace.Components
            && GetColorModel(iccColorSpace) == ColorModel)
        {
            return iccColorSpace.ProfileData;
        }

        return null;
    }

    private static PdfImageExportChannels MatchComponents(PdfImageExportColorModel colorModel, List<PdfImageChannel> channels, int componentCount)
    {
        List<PdfImageChannel> components = [];
        List<PdfImageChannel> colorants = [.. channels];

        for (int index = 0; index < componentCount; index++)
        {
            PdfImageChannel component = PdfImageChannel.Component(index);

            if (!colorants.Remove(component))
            {
                throw new NotSupportedException($"The samples hold no channel {component}.");
            }

            components.Add(component);
        }

        ValidateColorants(colorants);

        return new PdfImageExportChannels(colorModel, components, colorants);
    }

    /// <summary>
    /// Returns the channels as CMYK and the colorants besides, or as inks when one of the four is missing.
    /// </summary>
    private static PdfImageExportChannels MatchCmyk(List<PdfImageChannel> channels)
    {
        List<PdfImageChannel> components = [];
        List<PdfImageChannel> colorants = [.. channels];
        List<PdfString> missingColorants = [];

        for (int component = 0; component < PdfTintColorSpaceConverter.CmykColorantNames.Count; component++)
        {
            if (FindCmykChannel(channels, component) is PdfImageChannel channel)
            {
                components.Add(channel);
                colorants.Remove(channel);
            }
            else
            {
                missingColorants.Add(PdfTintColorSpaceConverter.CmykColorantNames[component]);
            }
        }

        if (missingColorants.Count > 0)
        {
            return new PdfImageExportChannels(PdfImageExportColorModel.Inks, channels, []) { MissingColorants = missingColorants };
        }

        ValidateColorants(colorants);

        return new PdfImageExportChannels(PdfImageExportColorModel.Cmyk, components, colorants);
    }

    /// <summary>
    /// Returns the channel holding a component of a CMYK color space, by the name of its colorant or by its index.
    /// </summary>
    private static PdfImageChannel? FindCmykChannel(IReadOnlyList<PdfImageChannel> channels, int component)
    {
        foreach (PdfImageChannel channel in channels)
        {
            if (channel.ComponentIndex == component || channel.ColorantName == PdfTintColorSpaceConverter.CmykColorantNames[component])
            {
                return channel;
            }
        }

        return null;
    }

    private static void ValidateColorants(List<PdfImageChannel> colorants)
    {
        foreach (PdfImageChannel channel in colorants)
        {
            if (channel.ComponentIndex != null)
            {
                throw new NotSupportedException($"The samples hold the channel {channel} twice, or their color space has no such component.");
            }
        }
    }

    private static PdfImageExportColorModel GetColorModel(PdfColorSpaceConverter colorSpace)
    {
        switch (colorSpace)
        {
            case PdfDeviceGrayColorSpaceConverter:
            case PdfCalibratedGrayColorSpaceConverter:
            {
                return PdfImageExportColorModel.Gray;
            }
            case PdfDeviceRgbColorSpaceConverter:
            case PdfCalibratedRgbColorSpaceConverter:
            {
                return PdfImageExportColorModel.Rgb;
            }
            case PdfDeviceCmykColorSpaceConverter:
            {
                return PdfImageExportColorModel.Cmyk;
            }
            case PdfTintColorSpaceConverter:
            {
                return PdfImageExportColorModel.Inks;
            }
            case PdfIccColorSpaceConverter iccColorSpace:
            {
                return GetIccColorModel(iccColorSpace);
            }
            default:
            {
                return PdfImageExportColorModel.None;
            }
        }
    }

    private static PdfImageExportColorModel GetIccColorModel(PdfIccColorSpaceConverter colorSpace)
    {
        if (colorSpace.Profile == null || colorSpace.Profile.ChannelsCount != colorSpace.Components)
        {
            return GetColorModel(colorSpace.Alternate);
        }

        switch (colorSpace.Profile.Header.ColorSpace)
        {
            case IccColorSpace.Gray:
            {
                return PdfImageExportColorModel.Gray;
            }
            case IccColorSpace.Rgb:
            {
                return PdfImageExportColorModel.Rgb;
            }
            case IccColorSpace.Cmyk:
            {
                return PdfImageExportColorModel.Cmyk;
            }
            case IccColorSpace.Cmy:
            {
                return PdfImageExportColorModel.Inks;
            }
            default:
            {
                return PdfImageExportColorModel.None;
            }
        }
    }
}
