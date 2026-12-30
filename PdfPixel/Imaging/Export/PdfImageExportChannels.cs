using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Icc;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging.Export;

/// <summary>
/// The color channels of samples to export, in the order an image file stores them.
/// </summary>
internal sealed class PdfImageExportChannels
{
    private const int RgbChannelCount = 3;

    private PdfImageExportChannels(PdfImageExportColorModel colorModel, PdfImageChannel[] channels)
    {
        ColorModel = colorModel;
        Channels = channels;
    }

    public PdfImageExportColorModel ColorModel { get; }

    /// <summary>
    /// Gets the channels without alpha: gray; red, green and blue; or the inks in the order of the samples.
    /// </summary>
    public IReadOnlyList<PdfImageChannel> Channels { get; }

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
            return new PdfImageExportChannels(PdfImageExportColorModel.None, []);
        }

        var colorModel = PdfImageExportColorModel.Inks;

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
            case PdfImageExportColorModel.Inks:
            {
                return new PdfImageExportChannels(colorModel, [.. channels]);
            }
            default:
            {
                throw new NotSupportedException($"Samples in {colorSpace} cannot be exported.");
            }
        }
    }

    private static PdfImageExportChannels MatchComponents(PdfImageExportColorModel colorModel, List<PdfImageChannel> channels, int componentCount)
    {
        var components = new PdfImageChannel[componentCount];

        for (int index = 0; index < componentCount; index++)
        {
            components[index] = PdfImageChannel.Component(index);

            if (!channels.Contains(components[index]))
            {
                throw new NotSupportedException($"The samples hold no channel {components[index]}.");
            }
        }

        if (channels.Count != componentCount)
        {
            throw new NotSupportedException($"The samples hold {channels.Count} color channels, their color space has {componentCount}.");
        }

        return new PdfImageExportChannels(colorModel, components);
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
