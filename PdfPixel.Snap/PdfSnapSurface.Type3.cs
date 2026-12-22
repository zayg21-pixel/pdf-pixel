using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Text;
using PdfPixel.Snap.Transparency;
using PdfPixel.Transparency;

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

        if (!contentBounds.HasArea)
        {
            return true;
        }

        // One pixel around for hairlines and shapes or images grown to a pixel.
        PdfIntegerRectangle rasterBounds = contentBounds.Inflate(1);
        PdfIntegerRectangle deviceBounds = rasterBounds.Offset(glyphPlacement.OriginX, glyphPlacement.OriginY);
        if ((long)rasterBounds.Width * rasterBounds.Height > _cache.MaximumGlyphStencilArea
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
        if (!_cache.Type3Rasters.TryGetValue(key, out SnapType3Raster? raster) || raster == null)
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

            SnapType3Raster rasterized = new(rasterBounds, painted.Offset(-glyphPlacement.OriginX, -glyphPlacement.OriginY), block);
            _cache.Type3Rasters.Set(key, rasterized, rasterized.Size, _cache.GlyphStencilCapacity, acquire: false);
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
        if (drawBounds.HasArea)
        {
            new SnapRectangleGeometry(this, drawBounds).Draw(new SnapGroupRowPainter(this, layer, DefaultGroupPaint), GetDrawLimits());
        }
    }
}
