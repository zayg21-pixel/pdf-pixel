using PdfPixel.Geometry;
using PdfPixel.Geometry.PathOperations;
using PdfPixel.Memory;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Rasterization;

/// <summary>
/// The non-horizontal edges of one outline to be filled, in pixel coordinates, with the bounds they span, held in a
/// block of a memory pool until the list is disposed.
/// </summary>
internal sealed class SnapEdgeList : IPdfLineSink, IDisposable
{
    // Largest distance, in device pixels, a flattened curve may stray from the true curve (ISO 32000-2 10.7.2).
    private const float FlatteningTolerance = 0.1f;

    private const int MinimumCapacity = 64;

    private readonly PdfMemoryPool _memoryPool;
    private PdfMemoryBlock? _block;
    private int _count;
    private int _capacity;

    /// <summary>
    /// Initializes an empty list whose edges are held in blocks of <paramref name="memoryPool"/>.
    /// </summary>
    public SnapEdgeList(PdfMemoryPool memoryPool) => _memoryPool = memoryPool;

    public ReadOnlySpan<SnapEdge> Edges
    {
        get
        {
            if (_block == null)
            {
                return ReadOnlySpan<SnapEdge>.Empty;
            }
            else
            {
                return MemoryMarshal.Cast<byte, SnapEdge>(_block.Value.Memory.Span).Slice(0, _count);
            }
        }
    }

    public float MinX { get; private set; } = float.MaxValue;

    public float MinY { get; private set; } = float.MaxValue;

    public float MaxX { get; private set; } = float.MinValue;

    public float MaxY { get; private set; } = float.MinValue;

    /// <summary>
    /// Removes every edge, keeping their block for the next ones.
    /// </summary>
    public void Clear()
    {
        _count = 0;
        MinX = float.MaxValue;
        MinY = float.MaxValue;
        MaxX = float.MinValue;
        MaxY = float.MinValue;
    }

    /// <summary>
    /// Adds the edges of <paramref name="path"/> mapped into pixels, every subpath closed as a fill closes it.
    /// </summary>
    public void AddPath(PdfPath path, in PdfMatrix deviceMatrix)
    {
        var sink = this;
        PdfPathFlattener.Flatten(path, deviceMatrix, FlatteningTolerance, ref sink);
    }

    /// <inheritdoc />
    public void AddLine(in PdfPoint lineStart, in PdfPoint lineEnd)
    {
        if (lineStart.Y == lineEnd.Y)
        {
            return;
        }

        if (!IsFinite(lineStart.X) || !IsFinite(lineStart.Y) || !IsFinite(lineEnd.X) || !IsFinite(lineEnd.Y))
        {
            return;
        }

        PdfMemoryBlock block;

        if (_block == null || _count == _capacity)
        {
            block = Grow();
        }
        else
        {
            block = _block.Value;
        }

        SnapEdge edge = new(lineStart.X, lineStart.Y, lineEnd.X, lineEnd.Y);
        Unsafe.Add(ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, SnapEdge>(block.Memory.Span)), _count) = edge;
        _count++;

        MinX = Math.Min(MinX, Math.Min(lineStart.X, lineEnd.X));
        MaxX = Math.Max(MaxX, Math.Max(lineStart.X, lineEnd.X));
        MinY = Math.Min(MinY, Math.Min(lineStart.Y, lineEnd.Y));
        MaxY = Math.Max(MaxY, Math.Max(lineStart.Y, lineEnd.Y));
    }

    /// <summary>
    /// Adds the closed quadrilateral through the four corners in order.
    /// </summary>
    public void AddQuadrilateral(in PdfPoint first, in PdfPoint second, in PdfPoint third, in PdfPoint fourth)
    {
        AddLine(first, second);
        AddLine(second, third);
        AddLine(third, fourth);
        AddLine(fourth, first);
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    /// <summary>
    /// Moves the edges into a block of twice the capacity, returning the old block to the pool, and returns the new one.
    /// </summary>
    private PdfMemoryBlock Grow()
    {
        int capacity = Math.Max(MinimumCapacity, _capacity * 2);
        PdfMemoryBlock block = _memoryPool.Rent(capacity * Unsafe.SizeOf<SnapEdge>(), (int)PdfSnapMemoryCategory.Rasterization);

        if (_block != null)
        {
            _block.Value.Memory.Span.CopyTo(block.Memory.Span);
            _block.Value.Dispose();
        }

        _block = block;
        _capacity = capacity;

        return block;
    }

    /// <summary>
    /// Returns the block of the edges to the pool.
    /// </summary>
    public void Dispose()
    {
        _block?.Dispose();
        _block = null;
        _count = 0;
        _capacity = 0;
    }
}
