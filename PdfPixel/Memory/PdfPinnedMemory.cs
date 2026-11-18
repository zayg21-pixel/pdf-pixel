using System;
using System.Runtime.InteropServices;

namespace PdfPixel.Memory;

/// <summary>
/// Memory pinned in place until disposed, at a fixed address.
/// </summary>
public sealed class PdfPinnedMemory : IDisposable
{
    private GCHandle _handle;

    internal PdfPinnedMemory(byte[] array, int offset)
    {
        _handle = GCHandle.Alloc(array, GCHandleType.Pinned);
        Address = _handle.AddrOfPinnedObject() + offset;
    }

    /// <summary>
    /// Gets the address of the first byte.
    /// </summary>
    public nint Address { get; }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_handle.IsAllocated)
        {
            _handle.Free();
        }
    }
}
