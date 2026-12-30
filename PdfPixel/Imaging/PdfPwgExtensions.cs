using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Export;
using PdfPixel.Pwg;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging;

/// <summary>
/// Export of <see cref="PdfImageSamples"/> to PWG Raster files.
/// </summary>
public static class PdfPwgExtensions
{
    private const int BlackComponent = 3;

    /// <summary>
    /// Writes the next rows of the page being written. Rows below its last one are ignored, so a single band can be
    /// drawn again for each part of the page. Alpha is left out.
    /// </summary>
    /// <param name="writer">Writer of the file, a page of it begun.</param>
    /// <param name="band">
    /// Samples as wide as the page and of its bit depth, holding the channels of its color type in any order: components,
    /// or for CMYK and black also the colorants named Cyan, Magenta, Yellow and Black.
    /// </param>
    /// <exception cref="ArgumentException">The width, format or bit depth of the band is not that of the page.</exception>
    /// <exception cref="NotSupportedException">The channels of the band are not those of the page, or it is not opaque.</exception>
    /// <exception cref="InvalidOperationException">No page has begun, or it has all its rows.</exception>
    public static void WriteBand(this PwgWriter writer, PdfImageSamples band)
    {
        if (writer == null)
        {
            throw new ArgumentNullException(nameof(writer));
        }

        if (band == null)
        {
            throw new ArgumentNullException(nameof(band));
        }

        PwgPageInfo? page = writer.Page;

        if (page == null)
        {
            throw new InvalidOperationException("No page has begun.");
        }

        if (writer.RemainingRows == 0)
        {
            throw new InvalidOperationException("The page has all its rows.");
        }

        if (band.Width != page.Width)
        {
            throw new ArgumentException($"The band is {band.Width} pixels wide, the page {page.Width}.", nameof(band));
        }

        if (band.Format != PdfImageSampleFormat.Integer || band.BitsPerComponent != page.BitDepth)
        {
            throw new ArgumentException($"The band does not hold integer samples of {page.BitDepth} bits.", nameof(band));
        }

        int rowCount = Math.Min(band.Height, writer.RemainingRows);
        PdfImageChannel[] channels = [.. GetChannels(band, page.ColorType)];

        if (band.HasAlpha && !PdfImageExportChannels.IsOpaque(band, rowCount))
        {
            throw new NotSupportedException("A PWG Raster page is opaque.");
        }

        PdfImageSamples layout = new(band.Width, 1, band.Format, band.BitsPerComponent, channels, isPremultiplied: false);
        PdfImageSamplesConverter converter = new(band, layout);
        Span<byte> row = layout.GetRow(0);

        for (int rowIndex = 0; rowIndex < rowCount; rowIndex++)
        {
            converter.Convert(band.GetRow(rowIndex), row);
            writer.WriteRow(row);
        }
    }

    /// <summary>
    /// Returns the matrix from the pixels of the upright page to those the file stores: the identity, except for a back
    /// side the printer expects turned.
    /// </summary>
    public static PdfMatrix GetBitmapMatrix(this PwgPageInfo page)
    {
        if (page == null)
        {
            throw new ArgumentNullException(nameof(page));
        }

        float scaleX = 1;
        float scaleY = 1;
        float translateX = 0;
        float translateY = 0;

        if (page.IsMirroredHorizontally)
        {
            scaleX = -1;
            translateX = page.Width;
        }

        if (page.IsMirroredVertically)
        {
            scaleY = -1;
            translateY = page.Height;
        }

        return PdfMatrix.CreateScaleTranslation(scaleX, scaleY, translateX, translateY);
    }

    /// <summary>
    /// Returns the channels of a band in the order a page of <paramref name="colorType"/> stores them.
    /// </summary>
    private static IReadOnlyList<PdfImageChannel> GetChannels(PdfImageSamples band, PwgColorType colorType)
    {
        switch (colorType)
        {
            case PwgColorType.Gray:
            {
                return MatchChannels(band, PdfDeviceGrayColorSpaceConverter.Instance, PdfImageExportColorModel.Gray);
            }
            case PwgColorType.Srgb:
            case PwgColorType.AdobeRgb:
            case PwgColorType.DeviceRgb:
            {
                return MatchChannels(band, PdfDeviceRgbColorSpaceConverter.Instance, PdfImageExportColorModel.Rgb);
            }
            case PwgColorType.Cmyk:
            {
                return MatchChannels(band, PdfDeviceCmykColorSpaceConverter.Instance, PdfImageExportColorModel.Cmyk);
            }
            case PwgColorType.Black:
            {
                return MatchBlack(band);
            }
            default:
            {
                throw new ArgumentOutOfRangeException(nameof(colorType), colorType, message: null);
            }
        }
    }

    private static IReadOnlyList<PdfImageChannel> MatchChannels(PdfImageSamples band, PdfColorSpaceConverter colorSpace, PdfImageExportColorModel colorModel)
    {
        PdfImageExportChannels channels = PdfImageExportChannels.Match(band, colorSpace);

        if (channels.Colorants.Count > 0)
        {
            throw new NotSupportedException($"A PWG Raster page holds no channel {channels.Colorants[0]}.");
        }

        if (colorModel == PdfImageExportColorModel.Cmyk && channels.MissingColorants.Count > 0)
        {
            throw new NotSupportedException($"The samples hold no channel for {string.Join(", ", channels.MissingColorants)}.");
        }

        if (channels.ColorModel != colorModel)
        {
            throw new NotSupportedException("The samples do not hold the channels of the color type of the page.");
        }

        return channels.Channels;
    }

    /// <summary>
    /// Returns the only color channel of a band: the colorant named Black, or the component of its color space.
    /// </summary>
    private static PdfImageChannel[] MatchBlack(PdfImageSamples band)
    {
        List<PdfImageChannel> channels = [];

        foreach (PdfImageChannel channel in band.Channels)
        {
            if (!channel.IsAlpha)
            {
                channels.Add(channel);
            }
        }

        if (channels.Count != 1
            || (channels[0].ComponentIndex != 0 && channels[0].ColorantName != PdfTintColorSpaceConverter.CmykColorantNames[BlackComponent]))
        {
            throw new NotSupportedException("A black page is written from samples holding black alone.");
        }

        return [.. channels];
    }
}
