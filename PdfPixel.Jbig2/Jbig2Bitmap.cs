using PdfPixel.Jbig2.Decoding;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Jbig2;

/// <summary>
/// Represents a JBIG2 bitmap (bi-level image buffer).
/// Stores pixels as packed bytes (MSB-first), with 1 representing the foreground (typically black).
/// </summary>
public sealed class Jbig2Bitmap : IDisposable
{
    private readonly ArraySegment<byte> _data;
    private readonly int _length;
    private readonly IJbig2Memory? _memory;

    /// <summary>
    /// Initializes a bitmap over <paramref name="memory"/>, which stays the caller's; its rows are
    /// <see cref="GetStride"/> bytes apart.
    /// </summary>
    /// <param name="width">Width in pixels.</param>
    /// <param name="height">Height in pixels.</param>
    /// <param name="memory">The packed rows, at least the stride times the height in bytes.</param>
    public Jbig2Bitmap(int width, int height, IJbig2Memory memory)
    {
        if (memory == null)
        {
            throw new ArgumentNullException(nameof(memory));
        }

        if (width < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        int length = GetStride(width) * height;

        if (memory.Length < length)
        {
            throw new ArgumentOutOfRangeException(nameof(memory));
        }

        Width = width;
        Height = height;
        Stride = GetStride(width);
        _data = memory.Segment;
        _length = length;
    }

    /// <summary>
    /// Initializes a new bitmap with the specified dimensions, filled with the given default pixel value.
    /// </summary>
    /// <param name="width">Width in pixels.</param>
    /// <param name="height">Height in pixels.</param>
    /// <param name="defaultPixel">Default pixel value (0 or 1).</param>
    internal Jbig2Bitmap(int width, int height, byte defaultPixel = 0)
        : this(width, height, Jbig2ArrayAllocator.Instance, defaultPixel)
    {
    }

    /// <summary>
    /// Initializes a new bitmap filled with the given default pixel value, over memory rented from
    /// <paramref name="allocator"/> and given back on <see cref="Dispose"/>.
    /// </summary>
    internal Jbig2Bitmap(int width, int height, IJbig2MemoryAllocator allocator, byte defaultPixel = 0)
    {
        Width = width;
        Height = height;
        Stride = GetStride(width);

        _memory = allocator.Rent(Stride * height);
        _data = _memory.Segment;
        _length = Stride * height;
        Fill(defaultPixel);
    }

    /// <summary>
    /// Shared 1×1 empty placeholder bitmap for invalid/missing symbols.
    /// </summary>
    internal static Jbig2Bitmap Empty { get; } = new(1, 1);

    /// <summary>
    /// Width of the bitmap in pixels.
    /// </summary>
    public int Width { get; }

    /// <summary>
    /// Height of the bitmap in pixels.
    /// </summary>
    public int Height { get; }

    /// <summary>
    /// Number of bytes per row (stride), including padding to byte boundaries.
    /// </summary>
    public int Stride { get; }

    /// <summary>
    /// Gets a read-only span over the underlying packed bitmap data.
    /// </summary>
    public ReadOnlySpan<byte> ReadOnlyData => _data.AsSpan(0, _length);

    /// <summary>
    /// Returns the bytes per row of a bitmap <paramref name="width"/> pixels wide.
    /// </summary>
    /// <param name="width">Width in pixels.</param>
    public static int GetStride(int width) => (width + 7) >> 3;

    /// <summary>
    /// Gets a read-only span for a single row of packed pixel data.
    /// </summary>
    /// <param name="row">Zero-based row index.</param>
    /// <returns>Read-only span covering the row's bytes.</returns>
    public ReadOnlySpan<byte> GetRowReadOnly(int row) => _data.AsSpan(row * Stride, Stride);

    /// <summary>
    /// Gets the pixel value at the given coordinates.
    /// </summary>
    /// <param name="x">Column index.</param>
    /// <param name="y">Row index.</param>
    /// <returns>0 or 1.</returns>
    public int GetPixel(int x, int y) => GetSpan().GetPixel(x, y);

    /// <summary>
    /// Returns the pixels over the bitmap's span.
    /// </summary>
    internal Jbig2BitmapSpan GetSpan() => new(_data.AsSpan(0, _length), Width, Height, Stride);

    /// <summary>
    /// Sets every pixel to <paramref name="pixel"/> (0 or 1).
    /// </summary>
    internal void Fill(byte pixel)
    {
        Span<byte> data = _data.AsSpan(0, _length);

        if (pixel != 0)
        {
            data.Fill(0xFF);
        }
        else
        {
            data.Clear();
        }
    }

    /// <summary>
    /// Gives back the memory rented for the bitmap; a bitmap over the caller's memory leaves it to the caller.
    /// </summary>
    public void Dispose() => _memory?.Dispose();
}
