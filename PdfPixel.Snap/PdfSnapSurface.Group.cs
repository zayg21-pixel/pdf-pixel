using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Text;
using PdfPixel.Snap.Transparency;
using PdfPixel.Transparency;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
    /// <summary>
    /// Composites what <paramref name="source"/> painted over this surface with Normal, alpha 1 and no soft mask, its
    /// pixels on this surface's pixels, within the current clip.
    /// </summary>
    /// <param name="source">The surface whose pixels are drawn; another surface than this one.</param>
    public void DrawSurface(PdfSnapSurface source)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        if (ReferenceEquals(source, this))
        {
            throw new ArgumentException("A surface cannot be drawn onto itself.", nameof(source));
        }

        if (!_state.DeviceMatrix.IsIdentity)
        {
            // TODO: A surface placed by any matrix but the identity is still to be drawn, through the image path.
            throw new NotSupportedException("A surface can only be drawn under the identity matrix yet.");
        }

        PdfIntegerRectangle bounds = PdfIntegerRectangle.Intersect(source._root.PaintedBounds, GetDrawLimits());

        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        PrepareTextObjectDraw(DefaultGroupPaint);
        new SnapRectangleGeometry(this, bounds).Draw(new SnapGroupRowPainter(this, source._root, DefaultGroupPaint), GetDrawLimits());
    }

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

            ReplayHost(command, placement, tintPaint);
        }
        else
        {
            PrepareTextObjectDraw(paint);

            PdfIntegerRectangle bounds;

            if (backdropPaint != null)
            {
                bounds = GetDrawLimits();
            }
            else
            {
                bounds = GetContentBounds(command.Bounds, placement, GetDrawLimits());
            }

            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            SnapLayerGroup resolvedGroup = ResolveHostGroup(command, transparencyGroup);
            DrawHostWithPaint(new SnapRectangleGeometry(this, bounds), paint, command, resolvedGroup, placement, tintPaint, backdropPaint);
        }
    }

    /// <summary>
    /// Draws the glyphs of a Type 3 text show, each its content straight into the target: an uncolored glyph in the
    /// color of the command's paint, skipped when it paints nothing.
    /// </summary>
    private void DrawType3Text(DrawType3TextCommand command)
    {
        PdfMatrix placement = _state.DeviceMatrix.PreConcat(command.Matrix);
        PdfPaint? uncoloredTintPaint = null;

        if (command.Paint != null)
        {
            uncoloredTintPaint = GetColorPaint(ApplyGroupPaint(command.Paint));
        }

        foreach (PdfType3Glyph glyph in command.Glyphs)
        {
            if (!glyph.Group.Uncolored)
            {
                ReplayHost(glyph, placement, _state.TintPaint);
            }
            else if (uncoloredTintPaint != null)
            {
                ReplayHost(glyph, placement, uncoloredTintPaint);
            }
        }
    }

    /// <summary>
    /// Fills <paramref name="geometry"/> with the color of <paramref name="backdropPaint"/>, which no tint replaces.
    /// </summary>
    private void FillBackdrop<TGeometry>(TGeometry geometry, PdfPaint backdropPaint)
        where TGeometry : ISnapGeometry
    {
        PdfIntegerRectangle bounds = geometry.Bounds;

        if (bounds.Width <= 0 || bounds.Height <= 0)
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
            return _state.TintPaint;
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
        PdfPatternContent? patternContent = colorPaint.PatternContent;

        if (patternContent == null && colorPaint.ColorSpace.PaintsNothing)
        {
            // Painting in the color space has no effect (ISO 32000-2 8.6.6.4).
        }
        else if (patternContent == null)
        {
            float[] color = GetSourceColor();
            float alpha = ResolveColor(paint, color);
            geometry.Draw(new SnapSolidRowPainter(this, color, alpha, paint, GetColorKeptComponents(paint)), GetDrawLimits());
        }
        else if (patternContent is PdfShadingPatternContent shadingContent)
        {
            DrawShadingPatternWithPaint(geometry, colorPaint, shadingContent);
        }
        else if (patternContent is PdfTilingPatternContent tilingContent)
        {
            DrawTilingPatternWithPaint(geometry, paint, colorPaint, tilingContent);
        }
    }

    /// <summary>
    /// Draws <paramref name="geometry"/> with <paramref name="patternContent"/> as its source, placed in the content
    /// space of the host painting it (ISO 32000-2 8.7.3); an uncolored pattern takes the color of
    /// <paramref name="colorPaint"/> in its underlying color space.
    /// </summary>
    private void DrawTilingPatternWithPaint<TGeometry>(TGeometry geometry, PdfPaint paint, PdfPaint colorPaint, PdfTilingPatternContent patternContent)
        where TGeometry : ISnapGeometry
    {
        PdfGroup group = patternContent.Group;
        PdfTransparencyGroupContext transparencyGroup = group.TransparencyGroup
            ?? throw new InvalidOperationException("Pattern content has no transparency group.");
        PdfTiling tiling = patternContent.Tiling;
        PdfPaint? tintPaint = null;

        if (group.Uncolored)
        {
            tintPaint = GetUncoloredPatternTint(colorPaint);
        }

        if (CanTileByRepeating(tiling, _state.PatternBase.PreConcat(group.Matrix)))
        {
            DrawTilingPeriods(geometry, paint, patternContent, tiling, tintPaint);
        }
        else
        {
            DrawTiledLayer(geometry, paint, patternContent, tiling, ResolveGroup(group, transparencyGroup), tintPaint);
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

            Save();
            _state.GroupPaint = paint;
            ReplayHost(host, placement, tintPaint);
            Restore();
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
            ReplayHost(host, placement, tintPaint);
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

            if (transparencyGroup.ColorSpace?.GetBlendingColorSpace() == null && command.Recording.UsesOverprint())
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
        return SnapBlendFunctions.IsNormal(elementPaint.BlendMode)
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
            && SnapBlendFunctions.IsNormal(paint.BlendMode)
            && paint.Alpha == 1
            && (_state.Clip == null || _state.Clip.IsRectangle);
    }

    private PdfIntegerRectangle GetDeviceBounds(in PdfRectangle userBounds)
        => PdfIntegerRectangle.Intersect(PdfSnapGrid.RoundOut(_state.DeviceMatrix.MapRect(userBounds)), GetDrawLimits());

    /// <summary>
    /// Returns the device pixels of <paramref name="bounds"/>, placed by <paramref name="matrix"/>, padded by one pixel
    /// for hairlines and shapes or images grown to a pixel, within the draw limits.
    /// </summary>
    private PdfIntegerRectangle GetContentDeviceBounds(in PdfMatrix matrix, in PdfRectangle bounds)
    {
        PdfIntegerRectangle deviceBounds = PdfSnapGrid.RoundOut(matrix.MapRect(bounds));
        PdfIntegerRectangle paddedBounds = new(deviceBounds.Left - 1, deviceBounds.Top - 1, deviceBounds.Right + 1, deviceBounds.Bottom + 1);

        return PdfIntegerRectangle.Intersect(paddedBounds, GetDrawLimits());
    }

    /// <summary>
    /// Returns the part of <paramref name="geometryBounds"/> content within <paramref name="bounds"/>, placed by
    /// <paramref name="placement"/>, reaches; all of it when the content is unbounded.
    /// </summary>
    private PdfIntegerRectangle GetContentBounds(PdfRectangle? bounds, in PdfMatrix placement, in PdfIntegerRectangle geometryBounds)
    {
        if (bounds != null)
        {
            return PdfIntegerRectangle.Intersect(geometryBounds, GetContentDeviceBounds(placement, bounds.Value));
        }
        else
        {
            return geometryBounds;
        }
    }

    /// <summary>
    /// Saves the state and makes a group's <paramref name="layer"/> the target of the content drawn into it (ISO 32000-2
    /// 11.4), starting with no clip and no soft mask (11.6.6), until the matching restore.
    /// </summary>
    private void BeginGroupContent(SnapLayer layer)
    {
        Save();
        _state.Target = layer;
        _state.GroupPaint = null;
        _state.SetClip(null);
        _state.SetSoftMask(null);
    }

    /// <summary>
    /// Starts drawing into <paramref name="layer"/> apart from the page: under <paramref name="deviceMatrix"/> and
    /// <paramref name="visibleRegion"/>, with no clip, soft mask, tint or open text object, adding nothing to the content
    /// tree, until <see cref="EndLocalDrawing"/>.
    /// </summary>
    private void BeginLocalDrawing(SnapLayer layer, in PdfMatrix deviceMatrix, PdfRectangle? visibleRegion)
    {
        SnapTextObject? textObject = _textObject;
        _textObject = null;

        Save();
        _state = _state.CreateLocal(layer, deviceMatrix, visibleRegion, textObject);
    }

    /// <summary>
    /// Ends drawing started with <see cref="BeginLocalDrawing"/>: drops a text object it left open, restores to before
    /// its own save and takes back the text object set aside.
    /// </summary>
    private void EndLocalDrawing()
    {
        if (_state.LocalSaveDepth == null)
        {
            throw new InvalidOperationException("No local drawing is open.");
        }

        SnapTextObject? textObject = _state.SetAsideTextObject;

        if (_textObject != null)
        {
            DropTextObject(_textObject);
        }

        while (_state.LocalSaveDepth > 0)
        {
            Restore();
        }

        Restore();
        _textObject = textObject;
    }

    /// <summary>
    /// Begins a text object, closing one left open without the clip its glyphs gathered; a knockout group opens only
    /// with its first draw that needs one.
    /// </summary>
    private void BeginTextObject(bool knockout)
    {
        if (_textObject != null)
        {
            _textObject.ClipOutlines = null;
        }

        CloseTextObject();

        _textObject = new SnapTextObject(_state.Target, GetDrawLimits(), _savedStates.Count, knockout);
    }

    /// <summary>
    /// Opens the text object's knockout group (ISO 32000-2 9.3.8) for the first draw that is not opaque Normal, which
    /// would composite the same without it.
    /// </summary>
    private void PrepareTextObjectDraw(PdfPaint paint)
    {
        if (_textObject != null
            && _textObject.Knockout
            && _textObject.Group == null
            && ReferenceEquals(_state.Target, _textObject.Parent)
            && (paint.Alpha < 1 || !SnapBlendFunctions.IsNormal(paint.BlendMode)))
        {
            // TODO: Draws before the one opening the group are already composited into the parent, so they are not
            // knocked out by the draws after it.
            SnapLayerGroup resolvedGroup = SnapLayerGroup.Resolve(TextObjectGroup, _textObject.Parent, _state.DeviceColorMapping);
            PdfMemoryBlock block = Scratch.MemoryPool.Rent(SnapLayer.GetResultLength(_textObject.Limits, resolvedGroup), (int)PdfSnapMemoryCategory.Layers);
            _textObject.GroupBlock = block;
            PdfImageSamples result = SnapLayer.CreateResult(_textObject.Limits, resolvedGroup, block.Segment);
            _textObject.Group = SnapLayer.OpenElement(
                result,
                _textObject.Limits,
                resolvedGroup,
                _textObject.Parent,
                keepsShape: _textObject.Parent.ReadsGroupShape,
                Scratch,
                _cache);
            _state.Target = _textObject.Group;
        }
    }

    /// <summary>
    /// Ends the text object, compositing its knockout group with Normal, alpha 1 and no soft mask (ISO 32000-2 9.3.8),
    /// then intersecting the clip with the outlines its glyphs added, as one path by the non-zero winding rule (9.3.6).
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void CloseTextObject()
    {
        if (_textObject == null)
        {
            return;
        }

        SnapTextObject textObject = _textObject;
        _textObject = null;

        if (textObject.Group != null)
        {
            SnapLayer group = textObject.Group;
            SnapLayer parent = textObject.Parent;
            PdfIntegerRectangle bounds = group.ElementBounds;
            SnapColorConverter? converter = parent.GetGroupConverter(group, DefaultGroupPaint);
            Span<SnapCoverageRun> rowRuns = stackalloc SnapCoverageRun[1];
            rowRuns[0] = new SnapCoverageRun(bounds.Left, bounds.Width, isFull: true);

            for (int y = bounds.Top; y < bounds.Bottom; y++)
            {
                parent.ComposeGroupRow(new SnapCoverageRow(y, bounds.Left, rowRuns, ReadOnlySpan<float>.Empty), group, converter, SnapRowValues.One, DefaultGroupPaint);
            }

            if (ReferenceEquals(_state.Target, group))
            {
                _state.Target = parent;
            }
        }

        textObject.Dispose();

        if (textObject.ClipOutlines != null)
        {
            ApplyClip(textObject.ClipOutlines.ToPath(), PdfMatrix.Identity);
        }
    }

    /// <summary>
    /// Drops the text object a recording replayed after <paramref name="savesAfterOwnSave"/> saves left open when its
    /// replay failed: its knockout group is disposed without being composited.
    /// </summary>
    private void DiscardTextObject(int savesAfterOwnSave)
    {
        if (_textObject == null || _textObject.SaveCount < savesAfterOwnSave)
        {
            return;
        }

        DropTextObject(_textObject);
    }

    /// <summary>
    /// Drops <paramref name="textObject"/>, the open text object, without compositing it: its knockout group is
    /// disposed.
    /// </summary>
    private void DropTextObject(SnapTextObject textObject)
    {
        _textObject = null;

        if (textObject.Group != null && ReferenceEquals(_state.Target, textObject.Group))
        {
            _state.Target = textObject.Parent;
        }

        textObject.Dispose();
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
            _surface.Draw(new SnapRectangleSource(_surface.Rasterizer, _pixels, limits), painter);
        }
    }
}
