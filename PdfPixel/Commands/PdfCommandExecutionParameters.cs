using PdfPixel.Color;
using PdfPixel.Imaging;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Commands;

/// <summary>
/// Execution parameters for <see cref="Execution.PdfCommandExecutionContext"/>.
/// Contains <see cref="IPdfCommand"/> specific parameters that can change between command execution.
/// </summary>
public class PdfCommandExecutionParameters : IEquatable<PdfCommandExecutionParameters>, ICloneable
{
    /// <summary>
    /// If true - antialiazing will be enabled for rendering useful for CPU rendering to avoid jagged edges.
    /// </summary>
    public bool Antialias { get; set; } = true;

    /// <summary>
    /// The edge length, in samples, of the tiles images are decoded into when their encoding has no tiles of its own,
    /// and the largest step of a tiling pattern cell, in device pixels.
    /// </summary>
    public int ImageTileSize { get; set; } = 1024;

    /// <summary>
    /// The color spaces device gray, RGB and CMYK values are converted with.
    /// </summary>
    public PdfDeviceProfiles DeviceProfiles { get; set; } = PdfDeviceProfiles.Default;

    /// <summary>
    /// When the decoded data of the images drawn is dropped. Defaults to <see cref="PdfImageCacheMode.Automatic"/>.
    /// </summary>
    public PdfImageCacheMode ImageCacheMode { get; set; } = PdfImageCacheMode.Automatic;

    /// <summary>
    /// The bytes of decoded image data kept after a draw in <see cref="PdfImageCacheMode.Automatic"/> mode.
    /// </summary>
    public long ImageCacheCapacity { get; set; } = 32 * 1024 * 1024;

    /// <inheritdoc />
    public bool Equals(PdfCommandExecutionParameters? other)
    {
        if (ReferenceEquals(null, other))
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return Antialias == other.Antialias
            && ImageTileSize == other.ImageTileSize
            && ReferenceEquals(DeviceProfiles, other.DeviceProfiles)
            && ImageCacheMode == other.ImageCacheMode
            && ImageCacheCapacity == other.ImageCacheCapacity;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as PdfCommandExecutionParameters);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Antialias,
            ImageTileSize,
            RuntimeHelpers.GetHashCode(DeviceProfiles),
            ImageCacheMode,
            ImageCacheCapacity);
    }

    /// <summary>
    /// Determines whether two <see cref="PdfCommandExecutionParameters"/> instances are equal.
    /// </summary>
    public static bool operator ==(PdfCommandExecutionParameters? left, PdfCommandExecutionParameters? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        return left?.Equals(right) ?? false;
    }

    /// <summary>
    /// Determines whether two <see cref="PdfCommandExecutionParameters"/> instances are not equal.
    /// </summary>
    public static bool operator !=(PdfCommandExecutionParameters left, PdfCommandExecutionParameters right) => !(left == right);

    /// <inheritdoc/>
    public PdfCommandExecutionParameters Clone()
    {
        return new()
        {
            Antialias = Antialias,
            ImageTileSize = ImageTileSize,
            DeviceProfiles = DeviceProfiles,
            ImageCacheMode = ImageCacheMode,
            ImageCacheCapacity = ImageCacheCapacity
        };
    }

    object ICloneable.Clone() => Clone();
}
