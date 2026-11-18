using System;

namespace PdfPixel.Memory;

/// <summary>
/// A block rented from a <see cref="PdfMemoryPool"/>, returned to it when disposed.
/// </summary>
public readonly struct PdfMemoryBlock : IDisposable
{
    private readonly PdfMemoryArray _array;
    private readonly int _offset;
    private readonly int _length;
    private readonly int _size;
    private readonly int _category;
    private readonly int _generation;

    internal PdfMemoryBlock(PdfMemoryArray array, int offset, int length, int size, int category, int generation)
    {
        _array = array;
        _offset = offset;
        _length = length;
        _size = size;
        _category = category;
        _generation = generation;
    }

    /// <summary>
    /// Gets the rented bytes, as many as were asked for; undefined until written.
    /// </summary>
    public Memory<byte> Memory => _array.Bytes.AsMemory(_offset, _length);

    /// <summary>
    /// Gets the array the rented bytes are part of.
    /// </summary>
    internal byte[] Bytes => _array.Bytes;

    /// <summary>
    /// Gets the position of the rented bytes in <see cref="Bytes"/>.
    /// </summary>
    internal int Offset => _offset;

    /// <summary>
    /// Returns the same block with its first <paramref name="length"/> bytes as its memory.
    /// </summary>
    internal PdfMemoryBlock WithLength(int length) => new(_array, _offset, length, _size, _category, _generation);

    /// <inheritdoc />
    public void Dispose() => _array.Pool.Release(_array, _offset, _size, _category, _generation);
}
