using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Text;
using PdfPixel.Snap.Transparency;
using PdfPixel.Transparency;
using System;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
    /// <summary>
    /// Draws the stencil of the uncolored <paramref name="glyph"/>, placed by <paramref name="placement"/>, with
    /// <paramref name="paint"/>, rasterizing it on first use; returns <see langword="false"/>, drawing nothing, when the
    /// glyph paints an unbounded area or covers more pixels than a stencil is kept for.
    /// </summary>
    private bool DrawType3Stencil(PdfType3Glyph glyph, in PdfMatrix placement, PdfPaint paint)
    {
        PdfRectangle? glyphBounds = glyph.Recording.Bounds;

        if (glyphBounds == null)
        {
            return false;
        }

        PdfMatrix glyphToDevice = placement.PreConcat(glyph.Group.Matrix);
        SnapGlyphPlacement glyphPlacement = PdfSnapGrid.GetGlyphPlacement(glyphToDevice, new PdfPoint(glyphToDevice.TranslateX, glyphToDevice.TranslateY));
        SnapType3StencilKey key = new(glyph.Recording, glyphPlacement.SubpixelPosition, _executionContext.Parameters.Antialias);
        if (!_cache.Type3Stencils.TryGetValue(key, out SnapStencil? stencil)
            || stencil == null
            || stencil.Placement != glyphPlacement.SubpixelPlacement)
        {
#pragma warning disable CA2000 // The cache owns the stencil and disposes it.
            stencil = RasterizeType3Stencil(glyph, glyphPlacement.SubpixelPlacement, glyphBounds.Value, _cache.MaximumGlyphStencilArea);
#pragma warning restore CA2000

            if (stencil != null)
            {
                _cache.Type3Stencils.Set(key, stencil, stencil.Size, _cache.GlyphStencilCapacity, acquire: false);
            }
        }

        if (stencil != null && stencil.Width > 0)
        {
            int left = glyphPlacement.OriginX + stencil.Left;
            int top = glyphPlacement.OriginY + stencil.Top;
            PdfIntegerRectangle bounds = new(left, top, left + stencil.Width, top + stencil.Height);

            DrawWithPaint(new SnapType3StencilGeometry(this, stencil, left, top, bounds), paint);
        }

        return stencil != null;
    }

    /// <summary>
    /// Rasterizes the coverage of the uncolored <paramref name="glyph"/> at <paramref name="placement"/>, or returns
    /// <see langword="null"/> when it covers more than <paramref name="maximumArea"/> pixels.
    /// </summary>
    private SnapStencil? RasterizeType3Stencil(PdfType3Glyph glyph, in PdfMatrix placement, in PdfRectangle glyphBounds, int maximumArea)
    {
        PdfIntegerRectangle stencilBounds = PdfSnapGrid.RoundOut(placement.MapRect(glyphBounds));

        if (!stencilBounds.HasArea)
        {
            return CreateEmptyType3Stencil(placement);
        }
        else if ((long)stencilBounds.Width * stencilBounds.Height > maximumArea)
        {
            return null;
        }

        PdfIntegerRectangle layerBounds = new(0, 0, stencilBounds.Width, stencilBounds.Height);
        PdfTransparencyGroupContext layerGroup = new(PdfDeviceGrayColorSpaceConverter.Instance, isolated: true, knockout: false);
        SnapLayerGroup resolvedGroup = SnapLayerGroup.ResolveRoot(layerGroup, PdfDeviceColorMapping.None, PdfDeviceColorMapping.None);
        using PdfMemoryBlock block = Scratch.MemoryPool.Rent(SnapLayer.GetResultLength(layerBounds, resolvedGroup), (int)PdfSnapMemoryCategory.Layers);
        block.Span.Clear();
        using SnapLayer layer = SnapLayer.OpenCanvas(
            SnapLayer.CreateResult(layerBounds, resolvedGroup, block.Segment),
            layerBounds,
            resolvedGroup,
            PdfIntegerRectangle.Empty,
            Scratch,
            _cache);
        PdfMatrix layerPlacement = PdfMatrix.CreateTranslation(-stencilBounds.Left, -stencilBounds.Top).PreConcat(placement);
        BeginLocalDrawing(layer, layerPlacement, _state.ContentColorMapping, visibleRegion: null);

        try
        {
            Save();
            EnterHost(glyph.Group, Type3StencilTintPaint, groupPaint: null, isType3Glyph: true);
            int savesAfterOwnSave = _savedStates.Count;
            ReplayCommands(glyph.Recording);
            EndDrawRecording(savesAfterOwnSave);

            return CreateLayerStencil(layer, placement, stencilBounds);
        }
        finally
        {
            EndLocalDrawing();
        }
    }

    private SnapStencil CreateEmptyType3Stencil(in PdfMatrix placement)
    {
        using PdfMemoryBlock working = Scratch.MemoryPool.Rent(SnapStencilSink.GetWorkingLength(PdfIntegerRectangle.Empty), (int)PdfSnapMemoryCategory.Rasterization);
        SnapStencilSink sink = new(PdfIntegerRectangle.Empty, working);

        return sink.ToStencil(placement, Scratch.MemoryPool, (int)PdfSnapMemoryCategory.GlyphStencils);
    }

    /// <summary>
    /// Returns the alpha of the pixels <paramref name="layer"/> painted at <paramref name="placement"/> as a stencil over
    /// <paramref name="stencilBounds"/>, whose first pixel is the layer's first.
    /// </summary>
    private SnapStencil CreateLayerStencil(SnapLayer layer, in PdfMatrix placement, in PdfIntegerRectangle stencilBounds)
    {
        PdfIntegerRectangle painted = layer.PaintedBounds;
        int width = stencilBounds.Width;
        int alphaIndex = layer.ComponentCount;
        int stride = layer.ComponentCount + 1;
        using PdfMemoryBlock working = Scratch.MemoryPool.Rent(SnapStencilSink.GetWorkingLength(stencilBounds), (int)PdfSnapMemoryCategory.Rasterization);
        using PdfMemoryBlock alphaBlock = Scratch.MemoryPool.Rent(width * sizeof(float), (int)PdfSnapMemoryCategory.Rasterization);
        Span<float> alphas = MemoryMarshal.Cast<byte, float>(alphaBlock.Span).Slice(0, width);
        Span<SnapCoverageRun> runs = Scratch.GetStencilRuns(width);
        SnapStencilSink sink = new(stencilBounds, working);

        for (int row = painted.Top; row < painted.Bottom; row++)
        {
            ReadOnlySpan<float> samples = MemoryMarshal.Cast<byte, float>(layer.Result.GetRow(row));
            int runCount = 0;
            int runLeft = 0;
            int runClass = 0;

            alphas.Clear();

            // Each pixel is uncovered (0), partly covered (1) or fully covered (2); a run gathers neighbors of one
            // covered class, and the pass past the last column closes the run still open.
            for (int column = painted.Left; column <= painted.Right; column++)
            {
                int pixelClass = 0;

                if (column < painted.Right)
                {
                    float alpha = samples[(column * stride) + alphaIndex];
                    alphas[column] = alpha;

                    if (alpha >= 1)
                    {
                        pixelClass = 2;
                    }
                    else if (alpha > 0)
                    {
                        pixelClass = 1;
                    }
                }

                if (pixelClass != runClass)
                {
                    if (runClass != 0)
                    {
                        runs[runCount] = new SnapCoverageRun(stencilBounds.Left + runLeft, column - runLeft, isFull: runClass == 2);
                        runCount++;
                    }

                    runLeft = column;
                    runClass = pixelClass;
                }
            }

            if (runCount > 0)
            {
                sink.AddRow(new SnapCoverageRow(stencilBounds.Top + row, stencilBounds.Left, runs.Slice(0, runCount), alphas));
            }
        }

        return sink.ToStencil(placement, Scratch.MemoryPool, (int)PdfSnapMemoryCategory.GlyphStencils);
    }

    private readonly struct SnapType3StencilGeometry : ISnapGeometry
    {
        private readonly PdfSnapSurface _surface;
        private readonly SnapStencil _stencil;
        private readonly int _left;
        private readonly int _top;

        public SnapType3StencilGeometry(PdfSnapSurface surface, SnapStencil stencil, int left, int top, in PdfIntegerRectangle bounds)
        {
            _surface = surface;
            _stencil = stencil;
            _left = left;
            _top = top;
            Bounds = bounds;
        }

        /// <inheritdoc />
        public PdfIntegerRectangle Bounds { get; }

        /// <inheritdoc />
        public PdfIntegerRectangle? WholePixels => null;

        /// <inheritdoc />
        public void Draw<TPainter>(TPainter painter, in PdfIntegerRectangle limits)
            where TPainter : ISnapRowPainter
        {
            _surface.Draw(new SnapType3StencilSource(_surface, _stencil, _left, _top, limits), painter);
        }
    }

    /// <summary>
    /// The coverage of a stencil placed at a device pixel, within limits.
    /// </summary>
    private readonly struct SnapType3StencilSource : ISnapCoverageSource
    {
        private readonly PdfSnapSurface _surface;
        private readonly SnapStencil _stencil;
        private readonly int _left;
        private readonly int _top;
        private readonly PdfIntegerRectangle _limits;

        public SnapType3StencilSource(PdfSnapSurface surface, SnapStencil stencil, int left, int top, in PdfIntegerRectangle limits)
        {
            _surface = surface;
            _stencil = stencil;
            _left = left;
            _top = top;
            _limits = limits;
        }

        /// <inheritdoc />
        public void Rasterize<TSink>(ref TSink sink)
            where TSink : ISnapCoverageSink
        {
            _surface.PlaceStencil(_stencil, _left, _top, _limits, ref sink);
        }
    }
}
