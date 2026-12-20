using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Imaging;

/// <summary>
/// Decoded image data a document shares between decoders, in one category of its memory pool. Data that does not fit
/// the capacity it is put with drops the data used longest ago first; data a decoder holds is kept, and so is the data
/// put last, even when it alone exceeds the capacity.
/// </summary>
public sealed class PdfDecodedImageCache
{
    private readonly PdfClockCache<DecodedKey, PdfMemoryBlock> _blocks = new();

    internal PdfDecodedImageCache()
    {
    }

    /// <summary>
    /// Keeps <paramref name="block"/>, decoded from <paramref name="image"/>, under <paramref name="key"/>, held until
    /// <see cref="ReleaseDecoded"/>, first dropping the data used longest ago that keeps it from fitting
    /// <paramref name="capacity"/> bytes; the cache owns the block from now on.
    /// </summary>
    internal void PutDecoded(PdfImage image, in PdfImageCacheKey key, in PdfMemoryBlock block, long capacity)
    {
        _blocks.Trim(capacity - block.Length);
        _blocks.Set(new DecodedKey(image, key), block, block.Length, acquire: true);
    }

    /// <summary>
    /// Returns the data decoded from <paramref name="image"/> kept under <paramref name="key"/>, held until
    /// <see cref="ReleaseDecoded"/>, or <see langword="null"/> when the cache no longer has it.
    /// </summary>
    internal PdfMemoryBlock? AcquireDecoded(PdfImage image, in PdfImageCacheKey key)
    {
        if (!_blocks.TryAcquire(new DecodedKey(image, key), out PdfMemoryBlock block))
        {
            return null;
        }

        return block;
    }

    /// <summary>
    /// Ends one hold of the data decoded from <paramref name="image"/> under <paramref name="key"/>: it is dropped once
    /// no decoder holds it.
    /// </summary>
    internal void ReleaseDecoded(PdfImage image, in PdfImageCacheKey key) => _blocks.Release(new DecodedKey(image, key));

    /// <summary>
    /// Drops every piece of data kept.
    /// </summary>
    internal void Clear() => _blocks.Clear();

    /// <summary>
    /// Identifies a piece of data kept: the image it is decoded from and which data of it.
    /// </summary>
    private readonly struct DecodedKey : IEquatable<DecodedKey>
    {
        public DecodedKey(PdfImage image, in PdfImageCacheKey key)
        {
            Image = image;
            Key = key;
        }

        public PdfImage Image { get; }

        public PdfImageCacheKey Key { get; }

        /// <inheritdoc />
        public bool Equals(DecodedKey other) => ReferenceEquals(Image, other.Image) && Key == other.Key;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is DecodedKey other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(Image), Key);
    }
}
