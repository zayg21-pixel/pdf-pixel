using System;
using System.Buffers.Binary;
using System.IO.Hashing;

namespace PdfPixel.Imaging;

/// <summary>
/// Identifies an inline image by the 128-bit hash of its entries and data.
/// </summary>
internal readonly struct InlineImageKey : IEquatable<InlineImageKey>
{
    /// <summary>
    /// Initializes a new <see cref="InlineImageKey"/> from the <paramref name="content"/> of an inline image: the bytes
    /// from the start of its entries to the end of its data.
    /// </summary>
    public InlineImageKey(in ReadOnlySpan<byte> content)
    {
        Span<byte> hash = stackalloc byte[2 * sizeof(ulong)];
        XxHash128.Hash(content, hash);

        HighHash = BinaryPrimitives.ReadUInt64BigEndian(hash);
        LowHash = BinaryPrimitives.ReadUInt64BigEndian(hash.Slice(sizeof(ulong)));
    }

    /// <summary>
    /// Upper half of the hash.
    /// </summary>
    public ulong HighHash { get; }

    /// <summary>
    /// Lower half of the hash.
    /// </summary>
    public ulong LowHash { get; }

    /// <inheritdoc/>
    public bool Equals(InlineImageKey other) => HighHash == other.HighHash && LowHash == other.LowHash;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is InlineImageKey other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => LowHash.GetHashCode();

    /// <summary>
    /// Determines whether two keys identify the same inline image.
    /// </summary>
    public static bool operator ==(in InlineImageKey left, in InlineImageKey right) => left.Equals(right);

    /// <summary>
    /// Determines whether two keys identify different inline images.
    /// </summary>
    public static bool operator !=(in InlineImageKey left, in InlineImageKey right) => !left.Equals(right);
}
