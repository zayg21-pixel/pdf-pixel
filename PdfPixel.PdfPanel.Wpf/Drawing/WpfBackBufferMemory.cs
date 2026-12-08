using System;
using System.Buffers;
using System.Windows.Media.Imaging;

namespace PdfPixel.PdfPanel.Wpf.Drawing;

/// <summary>
/// The back buffer of a <see cref="WriteableBitmap"/> as memory, which stays at its address for the bitmap's lifetime.
/// </summary>
internal sealed unsafe class WpfBackBufferMemory : MemoryManager<byte>
{
    private readonly nint _address;
    private readonly int _length;

    /// <summary>
    /// Initializes the memory of the back buffer of <paramref name="bitmap"/>, which is locked.
    /// </summary>
    public WpfBackBufferMemory(WriteableBitmap bitmap)
    {
        _address = bitmap.BackBuffer;
        _length = bitmap.BackBufferStride * bitmap.PixelHeight;
    }

    /// <inheritdoc />
    public override Span<byte> GetSpan() => new((void*)_address, _length);

    /// <inheritdoc />
    public override MemoryHandle Pin(int elementIndex = 0) => new((byte*)_address + elementIndex);

    /// <inheritdoc />
    public override void Unpin()
    {
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
    }
}
