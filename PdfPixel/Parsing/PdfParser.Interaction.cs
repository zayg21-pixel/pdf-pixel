using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Parsing;

internal partial struct PdfParser
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetPosition(long position)
    {
        position = Math.Min(Math.Max(position, 0), _length);

        if (position < _bufferStart || position > _bufferStart + _buffer.Length)
        {
            _buffer = default;
            _bufferStart = position;
        }

        _index = (int)(position - _bufferStart);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private byte PeekByte(int offset = 0)
    {
        if (_index + offset >= _buffer.Length && !LoadBuffer(offset))
        {
            return 0;
        }

        return _buffer[_index + offset];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private byte ReadByte()
    {
        byte value = PeekByte();
        Advance(1);
        return value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Advance(int offset)
    {
        int index = _index + offset;

        if (index >= 0 && index <= _buffer.Length)
        {
            _index = index;
        }
        else
        {
            SetPosition(Position + offset);
        }
    }

    /// <summary>
    /// Loads the next bytes of the file, starting at the current position.
    /// </summary>
    /// <returns>True when the byte at <paramref name="offset"/> from the current position is loaded.</returns>
    private bool LoadBuffer(int offset)
    {
        if (_stream == null || Position + offset >= _length)
        {
            return false;
        }

        _streamBuffer ??= new byte[PdfConstants.StreamChunkSize];
        _bufferStart = Position;
        _index = 0;
        _stream.Position = _bufferStart;

        int loaded = 0;
        int read;

        do
        {
            read = _stream.Read(_streamBuffer, loaded, _streamBuffer.Length - loaded);
            loaded += read;
        }
        while (read > 0 && loaded < _streamBuffer.Length);

        _buffer = new ReadOnlySpan<byte>(_streamBuffer, 0, loaded);

        return offset < loaded;
    }
}
