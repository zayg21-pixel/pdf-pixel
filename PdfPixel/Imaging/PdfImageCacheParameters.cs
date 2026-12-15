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

    /// <summary>
    /// The edge length, in samples, of the tiles images are decoded and cached in when their encoding has no tiles of
    /// its own.
    /// </summary>
    public int TileSize { get; set; } = 1024;

    /// <summary>
    /// The bytes of decoded samples above which an image decoded row by row streams its rows each time it is read
    /// instead of decoding them into cached tiles.
    /// </summary>
    public long RowStreamingThreshold { get; set; } = 100 * 1024 * 1024;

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
            && WholeImageCacheCapacity == other.WholeImageCacheCapacity
            && TileSize == other.TileSize
            && RowStreamingThreshold == other.RowStreamingThreshold;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as PdfImageCacheParameters);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Mode, TileCacheCapacity, WholeImageCacheCapacity, TileSize, RowStreamingThreshold);

    /// <inheritdoc/>
    public PdfImageCacheParameters Clone()
    {
        return new()
        {
            Mode = Mode,
            TileCacheCapacity = TileCacheCapacity,
            WholeImageCacheCapacity = WholeImageCacheCapacity,
            TileSize = TileSize,
            RowStreamingThreshold = RowStreamingThreshold
        };
    }

    object ICloneable.Clone() => Clone();
}
