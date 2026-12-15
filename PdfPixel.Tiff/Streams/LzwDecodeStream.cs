using System;
using System.IO;

namespace PdfPixel.Tiff.Streams;

/// <summary>
/// Forward-only stream that decodes MSB-first LZW with 9 to 12 bit codes (TIFF 6.0, Section 13).
/// </summary>
public sealed class LzwDecodeStream : Stream
{
    private const int ClearCode = 256;
    private const int EndOfDataCode = 257;
    private const int FirstEntryCode = EndOfDataCode + 1;
    private const int InitialCodeLength = 9;
    private const int MaxCodeLength = 12;
    private const int MaxDictionarySize = 1 << MaxCodeLength;
    private const int InputBufferSize = 4096;

    private const int NineBitBoundary = 511;
    private const int TenBitBoundary = 1023;
    private const int ElevenBitBoundary = 2047;

    private readonly Stream _inner;
    private readonly bool _leaveOpen;
    private readonly bool _earlyChange;

    // Each entry is the entry of its prefix plus one byte: the strings are read back from their last byte.
    private readonly int[] _prefixes = new int[MaxDictionarySize];
    private readonly byte[] _suffixes = new byte[MaxDictionarySize];
    private readonly byte[] _firstBytes = new byte[MaxDictionarySize];
    private readonly int[] _lengths = new int[MaxDictionarySize];

    private readonly byte[] _input = new byte[InputBufferSize];
    private int _inputIndex;
    private int _inputCount;

    // Bit buffer, consumed MSB-first.
    private int _bitBuffer;
    private int _bitCount;

    private int _currentCodeLength;
    private int _nextCode;
    private int _previousCode;
    private bool _endReached;

    private readonly byte[] _output = new byte[MaxDictionarySize];
    private int _outputIndex;
    private int _outputCount;

    /// <summary>
    /// Initialize a new LZW decoding stream wrapper.
    /// </summary>
    /// <param name="inner">Compressed LZW stream (must be readable).</param>
    /// <param name="leaveOpen">Leave underlying stream open when disposing.</param>
    /// <param name="earlyChange">When true, the code length increases one code early.</param>
    public LzwDecodeStream(Stream inner, bool leaveOpen = false, bool earlyChange = true)
    {
        if (inner == null)
        {
            throw new ArgumentNullException(nameof(inner));
        }

        if (!inner.CanRead)
        {
            throw new ArgumentException("Inner stream must be readable", nameof(inner));
        }

        _inner = inner;
        _leaveOpen = leaveOpen;
        _earlyChange = earlyChange;

        for (int code = 0; code < ClearCode; code++)
        {
            _suffixes[code] = (byte)code;
            _firstBytes[code] = (byte)code;
            _lengths[code] = 1;
        }

        ResetDictionary();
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
    public override int Read(byte[] buffer, int offset, int count)
    {
        if (buffer == null)
        {
            throw new ArgumentNullException(nameof(buffer));
        }

        if (offset < 0 || count < 0 || offset + count > buffer.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset));
        }

        return ReadInto(buffer.AsSpan(offset, count));
    }

#if !NETSTANDARD2_0
    /// <inheritdoc/>
    public override int Read(Span<byte> buffer) => ReadInto(buffer);
#endif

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

    /// <summary>
    /// Decodes up to the length of <paramref name="destination"/> bytes into it; returns how many were decoded.
    /// </summary>
    private int ReadInto(in Span<byte> destination)
    {
        int written = 0;

        while (written < destination.Length)
        {
            if (_outputIndex == _outputCount && !DecodeNextCode())
            {
                break;
            }

            int copied = Math.Min(_outputCount - _outputIndex, destination.Length - written);
            _output.AsSpan(_outputIndex, copied).CopyTo(destination.Slice(written));
            _outputIndex += copied;
            written += copied;
        }

        return written;
    }

    /// <summary>
    /// Forgets every entry past the single bytes and starts over with 9-bit codes.
    /// </summary>
    private void ResetDictionary()
    {
        _currentCodeLength = InitialCodeLength;
        _nextCode = FirstEntryCode;
        _previousCode = -1;
    }

    /// <summary>
    /// Decodes the next code that produces bytes into the output buffer; returns false once the data ends.
    /// </summary>
    private bool DecodeNextCode()
    {
        while (!_endReached)
        {
            int code = ReadNextCode();

            if (code < 0 || code == EndOfDataCode)
            {
                _endReached = true;
            }
            else if (code == ClearCode)
            {
                ResetDictionary();
            }
            else
            {
                byte firstByte;

                if (code < ClearCode || (code >= FirstEntryCode && code < _nextCode))
                {
                    firstByte = _firstBytes[code];
                }
                else if (code == _nextCode && _previousCode >= 0)
                {
                    // KwKwK case: the code is the entry this step adds.
                    firstByte = _firstBytes[_previousCode];
                }
                else
                {
                    throw new InvalidDataException($"LZWDecode: malformed code {code} (nextCode={_nextCode}, codeLength={_currentCodeLength}, earlyChange={_earlyChange}).");
                }

                if (_previousCode >= 0 && _nextCode < MaxDictionarySize)
                {
                    AddEntry(firstByte);
                }

                _previousCode = code;
                WriteEntry(code);

                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Adds the entry of the previous code plus <paramref name="lastByte"/> and widens the codes at their boundaries.
    /// </summary>
    private void AddEntry(byte lastByte)
    {
        _prefixes[_nextCode] = _previousCode;
        _suffixes[_nextCode] = lastByte;
        _firstBytes[_nextCode] = _firstBytes[_previousCode];
        _lengths[_nextCode] = _lengths[_previousCode] + 1;
        _nextCode++;

        int codeOffset = _earlyChange ? 0 : 1;

        if (_nextCode >= ElevenBitBoundary + codeOffset)
        {
            _currentCodeLength = MaxCodeLength;
        }
        else if (_nextCode >= TenBitBoundary + codeOffset)
        {
            _currentCodeLength = Math.Max(_currentCodeLength, 11);
        }
        else if (_nextCode >= NineBitBoundary + codeOffset)
        {
            _currentCodeLength = Math.Max(_currentCodeLength, 10);
        }
    }

    /// <summary>
    /// Writes the bytes of the entry of <paramref name="code"/> into the output buffer, from its last byte back.
    /// </summary>
    private void WriteEntry(int code)
    {
        int length = _lengths[code];
        int entry = code;

        for (int index = length - 1; index > 0; index--)
        {
            _output[index] = _suffixes[entry];
            entry = _prefixes[entry];
        }

        _output[0] = _suffixes[entry];
        _outputIndex = 0;
        _outputCount = length;
    }

    /// <summary>
    /// Reads the next code of the current length, or returns -1 once the data ends.
    /// </summary>
    private int ReadNextCode()
    {
        while (_bitCount < _currentCodeLength)
        {
            if (_inputIndex == _inputCount)
            {
                _inputIndex = 0;
                _inputCount = _inner.Read(_input, 0, _input.Length);

                if (_inputCount <= 0)
                {
                    _inputCount = 0;
                    return -1;
                }
            }

            _bitBuffer = (_bitBuffer << 8) | _input[_inputIndex++];
            _bitCount += 8;
        }

        _bitCount -= _currentCodeLength;
        int code = (_bitBuffer >> _bitCount) & ((1 << _currentCodeLength) - 1);
        _bitBuffer &= (1 << _bitCount) - 1;

        return code;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_leaveOpen)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }
}
