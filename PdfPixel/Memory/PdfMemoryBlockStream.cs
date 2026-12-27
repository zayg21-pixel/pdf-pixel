using System;
using System.IO;

namespace PdfPixel.Memory;

/// <summary>
/// A read-only, seekable stream over the bytes of a <see cref="PdfMemoryBlock"/>, which it disposes when disposed.
/// </summary>
public sealed class PdfMemoryBlockStream : Stream
{
    private readonly PdfMemoryBlock _block;
    private long _position;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a stream over <paramref name="block"/>, which the stream owns from now on.
    /// </summary>
    public PdfMemoryBlockStream(in PdfMemoryBlock block) => _block = block;

    /// <inheritdoc />
    public override bool CanRead => !_isDisposed;

    /// <inheritdoc />
    public override bool CanSeek => !_isDisposed;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length => _block.Length;

    /// <summary>
    /// Gets all the bytes of the stream, whatever its position, as a shared block. Valid until the stream is disposed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The stream is disposed.</exception>
    internal PdfMemoryBlock Block
    {
        get
        {
            ThrowIfDisposed();

            return _block.Shared();
        }
    }

    /// <inheritdoc />
    public override long Position
    {
        get => _position;

        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            _position = value;
        }
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => ReadInto(buffer.AsSpan(offset, count));

#if !NETSTANDARD2_0
    /// <inheritdoc />
    public override int Read(Span<byte> buffer) => ReadInto(buffer);
#endif

    /// <inheritdoc />
    public override int ReadByte()
    {
        ThrowIfDisposed();

        if (_position >= Length)
        {
            return -1;
        }

        byte value = _block.Span[(int)_position];
        _position++;

        return value;
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin)
    {
        long position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => Length + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };

        Position = position;

        return _position;
    }

    /// <inheritdoc />
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException("The stream is read-only.");

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("The stream is read-only.");

    private void ThrowIfDisposed()
    {
        if (_isDisposed)
        {
            throw new ObjectDisposedException(nameof(PdfMemoryBlockStream));
        }
    }

    private int ReadInto(in Span<byte> buffer)
    {
        ThrowIfDisposed();

        if (_position >= Length)
        {
            return 0;
        }

        var count = (int)Math.Min(buffer.Length, Length - _position);
        _block.Span.Slice((int)_position, count).CopyTo(buffer);
        _position += count;

        return count;
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_isDisposed)
        {
            _isDisposed = true;
            _block.Dispose();
        }

        base.Dispose(disposing);
    }
}
