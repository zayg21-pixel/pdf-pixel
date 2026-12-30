using PdfPixel.Png.Parsing;
using System;
using System.IO;

namespace PdfPixel.Png.Streams;

/// <summary>
/// Forward-only stream reading the compressed image data of a PNG file across its IDAT chunks.
/// </summary>
internal sealed class PngImageDataReadStream : Stream
{
    private readonly PngChunkReader _chunks;

    public PngImageDataReadStream(PngChunkReader chunks) => _chunks = chunks;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => _chunks.ReadImageData(buffer, offset, count);

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
