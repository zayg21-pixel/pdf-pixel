using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Snap.Rasterization;
using System;

namespace PdfPixel.Snap.Text;

/// <summary>
/// The glyph stencils of every typeface, one per glyph and subpixel position, at the size drawn last.
/// </summary>
internal sealed class SnapGlyphStencilCache
{
    private readonly PdfClockCache<SnapGlyphStencilKey, SnapStencil> _stencils = new();
    private readonly long _capacity;
    private readonly int _maximumArea;

    public SnapGlyphStencilCache(long capacity, int maximumArea)
    {
        _capacity = capacity;
        _maximumArea = maximumArea;
    }

    /// <summary>
    /// Returns the stencil of the glyph of <paramref name="key"/> at <paramref name="placement"/>, rasterized unless the
    /// one kept is at that placement, or <see langword="null"/> when it covers more pixels than a stencil is kept for.
    /// </summary>
    public SnapStencil? GetStencil(in SnapGlyphStencilKey key, in PdfMatrix placement, SnapRasterizer rasterizer, PdfMemoryPool memoryPool)
    {
        if (_stencils.TryGetValue(key, out SnapStencil? stencil) && stencil != null && stencil.Placement == placement)
        {
            return stencil;
        }

        stencil = Rasterize(key, placement, rasterizer, memoryPool, _maximumArea);

        if (stencil != null)
        {
            _stencils.Set(key, stencil, stencil.Size, _capacity, acquire: false);
        }

        return stencil;
    }

    /// <summary>
    /// Drops every stencil kept.
    /// </summary>
    public void Clear() => _stencils.Clear();

    private static SnapStencil? Rasterize(in SnapGlyphStencilKey key, in PdfMatrix placement, SnapRasterizer rasterizer, PdfMemoryPool memoryPool, int maximumArea)
    {
        PdfPath? glyphPath = key.Typeface.GetPath(key.GlyphId);
        SnapEdgeList edges = rasterizer.StartOutline();

        if (glyphPath != null)
        {
            edges.AddPath(glyphPath, placement);
        }

        if (edges.Edges.Length == 0)
        {
            return CreateEmptyStencil(placement, memoryPool);
        }

        PdfIntegerRectangle bounds = PdfSnapGrid.RoundOut(new PdfRectangle(edges.MinX, edges.MinY, edges.MaxX, edges.MaxY));

        if (!bounds.HasArea)
        {
            return CreateEmptyStencil(placement, memoryPool);
        }
        else if ((long)bounds.Width * bounds.Height > maximumArea)
        {
            return null;
        }
        else
        {
            using PdfMemoryBlock working = memoryPool.Rent(SnapStencilSink.GetWorkingLength(bounds), (int)PdfSnapMemoryCategory.Rasterization);

            SnapStencilSink sink = new(bounds, working);
            rasterizer.Rasterize(edges, PdfPathFillType.Winding, key.AreaCoverage, bounds, ref sink);

            return sink.ToStencil(placement, memoryPool, (int)PdfSnapMemoryCategory.GlyphStencils);
        }
    }

    private static SnapStencil CreateEmptyStencil(in PdfMatrix placement, PdfMemoryPool memoryPool)
    {
        PdfMemoryBlock block = memoryPool.Rent(SnapStencil.GetLength(width: 0, height: 0, runCount: 0), (int)PdfSnapMemoryCategory.GlyphStencils);
        block.Span.Clear();

        return new SnapStencil(placement, left: 0, top: 0, width: 0, height: 0, block);
    }
}
