using PdfPixel.Geometry;
using PdfPixel.Memory;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Rasterization;

/// <summary>
/// The coverage of a shape rasterized once at one size and subpixel position, placed wherever the shape is drawn again.
/// </summary>
internal sealed class SnapStencil : IDisposable
{
    private readonly PdfMemoryBlock _block;
    private readonly int _valuesOffset;
    private readonly int _runsOffset;

    public SnapStencil(in PdfMatrix placement, int left, int top, int width, int height, in PdfMemoryBlock block)
    {
        Placement = placement;
        Left = left;
        Top = top;
        Width = width;
        Height = height;
        _block = block;
        _valuesOffset = (height + 1) * sizeof(int);
        _runsOffset = _valuesOffset + (width * height * sizeof(float));
    }

    /// <summary>
    /// Gets the matrix from the shape's space to device space the stencil was rasterized at, translated to the subpixel
    /// position within the whole pixel the shape's origin is placed in.
    /// </summary>
    public PdfMatrix Placement { get; }

    /// <summary>
    /// Gets the stencil's first column, counted from the whole pixel the shape's origin is placed in.
    /// </summary>
    public int Left { get; }

    /// <summary>
    /// Gets the stencil's first row, counted from the whole pixel the shape's origin is placed in.
    /// </summary>
    public int Top { get; }

    public int Width { get; }

    public int Height { get; }

    /// <summary>
    /// Gets the bytes the stencil holds.
    /// </summary>
    public int Size
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _block.Length;
    }

    /// <summary>
    /// Returns the bytes a stencil of <paramref name="width"/> by <paramref name="height"/> pixels with
    /// <paramref name="runCount"/> runs holds: each row's first run followed by the run count, the coverage of every
    /// pixel, then the runs.
    /// </summary>
    public static int GetLength(int width, int height, int runCount)
    {
        return ((height + 1) * sizeof(int))
            + (width * height * sizeof(float))
            + (runCount * Unsafe.SizeOf<SnapCoverageRun>());
    }

    /// <summary>
    /// Gets each row's first run in <see cref="Runs"/>, followed by the run count.
    /// </summary>
    public ReadOnlySpan<int> RowRunStarts
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => MemoryMarshal.Cast<byte, int>(_block.Segment.AsSpan(0, _valuesOffset));
    }

    /// <summary>
    /// Gets the covered runs of every row, their columns counted from the stencil's first column.
    /// </summary>
    public ReadOnlySpan<SnapCoverageRun> Runs
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => MemoryMarshal.Cast<byte, SnapCoverageRun>(_block.Segment.AsSpan(_runsOffset));
    }

    /// <summary>
    /// Gets the coverage of every pixel, row after row, read for partly covered runs only.
    /// </summary>
    public ReadOnlySpan<float> Values
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => MemoryMarshal.Cast<byte, float>(_block.Segment.AsSpan(_valuesOffset, _runsOffset - _valuesOffset));
    }

    /// <inheritdoc />
    public void Dispose() => _block.Dispose();
}
