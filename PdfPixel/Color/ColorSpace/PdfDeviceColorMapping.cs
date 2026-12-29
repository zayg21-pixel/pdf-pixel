using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// Color spaces that device color values are interpreted in. A device color space without one is converted as is.
/// </summary>
public sealed class PdfDeviceColorMapping : IEquatable<PdfDeviceColorMapping>
{
    /// <summary>
    /// Mapping that converts every device color space as is.
    /// </summary>
    public static readonly PdfDeviceColorMapping None = new(null, null, null);

    /// <summary>
    /// Initializes the mapping of DeviceGray, DeviceRGB and DeviceCMYK values.
    /// </summary>
    /// <param name="gray">The color space of one component DeviceGray values are in, or <see langword="null"/>.</param>
    /// <param name="rgb">The color space of three components DeviceRGB values are in, or <see langword="null"/>.</param>
    /// <param name="cmyk">The color space of four components DeviceCMYK values are in, or <see langword="null"/>.</param>
    /// <exception cref="ArgumentException">A color space has the wrong number of components.</exception>
    public PdfDeviceColorMapping(PdfColorSpaceConverter? gray, PdfColorSpaceConverter? rgb, PdfColorSpaceConverter? cmyk)
    {
        ValidateColorSpace(gray, 1, nameof(gray));
        ValidateColorSpace(rgb, 3, nameof(rgb));
        ValidateColorSpace(cmyk, 4, nameof(cmyk));

        Gray = gray;
        Rgb = rgb;
        Cmyk = cmyk;
    }

    /// <summary>
    /// Color space DeviceGray values are interpreted in, or null when they are converted as is.
    /// </summary>
    public PdfColorSpaceConverter? Gray { get; }

    /// <summary>
    /// Color space DeviceRGB values are interpreted in, or null when they are converted as is.
    /// </summary>
    public PdfColorSpaceConverter? Rgb { get; }

    /// <summary>
    /// Color space DeviceCMYK values are interpreted in, or null when they are converted as is.
    /// </summary>
    public PdfColorSpaceConverter? Cmyk { get; }

    /// <summary>
    /// Returns the mapping that gives each device color space the color space of <paramref name="mapping"/>, otherwise
    /// the one of <paramref name="fallback"/>.
    /// </summary>
    /// <param name="mapping">The mapping that decides first.</param>
    /// <param name="fallback">The mapping that decides the device color spaces <paramref name="mapping"/> leaves.</param>
    public static PdfDeviceColorMapping Resolve(PdfDeviceColorMapping mapping, PdfDeviceColorMapping fallback)
    {
        if (mapping == null)
        {
            throw new ArgumentNullException(nameof(mapping));
        }

        if (fallback == null)
        {
            throw new ArgumentNullException(nameof(fallback));
        }

        return new PdfDeviceColorMapping(mapping.Gray ?? fallback.Gray, mapping.Rgb ?? fallback.Rgb, mapping.Cmyk ?? fallback.Cmyk);
    }

    /// <summary>
    /// Returns the mapping with the device color space of the component count of <paramref name="colorSpace"/>
    /// interpreted in it.
    /// </summary>
    /// <param name="colorSpace">A color space of 1, 3 or 4 components.</param>
    /// <exception cref="ArgumentException">The color space has another number of components.</exception>
    public PdfDeviceColorMapping WithColorSpace(PdfColorSpaceConverter colorSpace)
    {
        if (colorSpace == null)
        {
            throw new ArgumentNullException(nameof(colorSpace));
        }

        switch (colorSpace.Components)
        {
            case 1:
            {
                return new PdfDeviceColorMapping(colorSpace, Rgb, Cmyk);
            }
            case 3:
            {
                return new PdfDeviceColorMapping(Gray, colorSpace, Cmyk);
            }
            case 4:
            {
                return new PdfDeviceColorMapping(Gray, Rgb, colorSpace);
            }
            default:
            {
                throw new ArgumentException("No device color space has the number of components of the color space.", nameof(colorSpace));
            }
        }
    }

    /// <summary>
    /// Returns the color space the values of <paramref name="converter"/> are interpreted in: the mapped color space
    /// for a device color space that has one, otherwise <see langword="null"/>.
    /// </summary>
    public PdfColorSpaceConverter? Find(PdfColorSpaceConverter converter)
    {
        switch (converter)
        {
            case PdfDeviceGrayColorSpaceConverter:
            {
                return Gray;
            }
            case PdfDeviceRgbColorSpaceConverter:
            {
                return Rgb;
            }
            case PdfDeviceCmykColorSpaceConverter:
            {
                return Cmyk;
            }
            default:
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Returns the color space the values of <paramref name="converter"/> are in: the mapped color space for a device
    /// color space that has one, otherwise <paramref name="converter"/>.
    /// </summary>
    public PdfColorSpaceConverter Interpret(PdfColorSpaceConverter converter)
    {
        PdfColorSpaceConverter? mappedColorSpace = Find(converter);

        if (mappedColorSpace == null)
        {
            return converter;
        }
        else
        {
            return mappedColorSpace;
        }
    }

    private static void ValidateColorSpace(PdfColorSpaceConverter? colorSpace, int componentCount, string parameterName)
    {
        if (colorSpace != null && colorSpace.Components != componentCount)
        {
            throw new ArgumentException($"A color space for this device color space must have {componentCount} components.", parameterName);
        }
    }

    /// <inheritdoc/>
    public bool Equals(PdfDeviceColorMapping? other)
    {
        return other != null
            && ReferenceEquals(Gray, other.Gray)
            && ReferenceEquals(Rgb, other.Rgb)
            && ReferenceEquals(Cmyk, other.Cmyk);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as PdfDeviceColorMapping);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(Gray), RuntimeHelpers.GetHashCode(Rgb), RuntimeHelpers.GetHashCode(Cmyk));
}
