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
    private readonly bool _ignoreDispose;

    internal PdfMemoryBlock(PdfMemoryArray array, int offset, int length, int size, int category, int generation)
        : this(array, array.Bytes, offset, length, size, category, generation)
    {
    }

    internal PdfMemoryBlock(PdfMemoryArray array, byte[] bytes, int offset, int length, int size, int category, int generation)
    {
        _array = array;
        _segment = new ArraySegment<byte>(bytes, offset, length);
        _size = size;
        _category = category;
        _generation = generation;
    }

    private PdfMemoryBlock(in PdfMemoryBlock block, ref readonly ArraySegment<byte> segment, bool ignoreDispose)
    {
        _array = block._array;
        _segment = segment;
        _size = block._size;
        _category = block._category;
        _generation = block._generation;
        _ignoreDispose = ignoreDispose;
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
    internal PdfMemoryBlock WithLength(int length)
    {
        byte[]? bytes = _segment.Array;

        if (bytes == null)
        {
            return this;
        }

        ArraySegment<byte> segment = new(bytes, _segment.Offset, length);

        return new PdfMemoryBlock(this, in segment, _ignoreDispose);
    }

    /// <summary>
    /// Returns a block over the same bytes that disposing does not return to the pool. Valid until this block is disposed.
    /// </summary>
    internal PdfMemoryBlock Shared() => new(this, in _segment, ignoreDispose: true);

    /// <inheritdoc />
    public void Dispose()
    {
        if (!_ignoreDispose)
        {
            _array.Pool.Release(_array, _segment.Offset, _size, _category, _generation);
        }
    }
}
