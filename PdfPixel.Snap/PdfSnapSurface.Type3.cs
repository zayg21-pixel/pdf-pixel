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
    /// Draws the glyphs of a Type 3 text show in turn: an uncolored glyph from its stencil with the command's paint, or,
    /// too large for a stencil, its content in that paint's color; a colored glyph its content straight into the target.
    /// Uncolored glyphs are skipped when the command has no paint.
    /// </summary>
    private void DrawType3Text(DrawType3TextCommand command)
    {
        PdfMatrix placement = _state.DeviceMatrix.PreConcat(command.Matrix);
        SnapHost host = _state.Host;
        PdfPaint? showPaint = null;
        PdfPaint? uncoloredTintPaint = null;

        if (command.Paint != null)
        {
            showPaint = ApplyGroupPaint(command.Paint);
            uncoloredTintPaint = GetColorPaint(showPaint);
        }

        foreach (PdfType3Glyph glyph in command.Glyphs)
        {
            if (glyph.Group.Uncolored)
            {
                if (showPaint != null && uncoloredTintPaint != null && !DrawType3Stencil(glyph, placement, showPaint))
                {
                    ReplayHost(glyph, placement, uncoloredTintPaint, host.GroupPaint);
                }
            }
            else
            {
                if (!DrawType3Raster(glyph, placement))
                {
                    ReplayHost(glyph, placement, host.TintPaint, host.GroupPaint);
                }
            }
        }
    }

    /// <summary>
    /// Draws the raster of the colored <paramref name="glyph"/>, placed by <paramref name="placement"/>, drawing its
    /// content into it on first use; returns <see langword="false"/>, drawing nothing, when compositing it as an isolated
    /// group differs from drawing its content straight into the target, or when it paints an unbounded area, covers more
    /// pixels than a raster is kept for or reaches out of the target.
    /// </summary>
    private bool DrawType3Raster(PdfType3Glyph glyph, in PdfMatrix placement)
    {
        PdfRectangle? glyphBounds = glyph.Recording.Bounds;
        SnapLayer target = _state.Target;

        if (glyphBounds == null || IsEmpty || !ComposesAsIsolatedGroup(glyph.Recording, target))
        {
            return false;
        }

        PdfMatrix glyphToDevice = placement.PreConcat(glyph.Group.Matrix);
        SnapGlyphPlacement glyphPlacement = PdfSnapGrid.GetGlyphPlacement(glyphToDevice, new PdfPoint(glyphToDevice.TranslateX, glyphToDevice.TranslateY));
        PdfIntegerRectangle contentBounds = PdfSnapGrid.RoundOut(glyphPlacement.SubpixelPlacement.MapRect(glyphBounds.Value));

        if (contentBounds.Width <= 0 || contentBounds.Height <= 0)
        {
            return true;
        }

        // One pixel around for hairlines and shapes or images grown to a pixel.
        PdfIntegerRectangle rasterBounds = new(contentBounds.Left - 1, contentBounds.Top - 1, contentBounds.Right + 1, contentBounds.Bottom + 1);
        PdfIntegerRectangle deviceBounds = rasterBounds.Offset(glyphPlacement.OriginX, glyphPlacement.OriginY);
        SnapType3RasterCache rasters = _cache.Type3Rasters;

        if ((long)rasterBounds.Width * rasterBounds.Height > rasters.MaximumArea
            || PdfIntegerRectangle.Intersect(deviceBounds, target.Bounds) != deviceBounds)
        {
            return false;
        }

        SnapType3RasterKey key = new(
            glyph.Recording,
            glyphPlacement.SubpixelPlacement,
            _executionContext.Parameters.Antialias,
            target.ColorSpace,
            target.DeviceColorMapping,
            target.SpotColorants);
        SnapLayerGroup resolvedGroup = SnapLayerGroup.Resolve(Type3RasterGroup, target, _state.Host.DeviceColorMapping);
        PdfIntegerRectangle drawBounds = PdfIntegerRectangle.Intersect(deviceBounds, GetDrawLimits());
        SnapType3Raster? raster = rasters.Get(key);

        if (raster == null)
        {
            PdfMatrix devicePlacement = PdfMatrix.CreateTranslation(glyphPlacement.OriginX, glyphPlacement.OriginY).PreConcat(glyphPlacement.SubpixelPlacement);
            PdfMemoryBlock block = Scratch.MemoryPool.Rent(SnapLayer.GetResultLength(deviceBounds, resolvedGroup), (int)PdfSnapMemoryCategory.GlyphStencils);
            PdfIntegerRectangle painted;

            using (SnapLayer layer = SnapLayer.OpenElement(
                SnapLayer.CreateResult(deviceBounds, resolvedGroup, block.Segment),
                deviceBounds,
                resolvedGroup,
                target,
                keepsShape: false,
                Scratch,
                _cache))
            {
                BeginGroupContent(layer);
                Save();
                _state.DeviceMatrix = devicePlacement;
                EnterHost(glyph.Group, tintPaint: null, groupPaint: null, isType3Glyph: true);
                int savesAfterOwnSave = _savedStates.Count;
                ReplayCommands(glyph.Recording);
                EndDrawRecording(savesAfterOwnSave);
                Restore();

                painted = layer.PaintedBounds;
                DrawType3RasterLayer(layer, drawBounds);
            }

            rasters.Add(key, new SnapType3Raster(rasterBounds, painted.Offset(-glyphPlacement.OriginX, -glyphPlacement.OriginY), block));
        }
        else
        {
            PdfIntegerRectangle painted = raster.Painted.Offset(glyphPlacement.OriginX, glyphPlacement.OriginY);
            using SnapLayer layer = SnapLayer.OpenCanvas(
                SnapLayer.CreateResult(deviceBounds, resolvedGroup, raster.Samples),
                deviceBounds,
                resolvedGroup,
                painted,
                Scratch,
                _cache);

            DrawType3RasterLayer(layer, drawBounds);
        }

        return true;
    }

    /// <summary>
    /// Returns whether drawing <paramref name="recording"/> into an isolated group composited into
    /// <paramref name="target"/> with Normal and alpha 1 equals drawing it straight into the target: its paints of Normal
    /// blend mode without overprint, under no soft mask, a clip of a rectangle at most, into a target that is not
    /// knockout and reads no group shape, in a host that neither tints its colors nor applies a group paint to its
    /// elements.
    /// </summary>
    private bool ComposesAsIsolatedGroup(PdfCommandRecorder recording, SnapLayer target)
    {
        return (recording.Features & (PdfRecordingFeatures.NonNormalBlendMode | PdfRecordingFeatures.Overprint)) == 0
            && _state.SoftMask == null
            && (_state.Clip == null || _state.Clip.IsRectangle)
            && !target.ReadsGroupShape
            && _state.Host.TintPaint == null
            && _state.Host.GroupPaint == null;
    }

    /// <summary>
    /// Composites the closed <paramref name="layer"/> of a colored Type 3 glyph's raster over
    /// <paramref name="drawBounds"/> with Normal and alpha 1, within the current clip.
    /// </summary>
    private void DrawType3RasterLayer(SnapLayer layer, in PdfIntegerRectangle drawBounds)
    {
        if (drawBounds.Width > 0 && drawBounds.Height > 0)
        {
            new SnapRectangleGeometry(this, drawBounds).Draw(new SnapGroupRowPainter(this, layer, DefaultGroupPaint), GetDrawLimits());
        }
    }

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
        SnapType3StencilKey key = new(glyph.Recording, glyphPlacement.SubpixelPlacement, _executionContext.Parameters.Antialias);
        SnapType3StencilCache stencils = _cache.Type3Stencils;
        SnapStencil? stencil = stencils.Get(key);

        if (stencil == null)
        {
            stencil = RasterizeType3Stencil(glyph, key, glyphBounds.Value, stencils.MaximumArea);

            if (stencil != null)
            {
                stencils.Add(key, stencil);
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
    /// Rasterizes the coverage of the uncolored <paramref name="glyph"/> painting <paramref name="glyphBounds"/> at the
    /// placement of <paramref name="key"/>: its content drawn in an opaque color into a layer of its own, with no clip
    /// or soft mask, and the layer's alpha taken as coverage. Returns <see langword="null"/> when it covers more than
    /// <paramref name="maximumArea"/> pixels.
    /// </summary>
    private SnapStencil? RasterizeType3Stencil(PdfType3Glyph glyph, in SnapType3StencilKey key, in PdfRectangle glyphBounds, int maximumArea)
    {
        PdfIntegerRectangle stencilBounds = PdfSnapGrid.RoundOut(key.Placement.MapRect(glyphBounds));

        if (stencilBounds.Width <= 0 || stencilBounds.Height <= 0)
        {
            return CreateEmptyType3Stencil();
        }
        else if ((long)stencilBounds.Width * stencilBounds.Height > maximumArea)
        {
            return null;
        }

        PdfIntegerRectangle layerBounds = new(0, 0, stencilBounds.Width, stencilBounds.Height);
        PdfTransparencyGroupContext layerGroup = new(PdfDeviceGrayColorSpaceConverter.Instance, isolated: true, knockout: false);
        SnapLayerGroup resolvedGroup = SnapLayerGroup.Resolve(layerGroup, parent: null, PdfDeviceColorMapping.None);
        using PdfMemoryBlock block = Scratch.MemoryPool.Rent(SnapLayer.GetResultLength(layerBounds, resolvedGroup), (int)PdfSnapMemoryCategory.Layers);
        block.Span.Clear();
        using SnapLayer layer = SnapLayer.OpenCanvas(
            SnapLayer.CreateResult(layerBounds, resolvedGroup, block.Segment),
            layerBounds,
            resolvedGroup,
            PdfIntegerRectangle.Empty,
            Scratch,
            _cache);
        PdfMatrix layerPlacement = PdfMatrix.CreateTranslation(-stencilBounds.Left, -stencilBounds.Top).PreConcat(key.Placement);
        BeginLocalDrawing(layer, layerPlacement, visibleRegion: null);

        try
        {
            Save();
            EnterHost(glyph.Group, Type3StencilTintPaint, groupPaint: null, isType3Glyph: true);
            int savesAfterOwnSave = _savedStates.Count;
            ReplayCommands(glyph.Recording);
            EndDrawRecording(savesAfterOwnSave);

            return CreateLayerStencil(layer, stencilBounds);
        }
        finally
        {
            EndLocalDrawing();
        }
    }

    /// <summary>
    /// Returns the stencil of a glyph that covers no pixel.
    /// </summary>
    private SnapStencil CreateEmptyType3Stencil()
    {
        using PdfMemoryBlock working = Scratch.MemoryPool.Rent(SnapStencilSink.GetWorkingLength(PdfIntegerRectangle.Empty), (int)PdfSnapMemoryCategory.Rasterization);
        SnapStencilSink sink = new(PdfIntegerRectangle.Empty, working);

        return sink.ToStencil(Scratch.MemoryPool, (int)PdfSnapMemoryCategory.GlyphStencils);
    }

    /// <summary>
    /// Returns the alpha of the pixels <paramref name="layer"/> painted as a stencil over
    /// <paramref name="stencilBounds"/>, whose first pixel is the layer's first.
    /// </summary>
    private SnapStencil CreateLayerStencil(SnapLayer layer, in PdfIntegerRectangle stencilBounds)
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

        return sink.ToStencil(Scratch.MemoryPool, (int)PdfSnapMemoryCategory.GlyphStencils);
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
