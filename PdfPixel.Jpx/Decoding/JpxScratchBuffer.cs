using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Jpx.Decoding;

/// <summary>
/// Working memory rented from an allocator, grown to the largest length asked for and given back when disposed.
/// </summary>
internal sealed class JpxScratchBuffer : IDisposable
{
    private readonly IJpxMemoryAllocator _allocator;
    private IJpxMemory? _memory;

    /// <summary>
    /// Initializes an empty buffer renting from <paramref name="allocator"/>.
    /// </summary>
    public JpxScratchBuffer(IJpxMemoryAllocator allocator) => _allocator = allocator;

    /// <summary>
    /// Returns <paramref name="length"/> values; their contents are undefined.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Span<T> Get<T>(int length)
        where T : unmanaged
    {
        int byteLength = length * Unsafe.SizeOf<T>();

        if (_memory == null || _memory.Memory.Length < byteLength)
        {
            _memory?.Dispose();
            _memory = null;
            _memory = _allocator.Rent(byteLength);
        }

        return MemoryMarshal.Cast<byte, T>(_memory.Memory.Span).Slice(0, length);
    }

    /// <summary>
    /// Gives the rented memory back.
    /// </summary>
    public void Dispose()
    {
        _memory?.Dispose();
        _memory = null;
    }
}
