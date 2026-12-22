using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Pattern;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Transparency;
using PdfPixel.Transparency;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
    /// <summary>
    /// Draws the content of a host over its backdrop, when it has one, filling the clip: through its transparency group
    /// as one element over its own extent, or the backdrop's, within the clip, or, with no transparency group or on a
    /// surface without pixels, straight into the target.
    /// </summary>
    private void DrawGroup(DrawGroupCommand command, PdfPaint paint)
    {
        PdfTransparencyGroupContext? transparencyGroup = command.Group.TransparencyGroup;
        PdfPaint? tintPaint = GetHostTintPaint(command.Group, paint);
        PdfPaint? backdropPaint = command.BackdropPaint;
        PdfMatrix placement = _state.DeviceMatrix;

        if (transparencyGroup == null || IsEmpty)
        {
            if (backdropPaint != null && !IsEmpty)
            {
                FillBackdrop(new SnapRectangleGeometry(this, GetDrawLimits()), backdropPaint);
            }

            ReplayHost(command, placement, tintPaint, _state.Host.GroupPaint);
        }
        else
        {
            PdfIntegerRectangle bounds;

            if (backdropPaint != null)
            {
                bounds = GetDrawLimits();
            }
            else
            {
                bounds = GetContentBounds(command.Bounds, placement, GetDrawLimits());
            }

            if (!bounds.HasArea)
            {
                return;
            }

            SnapLayerGroup resolvedGroup = ResolveHostGroup(command, transparencyGroup);
            DrawHostWithPaint(new SnapRectangleGeometry(this, bounds), paint, command, resolvedGroup, placement, tintPaint, backdropPaint);
        }
    }

    /// <summary>
    /// Fills <paramref name="geometry"/> with the color of <paramref name="backdropPaint"/>, which no tint replaces.
    /// </summary>
    private void FillBackdrop<TGeometry>(TGeometry geometry, PdfPaint backdropPaint)
        where TGeometry : ISnapGeometry
    {
        PdfIntegerRectangle bounds = geometry.Bounds;

        if (!bounds.HasArea)
        {
            return;
        }

        float[] color = GetSourceColor();
        float alpha = ConvertPaintColor(backdropPaint, color);
        geometry.Draw(new SnapSolidRowPainter(this, color, alpha, backdropPaint, keptComponents: 0), GetDrawLimits());
    }

    /// <summary>
    /// Returns the tint the content of <paramref name="group"/>'s host is drawn with when painted with
    /// <paramref name="paint"/>: the color it takes when uncolored, the tint in effect otherwise.
    /// </summary>
    private PdfPaint? GetHostTintPaint(PdfGroup group, PdfPaint paint)
    {
        if (group.Uncolored)
        {
            return GetColorPaint(paint);
        }
        else
        {
            return _state.Host.TintPaint;
        }
    }

    /// <summary>
    /// Draws <paramref name="geometry"/> with the source of the paint, or of the tint in effect: its pattern content, or
    /// else its color.
    /// </summary>
    private void DrawWithPaint<TGeometry>(TGeometry geometry, PdfPaint paint)
        where TGeometry : ISnapGeometry
    {
        PdfPaint colorPaint = GetColorPaint(paint);
        PdfPattern? pattern = colorPaint.Pattern;

        if (pattern == null && !PaintsNothing(colorPaint))
        {
            float[] color = GetSourceColor();
            float alpha = ResolveColor(paint, color);
            geometry.Draw(new SnapSolidRowPainter(this, color, alpha, paint, GetColorKeptComponents(paint)), GetDrawLimits());
        }
        else if (pattern is PdfShadingPattern shadingPattern)
        {
            DrawShadingPatternWithPaint(geometry, colorPaint, shadingPattern);
        }
        else if (pattern is PdfTilingPattern tilingPattern)
        {
            DrawTilingPatternWithPaint(geometry, paint, colorPaint, tilingPattern);
        }
    }

    /// <summary>
    /// Draws <paramref name="geometry"/> with <paramref name="pattern"/> as its source, placed in the content space of
    /// the host painting it (ISO 32000-2 8.7.3); an uncolored pattern takes the color of
    /// <paramref name="colorPaint"/> in its underlying color space.
    /// </summary>
    private void DrawTilingPatternWithPaint<TGeometry>(TGeometry geometry, PdfPaint paint, PdfPaint colorPaint, PdfTilingPattern pattern)
        where TGeometry : ISnapGeometry
    {
        PdfGroup group = pattern.Group;
        PdfTransparencyGroupContext transparencyGroup = pattern.TransparencyGroup;
        PdfTiling tiling = pattern.Tiling;
        PdfPaint? tintPaint = null;

        if (group.Uncolored)
        {
            tintPaint = GetUncoloredPatternTint(colorPaint);
        }

        if (CanTileByRepeating(pattern, _state.Host.PatternBase.PreConcat(group.Matrix)))
        {
            DrawTilingPeriods(geometry, paint, pattern, tiling, tintPaint);
        }
        else
        {
            DrawTiledLayer(geometry, paint, pattern, tiling, ResolveGroup(group, transparencyGroup), tintPaint);
        }
    }

    /// <summary>
    /// Returns the color the cell of an uncolored pattern paints in (ISO 32000-2 8.7.3.3): the components of
    /// <paramref name="colorPaint"/> in the pattern's underlying color space, without the pattern; with no underlying
    /// color space, a pattern color without content, which paints nothing.
    /// </summary>
    private static PdfPaint GetUncoloredPatternTint(PdfPaint colorPaint)
    {
        if (colorPaint.ColorSpace is PdfPatternColorSpaceConverter { UnderlyingColorSpace: { } underlyingColorSpace })
        {
            return colorPaint.WithSolidColor(underlyingColorSpace, colorPaint.Color);
        }
        else
        {
            return colorPaint.WithSolidColor(colorPaint.ColorSpace, colorPaint.Color);
        }
    }

    /// <summary>
    /// Draws <paramref name="geometry"/> with the content of <paramref name="host"/> as its source, in the content space
    /// its group's matrix places on <paramref name="placement"/>, composited as <paramref name="resolvedGroup"/>, its
    /// colors replaced by <paramref name="tintPaint"/>'s when it has one, over <paramref name="geometry"/> filled with
    /// <paramref name="backdropPaint"/> when it has one: its elements straight into the target when that composites the
    /// same, otherwise through the group's layer.
    /// </summary>
    private void DrawHostWithPaint<TGeometry>(
        TGeometry geometry,
        PdfPaint paint,
        IPdfGroupContent host,
        SnapLayerGroup resolvedGroup,
        in PdfMatrix placement,
        PdfPaint? tintPaint,
        PdfPaint? backdropPaint)
        where TGeometry : ISnapGeometry
    {
        if (ComposesAsElements(geometry, paint, host, resolvedGroup, placement))
        {
            if (backdropPaint != null)
            {
                FillBackdrop(geometry, backdropPaint);
            }

            ReplayHost(host, placement, tintPaint, paint);
        }
        else
        {
            PdfIntegerRectangle layerBounds = GetContentBounds(host.Bounds, placement, geometry.Bounds);
            using PdfMemoryBlock block = Scratch.MemoryPool.Rent(SnapLayer.GetResultLength(layerBounds, resolvedGroup), (int)PdfSnapMemoryCategory.Layers);
            using SnapLayer layer = SnapLayer.OpenElement(
                SnapLayer.CreateResult(layerBounds, resolvedGroup, block.Segment),
                layerBounds,
                resolvedGroup,
                _state.Target,
                keepsShape: _state.Target.ReadsGroupShape,
                Scratch,
                _cache);

            BeginGroupContent(layer);
            ReplayHost(host, placement, tintPaint, groupPaint: null);
            Restore();

            if (backdropPaint == null)
            {
                geometry.Draw(new SnapGroupRowPainter(this, layer, paint), GetDrawLimits());
            }
            else
            {
                var backdropColor = new float[ComponentCount];
                float backdropAlpha = ConvertPaintColor(backdropPaint, backdropColor);
                geometry.Draw(new SnapBackdropGroupRowPainter(this, layer, paint, backdropColor, backdropAlpha, backdropPaint), GetDrawLimits());
            }
        }
    }

    /// <summary>
    /// Resolves <paramref name="transparencyGroup"/>, declared by the host of <paramref name="group"/>, in the target.
    /// </summary>
    private SnapLayerGroup ResolveGroup(PdfGroup group, PdfTransparencyGroupContext transparencyGroup)
        => SnapLayerGroup.Resolve(transparencyGroup, _state.Target, GetHostMapping(group));

    /// <summary>
    /// Resolves <paramref name="transparencyGroup"/>, the group of <paramref name="command"/>, in the target. The page
    /// group, while overprint is applied, keeps the spot colorants its resources and the hosts nested in them declare
    /// and, when its content overprints and it declares no color space, blends in DeviceCMYK, the native color space of
    /// the press it is made for.
    /// </summary>
    private SnapLayerGroup ResolveHostGroup(DrawGroupCommand command, PdfTransparencyGroupContext transparencyGroup)
    {
        SnapLayerGroup resolvedGroup = ResolveGroup(command.Group, transparencyGroup);

        if (_executionContext.Parameters.ApplyOverprint
            && command.Group.IsRoot
            && command.Group.Resources != null)
        {
            resolvedGroup = resolvedGroup.WithSpotColorants(SnapSpotColorants.FromResources(command.Group.Resources));

            if (transparencyGroup.ColorSpace?.GetBlendingColorSpace() == null && (command.Recording.Features & PdfRecordingFeatures.Overprint) != 0)
            {
                resolvedGroup = resolvedGroup.WithColorSpace(PdfDeviceCmykColorSpaceConverter.Instance);
            }
        }

        return resolvedGroup;
    }

    /// <summary>
    /// Returns whether compositing <paramref name="host"/> as <paramref name="resolvedGroup"/> equals compositing its
    /// elements straight into the target with the group's paint applied to each, under no soft mask, its content,
    /// placed by <paramref name="placement"/>, wholly inside the geometry and the group keeping the target's spot
    /// colorants.
    /// </summary>
    private bool ComposesAsElements<TGeometry>(
        TGeometry geometry,
        PdfPaint paint,
        IPdfGroupContent host,
        SnapLayerGroup resolvedGroup,
        in PdfMatrix placement)
        where TGeometry : ISnapGeometry
    {
        PdfRectangle? hostBounds = host.Bounds;

        if (_state.SoftMask != null
            || geometry.WholePixels == null
            || hostBounds == null
            || !resolvedGroup.SpotColorants.Equals(_state.Target.SpotColorants))
        {
            return false;
        }

        PdfIntegerRectangle contentBounds = GetContentDeviceBounds(placement, hostBounds.Value);

        return PdfIntegerRectangle.Intersect(contentBounds, geometry.WholePixels.Value) == contentBounds
            && (ComposesAsSingleElement(host.Recording, resolvedGroup, paint) || ComposesAsGroupElements(resolvedGroup, paint));
    }

    /// <summary>
    /// Returns whether <paramref name="recording"/> is one element whose paints, the stroke paint of a fill and stroke
    /// included, are of Normal blend mode, their alpha taken as shape as the group's is, overprinting only in a
    /// non-isolated group, whose backdrop is the target's, in the target's color space.
    /// </summary>
    private bool ComposesAsSingleElement(PdfCommandRecorder recording, SnapLayerGroup resolvedGroup, PdfPaint paint)
    {
        IPaintCommand? element = recording.GetSingleElement();
        PdfPaint? strokePaint = null;

        if (element is DrawPathCommand pathCommand)
        {
            strokePaint = pathCommand.StrokePaint;
        }

        return element?.Paint != null
            && ComposesAsElementPaint(element.Paint, resolvedGroup.Isolated, paint)
            && (strokePaint == null || ComposesAsElementPaint(strokePaint, resolvedGroup.Isolated, paint))
            && ReferenceEquals(resolvedGroup.ColorSpace, _state.Target.ColorSpace);
    }

    /// <summary>
    /// Returns whether <paramref name="elementPaint"/> is of Normal blend mode, its alpha taken as shape as
    /// <paramref name="paint"/>'s is, overprinting only in a non-isolated group.
    /// </summary>
    private static bool ComposesAsElementPaint(PdfPaint elementPaint, bool isolated, PdfPaint paint)
    {
        return elementPaint.BlendMode.IsNormal()
            && (!elementPaint.Overprint || !isolated)
            && elementPaint.AlphaIsShape == paint.AlphaIsShape;
    }

    /// <summary>
    /// Returns whether <paramref name="resolvedGroup"/> composites as its elements (ISO 32000-2 11.4.8 NOTE 5): a
    /// non-isolated group with the knockout attribute of the target, composited with Normal and shape and opacity 1,
    /// within a rectangle clip.
    /// </summary>
    private bool ComposesAsGroupElements(SnapLayerGroup resolvedGroup, PdfPaint paint)
    {
        return !resolvedGroup.Isolated
            && !resolvedGroup.Knockout
            && !_state.Target.Knockout
            && paint.IsOpaqueNormal
            && (_state.Clip == null || _state.Clip.IsRectangle);
    }

    /// <summary>
    /// Saves the state and makes a group's <paramref name="layer"/> the target of the content drawn into it (ISO 32000-2
    /// 11.4), starting with no clip and no soft mask (11.6.6), until the matching restore.
    /// </summary>
    private void BeginGroupContent(SnapLayer layer)
    {
        Save();
        _state.Target = layer;
        _state.SetClip(null);
        _state.SetSoftMask(null);
    }

    /// <summary>
    /// Starts drawing into <paramref name="layer"/> apart from the page: under <paramref name="deviceMatrix"/> and
    /// <paramref name="visibleRegion"/>, with no clip, soft mask, tint or group paint, as a host of its own, adding
    /// nothing to the content tree, until <see cref="EndLocalDrawing"/>.
    /// </summary>
    private void BeginLocalDrawing(SnapLayer layer, in PdfMatrix deviceMatrix, PdfRectangle? visibleRegion)
    {
        Save();
        _state = _state.CreateLocal(layer, deviceMatrix, visibleRegion, _savedStates.Count);
    }

    /// <summary>
    /// Ends drawing started with <see cref="BeginLocalDrawing"/>: drops the text object it left open and restores to
    /// before its own save.
    /// </summary>
    private void EndLocalDrawing()
    {
        DiscardTextObject(_state.Host);

        RestoreTo(_state.Host.SaveCount);
        Restore();
    }

    private readonly struct SnapRectangleGeometry : ISnapGeometry
    {
        private readonly PdfSnapSurface _surface;
        private readonly PdfIntegerRectangle _pixels;

        public SnapRectangleGeometry(PdfSnapSurface surface, in PdfIntegerRectangle pixels)
        {
            _surface = surface;
            _pixels = pixels;
        }

        /// <inheritdoc />
        public PdfIntegerRectangle Bounds => _pixels;

        /// <inheritdoc />
        public PdfIntegerRectangle? WholePixels => _pixels;

        /// <inheritdoc />
        public void Draw<TPainter>(TPainter painter, in PdfIntegerRectangle limits)
            where TPainter : ISnapRowPainter
        {
            _surface.Draw(new SnapRectangleSource(_pixels, limits), painter);
        }
    }
}
