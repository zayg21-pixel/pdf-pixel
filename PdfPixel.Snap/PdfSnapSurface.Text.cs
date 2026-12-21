using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Fonts;
using PdfPixel.Geometry;
using PdfPixel.Rendering.Text;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Text;
using PdfPixel.Text;
using System;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
    /// <summary>
    /// Fills or strokes shaped <paramref name="glyphs"/>, or adds their outlines to the clip, as the style of
    /// <paramref name="paint"/> says. Inside a text object the outlines clip when it ends, otherwise at once.
    /// </summary>
    /// <param name="glyphs">The shaped glyphs, in text space.</param>
    /// <param name="matrix">The matrix from text space to current user space.</param>
    /// <param name="paint">The paint the glyphs are drawn with.</param>
    public void DrawText(in ReadOnlyMemory<ShapedGlyph> glyphs, in PdfMatrix matrix, PdfPaint paint)
    {
        if (paint == null)
        {
            throw new ArgumentNullException(nameof(paint));
        }

        PdfRectangle bounds = PdfTextRenderUtilities.GetTextBounds(glyphs.Span, matrix);

        if (paint.Style == PdfPaintStyle.Stroke)
        {
            bounds = bounds.InflateForStroke(paint.RequireStrokeStyle());
        }

        DrawText(glyphs, matrix, paint, bounds);
    }

    /// <summary>
    /// Draws text antialiased: filled text from glyph stencils, stroked text from its stroke outline.
    /// </summary>
    private void DrawText(in ReadOnlyMemory<ShapedGlyph> glyphs, in PdfMatrix matrix, PdfPaint paint, PdfRectangle? textBounds)
    {
        if (glyphs.IsEmpty || IsEmpty)
        {
            return;
        }

        if (paint.Style == PdfPaintStyle.Clip)
        {
            AddTextClip(glyphs, matrix);
        }
        else if (textBounds == null || !IsOutsideDrawLimits(textBounds.Value))
        {
            if (paint.Style == PdfPaintStyle.Stroke)
            {
                PdfPath textPath = PdfTextRenderUtilities.GetTextPath(glyphs.Span, matrix);

                DrawOutline(BuildStrokeOutline(textPath, paint.RequireStrokeStyle()), snapsRectangle: false, paint);
            }
            else
            {
                PdfIntegerRectangle glyphBounds = (textBounds != null) ? GetDeviceBounds(textBounds.Value) : GetDrawLimits();

                DrawWithPaint(new SnapGlyphGeometry(this, glyphs, matrix, glyphBounds), paint);
            }
        }
    }

    /// <summary>
    /// Adds the glyphs' outlines to the open text object's clip, or clips to them at once outside a text object;
    /// glyphs without outlines add nothing, so a text object showing only those does not clip (ISO 32000-2 9.3.6).
    /// </summary>
    private void AddTextClip(in ReadOnlyMemory<ShapedGlyph> glyphs, in PdfMatrix matrix)
    {
        PdfPath textPath = PdfTextRenderUtilities.GetTextPath(glyphs.Span, matrix);

        if (textPath.IsEmpty)
        {
            return;
        }

        SnapTextObject? textObject = _state.Host.TextObject;

        if (textObject != null)
        {
            if (textObject.ClipOutlines == null)
            {
                textObject.ClipOutlines = new PdfPathBuilder();
            }

            textObject.ClipOutlines.AddPath(textPath.Transform(_state.DeviceMatrix));
        }
        else
        {
            ApplyClip(textPath, _state.DeviceMatrix);
        }
    }

    /// <summary>
    /// Places each glyph's stencil where <see cref="PdfSnapGrid.GetGlyphPlacement"/> puts it; a glyph too large for a
    /// stencil is rasterized there.
    /// </summary>
    private void DrawGlyphStencils<TSink>(in ReadOnlyMemory<ShapedGlyph> glyphs, in PdfMatrix matrix, in PdfIntegerRectangle limits, ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        PdfMatrix textToDevice = _state.DeviceMatrix.PreConcat(matrix);
        bool areaCoverage = _executionContext.Parameters.Antialias;
        SnapGlyphStencilCache glyphStencils = _cache.GlyphStencils;

        foreach (ShapedGlyph glyph in glyphs.Span)
        {
            ushort? glyphId = glyph.GlyphId;

            if (glyphId == null)
            {
                continue;
            }

            PdfMatrix glyphToDevice = textToDevice.PreConcat(PdfMatrix.CreateScale(glyph.Scale, -1f));
            PdfPoint origin = textToDevice.MapPoint(new PdfPoint(glyph.X, glyph.Y));
            SnapGlyphPlacement placement = PdfSnapGrid.GetGlyphPlacement(glyphToDevice, origin);

            SnapGlyphStencilKey key = new(glyph.CharacterInfo.Typeface, glyphId.Value, placement.SubpixelPlacement, areaCoverage);
            SnapStencil? stencil = glyphStencils.GetStencil(key, Rasterizer, Scratch.MemoryPool);

            if (stencil != null)
            {
                PlaceStencil(stencil, placement.OriginX + stencil.Left, placement.OriginY + stencil.Top, limits, ref sink);
            }
            else
            {
                DrawGlyphOutline(key, placement.DevicePlacement, limits, ref sink);
            }
        }
    }

    /// <summary>
    /// Rasterizes the glyph of <paramref name="key"/> straight into <paramref name="sink"/> through
    /// <paramref name="devicePlacement"/>.
    /// </summary>
    private void DrawGlyphOutline<TSink>(in SnapGlyphStencilKey key, in PdfMatrix devicePlacement, in PdfIntegerRectangle limits, ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        SnapEdgeList edges = Rasterizer.StartOutline();
        PdfPath? glyphPath = key.Typeface.GetPath(key.GlyphId);

        if (glyphPath != null)
        {
            edges.AddPath(glyphPath, devicePlacement);
        }

        Rasterizer.Rasterize(edges, PdfPathFillType.Winding, key.AreaCoverage, limits, ref sink);
    }

    private readonly struct SnapGlyphGeometry : ISnapGeometry
    {
        private readonly PdfSnapSurface _surface;
        private readonly ReadOnlyMemory<ShapedGlyph> _glyphs;
        private readonly PdfMatrix _matrix;

        public SnapGlyphGeometry(PdfSnapSurface surface, in ReadOnlyMemory<ShapedGlyph> glyphs, in PdfMatrix matrix, in PdfIntegerRectangle bounds)
        {
            _surface = surface;
            _glyphs = glyphs;
            _matrix = matrix;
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
            _surface.Draw(new SnapGlyphSource(_surface, _glyphs, _matrix, limits), painter);
        }
    }

    /// <summary>
    /// The coverage of glyphs within limits.
    /// </summary>
    private readonly struct SnapGlyphSource : ISnapCoverageSource
    {
        private readonly PdfSnapSurface _surface;
        private readonly ReadOnlyMemory<ShapedGlyph> _glyphs;
        private readonly PdfMatrix _matrix;
        private readonly PdfIntegerRectangle _limits;

        public SnapGlyphSource(PdfSnapSurface surface, in ReadOnlyMemory<ShapedGlyph> glyphs, in PdfMatrix matrix, in PdfIntegerRectangle limits)
        {
            _surface = surface;
            _glyphs = glyphs;
            _matrix = matrix;
            _limits = limits;
        }

        /// <inheritdoc />
        public void Rasterize<TSink>(ref TSink sink)
            where TSink : ISnapCoverageSink
        {
            _surface.DrawGlyphStencils(_glyphs, _matrix, _limits, ref sink);
        }
    }
}
