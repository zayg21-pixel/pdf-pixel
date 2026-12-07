using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Imaging;

/// <summary>
/// Decoded image data a document keeps for reuse, in one category of its memory pool. Each piece of data kept is
/// dropped on its own by <see cref="Trim"/>, the data used longest ago first; data a decoder holds is kept.
/// </summary>
public sealed class PdfDecodedImageCache
{
    private readonly PdfClockCache<DecodedKey, PdfMemoryBlock> _blocks = new();

    internal PdfDecodedImageCache()
    {
    }

    /// <summary>
    /// Drops the data used longest ago until the data kept fits <paramref name="capacity"/> bytes; data a decoder holds
    /// is kept.
    /// </summary>
    /// <param name="capacity">The bytes of decoded image data to keep at most.</param>
    public void Trim(long capacity) => _blocks.Trim(capacity);

    /// <summary>
    /// Keeps <paramref name="block"/>, decoded from <paramref name="image"/>, under <paramref name="key"/>, held until
    /// <see cref="ReleaseDecoded"/>; the cache owns the block from now on.
    /// </summary>
    internal void PutDecoded(PdfImage image, in PdfImageCacheKey key, in PdfMemoryBlock block)
        => _blocks.Set(new DecodedKey(image, key), block, block.Memory.Length, acquire: true);

    /// <summary>
    /// Returns the data decoded from <paramref name="image"/> kept under <paramref name="key"/>, held until
    /// <see cref="ReleaseDecoded"/>, or <see langword="null"/> when the cache no longer has it.
    /// </summary>
    internal ReadOnlyMemory<byte>? AcquireDecoded(PdfImage image, in PdfImageCacheKey key)
    {
        if (!_blocks.TryAcquire(new DecodedKey(image, key), out PdfMemoryBlock block))
        {
            return null;
        }

        return block.Memory;
    }

    /// <summary>
    /// Ends one hold of the data decoded from <paramref name="image"/> under <paramref name="key"/>: it may be dropped
    /// by <see cref="Trim"/> once no decoder holds it.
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
