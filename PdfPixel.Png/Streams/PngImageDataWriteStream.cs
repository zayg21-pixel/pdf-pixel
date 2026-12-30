using PdfPixel.Png.Encoding;
using PdfPixel.Png.Parsing;
using System;
using System.IO;

namespace PdfPixel.Png.Streams;

/// <summary>
/// Forward-only stream splitting the compressed image data written to it into IDAT chunks of a PNG file.
/// </summary>
internal sealed class PngImageDataWriteStream : Stream
{
    private const int MaxChunkLength = 1 << 16;

    private readonly PngChunkWriter _chunks;
    private readonly byte[] _chunk = new byte[MaxChunkLength];
    private int _length;

    public PngImageDataWriteStream(PngChunkWriter chunks) => _chunks = chunks;

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        while (count > 0)
        {
            int copied = Math.Min(count, MaxChunkLength - _length);
            Buffer.BlockCopy(buffer, offset, _chunk, _length, copied);
            _length += copied;
            offset += copied;
            count -= copied;

            if (_length == MaxChunkLength)
            {
                Flush();
            }
        }
    }

    /// <summary>
    /// Writes the data held so far as a chunk of its own.
    /// </summary>
    public override void Flush()
    {
        if (_length > 0)
        {
            _chunks.WriteChunk(PngChunkType.ImageData, _chunk, _length);
            _length = 0;
        }
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();
}
