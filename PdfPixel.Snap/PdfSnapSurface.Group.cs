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
using System;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
    /// <summary>
    /// Draws the page group, its colorants separated or not for everything in it. Those not visible are left out where
    /// they are mixed; a surface naming colorants chooses them by its channels.
    /// </summary>
    private void DrawPageGroup(DrawGroupCommand command, PdfPaint paint)
    {
        Save();
        _state.SeparatesColorants = SeparatesPageColorants(command, _executionContext.Parameters.ColorantSeparation);

        if (_state.SeparatesColorants && _root.SpotColorants.Count == 0)
        {
            _state.VisibleColorants = _executionContext.Parameters.VisibleColorants;
        }

        DrawGroup(command, paint);
        Restore();
    }

    /// <summary>
    /// Returns whether the colorants of the page <paramref name="command"/> draws are separated under
    /// <paramref name="colorantSeparation"/>.
    /// </summary>
    private static bool SeparatesPageColorants(DrawGroupCommand command, PdfColorantSeparation colorantSeparation)
    {
        switch (colorantSeparation)
        {
            case PdfColorantSeparation.Never:
            {
                return false;
            }
            case PdfColorantSeparation.Automatic:
            {
                return (command.Recording.Features & PdfRecordingFeatures.Overprint) != 0
                    || command.Group.Resources?.GetSpotColorants().Count > 0;
            }
            case PdfColorantSeparation.Always:
            {
                return true;
            }
            default:
            {
                throw new ArgumentOutOfRangeException(nameof(colorantSeparation), colorantSeparation, message: null);
            }
        }
    }

    /// <summary>
    /// Draws the content of a host over its backdrop, when it has one, filling the clip.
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
            DrawTiledLayer(geometry, paint, pattern, tiling, ResolveGroup(transparencyGroup), tintPaint);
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
    /// Draws <paramref name="geometry"/> with the content of <paramref name="host"/> as its source, composited as
    /// <paramref name="resolvedGroup"/> over <paramref name="backdropPaint"/> when it has one.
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

            BeginGroupContent(layer, resolvedGroup);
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

    private SnapLayerGroup ResolveGroup(PdfTransparencyGroupContext transparencyGroup)
        => SnapLayerGroup.Resolve(transparencyGroup, _state.Target, _state.Host.DefaultColorSpaces, _state.ContentColorMapping);

    /// <summary>
    /// Resolves <paramref name="transparencyGroup"/> in the target; the page group keeps the spot colorants of the surface,
    /// or its own on a surface without them when they are separated, and, when it declares no color space, blends in the
    /// one <see cref="GetPageColorSpace"/> returns.
    /// </summary>
    private SnapLayerGroup ResolveHostGroup(DrawGroupCommand command, PdfTransparencyGroupContext transparencyGroup)
    {
        SnapLayerGroup resolvedGroup = ResolveGroup(transparencyGroup);

        if (command.Group.IsRoot)
        {
            if (_state.SeparatesColorants
                && resolvedGroup.SpotColorants.Count == 0
                && command.Group.Resources != null)
            {
                resolvedGroup = resolvedGroup.WithSpotColorants(SnapSpotColorants.FromColorants(command.Group.Resources.GetSpotColorants()));
            }

            if (transparencyGroup.ColorSpace?.GetBlendingColorSpace() == null)
            {
                PdfColorSpaceConverter? pageColorSpace = GetPageColorSpace();

                if (pageColorSpace != null)
                {
                    resolvedGroup = resolvedGroup.WithColorSpace(pageColorSpace, _state.ContentColorMapping);
                }
            }
        }

        return resolvedGroup;
    }

    /// <summary>
    /// Returns the color space a page group that declares none blends in: DeviceCMYK when its colorants are separated,
    /// the device color space of the output intent otherwise, or <see langword="null"/> for the color space of the
    /// surface.
    /// </summary>
    private PdfColorSpaceConverter? GetPageColorSpace()
    {
        PdfColorSpaceConverter? outputIntent = _executionContext.Parameters.OutputIntent;

        if (_state.SeparatesColorants)
        {
            return PdfDeviceCmykColorSpaceConverter.Instance;
        }
        else if (outputIntent != null)
        {
            return PdfColorSpaceConverter.GetDeviceColorSpace(outputIntent.Components);
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Returns whether compositing <paramref name="host"/> as <paramref name="resolvedGroup"/> equals compositing its
    /// elements straight into the target with the group's paint applied to each.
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
    /// Returns whether <paramref name="recording"/> is one element that composites the same without its group.
    /// </summary>
    private bool ComposesAsSingleElement(PdfCommandRecorder recording, SnapLayerGroup resolvedGroup, PdfPaint paint)
    {
        SnapLayer target = _state.Target;
        IPaintCommand? element = recording.GetSingleElement();
        PdfPaint? strokePaint = null;

        if (element is DrawPathCommand pathCommand)
        {
            strokePaint = pathCommand.StrokePaint;
        }

        return element?.Paint != null
            && ComposesAsElementPaint(element.Paint, resolvedGroup.Isolated, paint)
            && (strokePaint == null || ComposesAsElementPaint(strokePaint, resolvedGroup.Isolated, paint))
            && ReferenceEquals(resolvedGroup.ColorSpace, target.ColorSpace)
            && ReferenceEquals(resolvedGroup.DeviceColorMapping.Find(resolvedGroup.ColorSpace), target.DeviceColorMapping.Find(target.ColorSpace))
            && resolvedGroup.ContentColorMapping.Equals(_state.ContentColorMapping);
    }

    /// <summary>
    /// Returns whether <paramref name="elementPaint"/> is of Normal blend mode, its alpha taken as shape as
    /// <paramref name="paint"/>'s is, overprinting only in a non-isolated group.
    /// </summary>
    private bool ComposesAsElementPaint(PdfPaint elementPaint, bool isolated, PdfPaint paint)
    {
        return elementPaint.BlendMode.IsNormal()
            && (!AppliesOverprint(elementPaint) || !isolated)
            && elementPaint.AlphaIsShape == paint.AlphaIsShape;
    }

    /// <summary>
    /// Returns whether <paramref name="resolvedGroup"/> composites as its elements (ISO 32000-2 11.4.8 NOTE 5).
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
    /// Saves the state and makes the <paramref name="layer"/> of <paramref name="group"/> the target of the content drawn
    /// into it (ISO 32000-2 11.4), its device colors interpreted as the group says (11.7.2), starting with no clip and no
    /// soft mask (11.6.6) and with every colorant visible, until the matching restore.
    /// </summary>
    private void BeginGroupContent(SnapLayer layer, SnapLayerGroup group)
    {
        Save();
        _state.Target = layer;
        _state.ContentColorMapping = group.ContentColorMapping;
        _state.VisibleColorants = null;
        _state.SetClip(null);
        _state.SetSoftMask(null);
    }

    /// <summary>
    /// Starts drawing into <paramref name="layer"/> apart from the page: under <paramref name="deviceMatrix"/> and
    /// <paramref name="visibleRegion"/>, its device colors interpreted in <paramref name="contentColorMapping"/>, with no
    /// clip, soft mask, tint or group paint, as a host of its own, adding nothing to the content tree, until
    /// <see cref="EndLocalDrawing"/>.
    /// </summary>
    private void BeginLocalDrawing(SnapLayer layer, in PdfMatrix deviceMatrix, PdfDeviceColorMapping contentColorMapping, PdfRectangle? visibleRegion)
    {
        Save();
        _state = _state.CreateLocal(layer, deviceMatrix, contentColorMapping, visibleRegion, _savedStates.Count);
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
