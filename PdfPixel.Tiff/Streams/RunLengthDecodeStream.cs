using System;
using System.IO;

namespace PdfPixel.Tiff.Streams;

/// <summary>
/// Forward-only stream that decodes PackBits run-length data.
/// </summary>
public sealed class RunLengthDecodeStream : Stream
{
    private const int NoOperationLength = 128;
    private const int InputBufferSize = 4096;

    private readonly Stream _baseStream;
    private readonly bool _leaveOpen;
    private readonly bool _endsAtNoOperation;
    private readonly byte[] _input = new byte[InputBufferSize];
    private int _inputIndex;
    private int _inputCount;
    private bool _endOfStream;
    private int _repeatCount;
    private byte _repeatByte;
    private int _literalCount;

    /// <summary>
    /// Initializes the decoder wrapping the given run-length encoded stream.
    /// </summary>
    /// <param name="baseStream">Run-length encoded stream.</param>
    /// <param name="leaveOpen">Leave the underlying stream open when disposing.</param>
    /// <param name="endsAtNoOperation">When true, a length byte of 128 ends the data; otherwise it is skipped.</param>
    public RunLengthDecodeStream(Stream baseStream, bool leaveOpen, bool endsAtNoOperation)
    {
        _baseStream = baseStream ?? throw new ArgumentNullException(nameof(baseStream));
        _leaveOpen = leaveOpen;
        _endsAtNoOperation = endsAtNoOperation;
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
        if (buffer == null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }

        return ReadInto(buffer.AsSpan(offset, count));
    }

#if !NETSTANDARD2_0
    /// <inheritdoc/>
    public override int Read(Span<byte> buffer) => ReadInto(buffer);
#endif

    /// <summary>
    /// Decodes up to the length of <paramref name="destination"/> bytes into it; returns how many were decoded.
    /// </summary>
    private int ReadInto(in Span<byte> destination)
    {
        int bytesRead = 0;

        while (bytesRead < destination.Length && !_endOfStream)
        {
            if (_repeatCount > 0)
            {
                int repeated = Math.Min(_repeatCount, destination.Length - bytesRead);
                destination.Slice(bytesRead, repeated).Fill(_repeatByte);
                _repeatCount -= repeated;
                bytesRead += repeated;
            }
            else if (_literalCount > 0)
            {
                if (_inputIndex == _inputCount && !FillInput())
                {
                    _endOfStream = true;
                }
                else
                {
                    int copied = Math.Min(Math.Min(_literalCount, _inputCount - _inputIndex), destination.Length - bytesRead);
                    _input.AsSpan(_inputIndex, copied).CopyTo(destination.Slice(bytesRead));
                    _inputIndex += copied;
                    _literalCount -= copied;
                    bytesRead += copied;
                }
            }
            else
            {
                ReadRunHeader();
            }
        }

        return bytesRead;
    }

    /// <summary>
    /// Reads the length byte of the next run, and the byte a repeated run repeats.
    /// </summary>
    private void ReadRunHeader()
    {
        int lengthByte = ReadInputByte();

        if (lengthByte == -1)
        {
            _endOfStream = true;
        }
        else if (lengthByte == NoOperationLength)
        {
            _endOfStream = _endsAtNoOperation;
        }
        else if (lengthByte < NoOperationLength)
        {
            _literalCount = lengthByte + 1;
        }
        else
        {
            int repeatedByte = ReadInputByte();

            if (repeatedByte == -1)
            {
                _endOfStream = true;
            }
            else
            {
                _repeatCount = 257 - lengthByte;
                _repeatByte = (byte)repeatedByte;
            }
        }
    }

    /// <summary>
    /// Returns the next byte of the encoded data, or -1 at its end.
    /// </summary>
    private int ReadInputByte()
    {
        if (_inputIndex == _inputCount && !FillInput())
        {
            return -1;
        }

        return _input[_inputIndex++];
    }

    /// <summary>
    /// Reads the next block of the encoded data into the input buffer; returns false at its end.
    /// </summary>
    private bool FillInput()
    {
        _inputIndex = 0;
        _inputCount = _baseStream.Read(_input, 0, _input.Length);

        return _inputCount > 0;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_leaveOpen)
        {
            _baseStream.Dispose();
        }

        base.Dispose(disposing);
    }
}
