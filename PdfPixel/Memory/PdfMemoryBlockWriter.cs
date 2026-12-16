using System;
using System.IO;

namespace PdfPixel.Memory;

/// <summary>
/// Bytes written into a block of a <see cref="PdfMemoryPool"/> that grows as they are appended.
/// </summary>
internal sealed class PdfMemoryBlockWriter : IDisposable
{
    private const int MinimumLength = 4096;
    private const int ReadLength = 65536;

    private readonly PdfMemoryPool _memoryPool;
    private readonly int _category;
    private PdfMemoryBlock _block;
    private int _length;
    private bool _isDetached;

    public PdfMemoryBlockWriter(PdfMemoryPool memoryPool, int initialLength, int category)
    {
        _memoryPool = memoryPool;
        _category = category;
        _block = memoryPool.Rent(Math.Max(initialLength, MinimumLength), category);
    }

    /// <summary>
    /// Gets the number of bytes written.
    /// </summary>
    public int Length => _length;

    /// <summary>
    /// Appends <paramref name="value"/>.
    /// </summary>
    public void WriteByte(byte value)
    {
        EnsureCapacity(_length + 1);
        _block.Span[_length] = value;
        _length++;
    }

    /// <summary>
    /// Appends every byte read from <paramref name="source"/> until its end, notifying <paramref name="observer"/>
    /// after each read.
    /// </summary>
    public void ReadFrom(Stream source, IPdfExecutionObserver? observer)
    {
        while (true)
        {
            if (_length == _block.Length)
            {
                int nextByte = ReadNextByte(source);

                if (nextByte < 0)
                {
                    break;
                }

                WriteByte((byte)nextByte);
            }

            int count = Math.Min(_block.Length - _length, ReadLength);
#if NETSTANDARD2_0
            ArraySegment<byte> segment = _block.Segment;
            int read = source.Read(segment.Array, segment.Offset + _length, count);
#else
            int read = source.Read(_block.Span.Slice(_length, count));
#endif

            if (read == 0)
            {
                break;
            }

            _length += read;
            observer?.Notify();
        }
    }

    /// <summary>
    /// Returns the block holding the bytes written, as long as them; the caller owns it from now on.
    /// </summary>
    public PdfMemoryBlock Detach()
    {
        _isDetached = true;

        return _block.WithLength(_length);
    }

    /// <summary>
    /// Returns the next byte of <paramref name="source"/>, or -1 at its end.
    /// </summary>
#if NETSTANDARD2_0
    private static int ReadNextByte(Stream source) => source.ReadByte();
#else
    private static int ReadNextByte(Stream source)
    {
        Span<byte> nextByte = stackalloc byte[1];

        if (source.Read(nextByte) == 0)
        {
            return -1;
        }

        return nextByte[0];
    }
#endif

    private void EnsureCapacity(int length)
    {
        if (length > _block.Length)
        {
            PdfMemoryBlock larger = _memoryPool.Rent(Math.Max(length, _block.Length * 2), _category);
            _block.Span.Slice(0, _length).CopyTo(larger.Span);
            _block.Dispose();
            _block = larger;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (!_isDetached)
        {
            _block.Dispose();
        }
    }
}
