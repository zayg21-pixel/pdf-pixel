using System;

namespace PdfPixel.Memory;

/// <summary>
/// A block rented from a <see cref="PdfMemoryPool"/>, returned to it when disposed.
/// </summary>
public readonly struct PdfMemoryBlock : IDisposable
{
    private readonly PdfMemoryArray _array;
    private readonly ArraySegment<byte> _segment;
    private readonly int _size;
    private readonly int _category;
    private readonly int _generation;

    internal PdfMemoryBlock(PdfMemoryArray array, int offset, int length, int size, int category, int generation)
    {
        _array = array;
        _segment = new ArraySegment<byte>(array.Bytes, offset, length);
        _size = size;
        _category = category;
        _generation = generation;
    }

    /// <summary>
    /// Gets the rented bytes in the array they are part of; undefined until written.
    /// </summary>
    public ArraySegment<byte> Segment => _segment;

    /// <summary>
    /// Gets the number of rented bytes, as many as were asked for.
    /// </summary>
    public int Length => _segment.Count;

    /// <summary>
    /// Gets the rented bytes as a span.
    /// </summary>
    public Span<byte> Span => _segment.AsSpan();

    /// <summary>
    /// Returns the same block with its first <paramref name="length"/> bytes as its rented bytes.
    /// </summary>
    internal PdfMemoryBlock WithLength(int length) => new(_array, _segment.Offset, length, _size, _category, _generation);

    /// <inheritdoc />
    public void Dispose() => _array.Pool.Release(_array, _segment.Offset, _size, _category, _generation);
}
