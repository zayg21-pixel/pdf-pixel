using PdfPixel.Color.ColorSpace;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using PdfPixel.Png;
using System;

namespace PdfPixel.Canvas.Imaging;

/// <summary>
/// Loads PNG files as canvas images.
/// </summary>
internal sealed class PdfCanvasPngLoader : PdfCanvasImageLoader
{
    private const int RgbComponentCount = 3;

    public PdfCanvasPngLoader(PdfCanvasResources resources)
        : base(resources)
    {
    }

    /// <summary>
    /// Returns the image of the PNG file in <paramref name="data"/>, which it owns.
    /// </summary>
    /// <exception cref="PdfCanvasException">The file is not a valid PNG file.</exception>
    public PdfCanvasImage Load(PdfMemoryBlockStream data, PdfCanvasImageOptions options)
    {
        PngImageInfo info;

        try
        {
            data.Position = 0;
            using PngRowReader reader = new(data, PngReadingParameters.Default);
            info = reader.Info;
        }
        catch (Exception exception)
        {
            throw new PdfCanvasException("The PNG file is not valid.", exception);
        }

        PdfColorSpaceConverter colorSpace = GetColorSpace(info, options);
        PdfCanvasPngDecoder decoder = new(info, data, colorSpace, Resources.LoggerFactory, Resources.MemoryPool, Resources.ImageCache);
        int[]? colorKeyMask = GetColorKeyMask(info);

        return new PdfCanvasImage(decoder, data, options.Interpolation, GetMaskKind(info, colorKeyMask), colorKeyMask);
    }

    private PdfColorSpaceConverter GetColorSpace(PngImageInfo info, PdfCanvasImageOptions options)
    {
        PdfColorSpaceConverter colorSpace = info.ColorType switch
        {
            PngColorType.Grayscale or PngColorType.GrayscaleAlpha => PdfDeviceGrayColorSpaceConverter.Instance,
            PngColorType.Truecolor or PngColorType.TruecolorAlpha or PngColorType.IndexedColor => PdfDeviceRgbColorSpaceConverter.Instance,
            _ => throw new ArgumentOutOfRangeException(nameof(info), info.ColorType, "The PNG color type is not valid.")
        };

        if (options.UseEmbeddedProfile)
        {
            PdfIccColorSpaceConverter? embeddedColorSpace = GetProfileColorSpace(info.IccProfile, colorSpace.Components);

            if (embeddedColorSpace != null)
            {
                colorSpace = embeddedColorSpace;
            }
        }

        // Only an indexed-color image is drawn through its palette; in others it is a suggestion.
        if (info.ColorType == PngColorType.IndexedColor && info.Palette != null)
        {
            colorSpace = new PdfIndexedColorSpaceConverter(colorSpace, (info.Palette.Length / RgbComponentCount) - 1, info.Palette);
        }

        return colorSpace;
    }

    /// <summary>
    /// Returns the range of each component of the color shown transparent, or <see langword="null"/> when there is none.
    /// </summary>
    private static int[]? GetColorKeyMask(PngImageInfo info)
    {
        // Samples of fewer than 16 bits are given in the low bits.
        int mask = (1 << info.BitDepth) - 1;

        if (info.TransparentGray != null)
        {
            int gray = info.TransparentGray.Value & mask;

            return new int[] { gray, gray };
        }
        else if (info.TransparentColor != null)
        {
            PngRgbSample color = info.TransparentColor.Value;
            int red = color.Red & mask;
            int green = color.Green & mask;
            int blue = color.Blue & mask;

            return new int[] { red, red, green, green, blue, blue };
        }
        else
        {
            return null;
        }
    }

    private static PdfImageMaskKind GetMaskKind(PngImageInfo info, int[]? colorKeyMask)
    {
        if (colorKeyMask != null)
        {
            return PdfImageMaskKind.ColorKey;
        }

        return info.ColorType switch
        {
            PngColorType.GrayscaleAlpha or PngColorType.TruecolorAlpha => PdfImageMaskKind.SoftMaskInData,
            PngColorType.IndexedColor when info.PaletteAlpha != null => PdfImageMaskKind.SoftMaskInData,
            _ => PdfImageMaskKind.None
        };
    }
}
