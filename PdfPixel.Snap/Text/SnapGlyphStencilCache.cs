using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Snap.Rasterization;
using System;

namespace PdfPixel.Snap.Text;

/// <summary>
/// The glyph stencils of every typeface, one per glyph, size and subpixel position, in the
/// <see cref="PdfSnapMemoryCategory.GlyphStencils"/> category of the memory pool. A stencil that does not fit drops the
/// stencils used longest ago first.
/// </summary>
internal sealed class SnapGlyphStencilCache
{
    private readonly PdfClockCache<SnapGlyphStencilKey, SnapStencil> _stencils = new();
    private readonly long _capacity;
    private readonly int _maximumArea;

    /// <summary>
    /// Initializes a cache keeping <paramref name="capacity"/> bytes of stencils, of glyphs covering up to
    /// <paramref name="maximumArea"/> pixels.
    /// </summary>
    public SnapGlyphStencilCache(long capacity, int maximumArea)
    {
        _capacity = capacity;
        _maximumArea = maximumArea;
    }

    /// <summary>
    /// Returns the stencil of the glyph of <paramref name="key"/>, rasterized and kept on first use, or
    /// <see langword="null"/> when it covers more pixels than a stencil is kept for.
    /// </summary>
    /// <param name="key">The glyph and its placement.</param>
    /// <param name="rasterizer">The rasterizer a missing stencil is rasterized with.</param>
    /// <param name="memoryPool">The memory pool stencils are rented from.</param>
    public SnapStencil? GetStencil(in SnapGlyphStencilKey key, SnapRasterizer rasterizer, PdfMemoryPool memoryPool)
    {
        if (_stencils.TryGetValue(key, out SnapStencil? stencil))
        {
            return stencil;
        }

        stencil = Rasterize(key, rasterizer, memoryPool, _maximumArea);

        if (stencil != null)
        {
            _stencils.Trim(_capacity - stencil.Size);
            _stencils.Set(key, stencil, stencil.Size, acquire: false);
        }

        return stencil;
    }

    /// <summary>
    /// Drops every stencil kept.
    /// </summary>
    public void Clear() => _stencils.Clear();

    private static SnapStencil? Rasterize(in SnapGlyphStencilKey key, SnapRasterizer rasterizer, PdfMemoryPool memoryPool, int maximumArea)
    {
        ReadOnlyMemory<byte> pathData = key.Typeface.GetPath(key.GlyphId);
        SnapEdgeList edges = rasterizer.StartOutline();

        if (!pathData.IsEmpty)
        {
            edges.AddPath(new PdfPath(pathData, PdfPathFillType.Winding), key.Placement);
        }

        if (edges.Edges.Length == 0)
        {
            return CreateEmptyStencil(memoryPool);
        }

        PdfIntegerRectangle bounds = PdfSnapGrid.RoundOut(new PdfRectangle(edges.MinX, edges.MinY, edges.MaxX, edges.MaxY));

        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return CreateEmptyStencil(memoryPool);
        }
        else if ((long)bounds.Width * bounds.Height > maximumArea)
        {
            return null;
        }
        else
        {
            using PdfMemoryBlock working = memoryPool.Rent(SnapStencilSink.GetWorkingLength(bounds), (int)PdfSnapMemoryCategory.Rasterization);

            SnapStencilSink sink = new(bounds, working.Memory);
            rasterizer.Rasterize(edges, PdfPathFillType.Winding, key.AreaCoverage, bounds, ref sink);

            return sink.ToStencil(memoryPool, (int)PdfSnapMemoryCategory.GlyphStencils);
        }
    }

    /// <summary>
    /// Returns the stencil of a glyph that covers no pixel.
    /// </summary>
    private static SnapStencil CreateEmptyStencil(PdfMemoryPool memoryPool)
    {
        PdfMemoryBlock block = memoryPool.Rent(SnapStencil.GetLength(width: 0, height: 0, runCount: 0), (int)PdfSnapMemoryCategory.GlyphStencils);
        block.Memory.Span.Clear();

        return new SnapStencil(left: 0, top: 0, width: 0, height: 0, block);
    }
}
