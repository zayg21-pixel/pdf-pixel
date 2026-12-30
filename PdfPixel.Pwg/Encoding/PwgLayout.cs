using System;

namespace PdfPixel.Pwg.Encoding;

/// <summary>
/// How the samples of a page are laid out (PWG 5102.4 5.1.3).
/// </summary>
internal static class PwgLayout
{
    private const int BitsPerByte = 8;
    private const int ShortBitDepth = 16;

    /// <summary>
    /// Checks that a file can hold the bitmap of a page.
    /// </summary>
    /// <exception cref="ArgumentException">A page cannot have these dimensions, resolution or bit depth.</exception>
    public static void Validate(PwgPageInfo info)
    {
        if (info.Width <= 0 || info.Height <= 0)
        {
            throw new ArgumentException("The page holds no pixels.", nameof(info));
        }

        if (info.HorizontalResolution <= 0 || info.VerticalResolution <= 0)
        {
            throw new ArgumentException("The resolution of the page is not valid.", nameof(info));
        }

        bool isBilevel = info.BitDepth == 1 && GetComponentCount(info.ColorType) == 1;

        if (!isBilevel && info.BitDepth != BitsPerByte && info.BitDepth != ShortBitDepth)
        {
            throw new ArgumentException($"A page of color type {info.ColorType} does not hold samples of {info.BitDepth} bits.", nameof(info));
        }

        if (info.Width > (int.MaxValue - BitsPerByte) / GetBitsPerPixel(info.BitDepth, info.ColorType))
        {
            throw new ArgumentException("The page is too wide.", nameof(info));
        }
    }

    public static int GetBitsPerPixel(int bitDepth, PwgColorType colorType) => bitDepth * GetComponentCount(colorType);

    public static int GetRowBytes(int width, int bitDepth, PwgColorType colorType)
        => ((width * GetBitsPerPixel(bitDepth, colorType)) + BitsPerByte - 1) / BitsPerByte;

    /// <summary>
    /// Returns the number of bytes compressed as one color, one for the eight pixels of a byte of bilevel samples.
    /// </summary>
    public static int GetColorBytes(int bitDepth, PwgColorType colorType) => Math.Max(1, GetBitsPerPixel(bitDepth, colorType) / BitsPerByte);

    public static int GetComponentCount(PwgColorType colorType)
    {
        switch (colorType)
        {
            case PwgColorType.Gray:
            case PwgColorType.Black:
            {
                return 1;
            }
            case PwgColorType.Srgb:
            case PwgColorType.AdobeRgb:
            case PwgColorType.DeviceRgb:
            {
                return 3;
            }
            case PwgColorType.Cmyk:
            {
                return 4;
            }
            default:
            {
                throw new ArgumentOutOfRangeException(nameof(colorType), colorType, message: null);
            }
        }
    }

    /// <summary>
    /// Returns the number the header names the color type with.
    /// </summary>
    public static int GetColorSpace(PwgColorType colorType)
    {
        switch (colorType)
        {
            case PwgColorType.DeviceRgb:
            {
                return 1;
            }
            case PwgColorType.Black:
            {
                return 3;
            }
            case PwgColorType.Cmyk:
            {
                return 6;
            }
            case PwgColorType.Gray:
            {
                return 18;
            }
            case PwgColorType.Srgb:
            {
                return 19;
            }
            case PwgColorType.AdobeRgb:
            {
                return 20;
            }
            default:
            {
                throw new ArgumentOutOfRangeException(nameof(colorType), colorType, message: null);
            }
        }
    }
}
