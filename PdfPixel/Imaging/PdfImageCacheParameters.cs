using System;

namespace PdfPixel.Imaging;

/// <summary>
/// When the decoded data of the images drawn or decoded is dropped from the document's <see cref="PdfImageCache"/>.
/// </summary>
public sealed class PdfImageCacheParameters : IEquatable<PdfImageCacheParameters>, ICloneable
{
    /// <summary>
    /// When the decoded data is dropped. Defaults to <see cref="PdfImageCacheMode.Automatic"/>.
    /// </summary>
    public PdfImageCacheMode Mode { get; set; } = PdfImageCacheMode.Automatic;

    /// <summary>
    /// The bytes of decoded image tiles kept after a draw or decode in <see cref="PdfImageCacheMode.Automatic"/> mode.
    /// </summary>
    public long TileCacheCapacity { get; set; } = 32 * 1024 * 1024;

    /// <summary>
    /// The bytes of images decoded whole kept after a draw or decode in <see cref="PdfImageCacheMode.Automatic"/> mode.
    /// </summary>
    public long WholeImageCacheCapacity { get; set; } = 32 * 1024 * 1024;

    /// <inheritdoc />
    public bool Equals(PdfImageCacheParameters? other)
    {
        if (ReferenceEquals(null, other))
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return Mode == other.Mode
            && TileCacheCapacity == other.TileCacheCapacity
            && WholeImageCacheCapacity == other.WholeImageCacheCapacity;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as PdfImageCacheParameters);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Mode, TileCacheCapacity, WholeImageCacheCapacity);

    /// <inheritdoc/>
    public PdfImageCacheParameters Clone()
    {
        return new()
        {
            Mode = Mode,
            TileCacheCapacity = TileCacheCapacity,
            WholeImageCacheCapacity = WholeImageCacheCapacity
        };
    }

    object ICloneable.Clone() => Clone();
}
