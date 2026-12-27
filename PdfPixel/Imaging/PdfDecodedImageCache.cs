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
    /// Keeps <paramref name="block"/>, decoded by <paramref name="decoder"/>, under <paramref name="key"/>, held until
    /// <see cref="ReleaseDecoded"/>, first dropping the data used longest ago that keeps it from fitting
    /// <paramref name="capacity"/> bytes; the cache owns the block from now on.
    /// </summary>
    internal void PutDecoded(PdfImageDecoder decoder, in PdfImageCacheKey key, in PdfMemoryBlock block, long capacity)
        => _blocks.Set(new DecodedKey(decoder, key), block, block.Length, capacity, acquire: true);

    /// <summary>
    /// Returns the data decoded by <paramref name="decoder"/> kept under <paramref name="key"/>, held until
    /// <see cref="ReleaseDecoded"/>, or <see langword="null"/> when the cache no longer has it.
    /// </summary>
    internal PdfMemoryBlock? AcquireDecoded(PdfImageDecoder decoder, in PdfImageCacheKey key)
    {
        if (!_blocks.TryAcquire(new DecodedKey(decoder, key), out PdfMemoryBlock block))
        {
            return null;
        }

        return block;
    }

    /// <summary>
    /// Ends one hold of the data decoded by <paramref name="decoder"/> under <paramref name="key"/>: it is dropped once
    /// no decoder holds it.
    /// </summary>
    internal void ReleaseDecoded(PdfImageDecoder decoder, in PdfImageCacheKey key) => _blocks.Release(new DecodedKey(decoder, key));

    /// <summary>
    /// Drops every piece of data kept.
    /// </summary>
    internal void Clear() => _blocks.Clear();

    /// <summary>
    /// Identifies a piece of data kept: the decoder of its image and which data of it.
    /// </summary>
    private readonly struct DecodedKey : IEquatable<DecodedKey>
    {
        public DecodedKey(PdfImageDecoder decoder, in PdfImageCacheKey key)
        {
            Decoder = decoder;
            Key = key;
        }

        public PdfImageDecoder Decoder { get; }

        public PdfImageCacheKey Key { get; }

        /// <inheritdoc />
        public bool Equals(DecodedKey other) => ReferenceEquals(Decoder, other.Decoder) && Key == other.Key;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is DecodedKey other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(Decoder), Key);
    }
}
