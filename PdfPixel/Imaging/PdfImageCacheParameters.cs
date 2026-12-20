using System;

namespace PdfPixel.Imaging;

/// <summary>
/// How the decoded data of the images drawn or decoded is kept in the document's <see cref="PdfImageCache"/>.
/// </summary>
public sealed class PdfImageCacheParameters : IEquatable<PdfImageCacheParameters>, ICloneable
{
    /// <summary>
    /// The bytes of decoded image tiles <see cref="PdfImageCache.Tiles"/> keeps: a tile decoded that does not fit drops
    /// the tiles used longest ago first, and the tile decoded last is kept even when it alone exceeds them.
    /// </summary>
    public long TileCacheCapacity { get; set; } = 32 * 1024 * 1024;

    /// <summary>
    /// The bytes of images decoded whole <see cref="PdfImageCache.WholeImages"/> keeps: an image decoded that does not
    /// fit drops the images used longest ago first, and the image decoded last is kept even when it alone exceeds them.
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

        return TileCacheCapacity == other.TileCacheCapacity
            && WholeImageCacheCapacity == other.WholeImageCacheCapacity
            && TileSize == other.TileSize
            && RowStreamingThreshold == other.RowStreamingThreshold;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as PdfImageCacheParameters);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(TileCacheCapacity, WholeImageCacheCapacity, TileSize, RowStreamingThreshold);

    /// <inheritdoc/>
    public PdfImageCacheParameters Clone()
    {
        return new()
        {
            TileCacheCapacity = TileCacheCapacity,
            WholeImageCacheCapacity = WholeImageCacheCapacity,
            TileSize = TileSize,
            RowStreamingThreshold = RowStreamingThreshold
        };
    }

    object ICloneable.Clone() => Clone();
}
