using System;
using System.IO;
using System.IO.Compression;

namespace PdfPixel.Tiff.Streams;

/// <summary>
/// Forward-only stream that decodes Deflate data (RFC 1951).
/// </summary>
public sealed class FlateDecodeStream : Stream
{
    private readonly DeflateStream _deflateStream;
    private bool _endOfStream;

    /// <summary>
    /// Initializes the decoder wrapping a stream positioned after the 2-byte zlib header.
    /// </summary>
    public FlateDecodeStream(Stream baseStream)
    {
        if (baseStream == null)
        {
            throw new ArgumentNullException(nameof(baseStream));
        }

        _deflateStream = new DeflateStream(baseStream, CompressionMode.Decompress, leaveOpen: false);
    }

    /// <inheritdoc/>
    public override bool CanRead => true;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => false;

    /// <inheritdoc/>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void Flush()
    {
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count)
    {
#if NETSTANDARD2_0
        if (_endOfStream)
        {
            return 0;
        }

        try
        {
            return CountRead(_deflateStream.Read(buffer, offset, count));
        }
        catch (InvalidDataException)
        {
            _endOfStream = true;
            return 0;
        }
#else
        return Read(buffer.AsSpan(offset, count));
#endif
    }

#if !NETSTANDARD2_0
    /// <inheritdoc/>
    public override int Read(Span<byte> buffer)
    {
        if (_endOfStream)
        {
            return 0;
        }

        try
        {
            return CountRead(_deflateStream.Read(buffer));
        }
        catch (InvalidDataException)
        {
            _endOfStream = true;
            return 0;
        }
    }
#endif

    /// <summary>
    /// Returns <paramref name="bytesRead"/>, ending the stream when nothing was read.
    /// </summary>
    private int CountRead(int bytesRead)
    {
        if (bytesRead == 0)
        {
            _endOfStream = true;
        }

        return bytesRead;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _deflateStream.Dispose();
        }

        base.Dispose(disposing);
    }
}
