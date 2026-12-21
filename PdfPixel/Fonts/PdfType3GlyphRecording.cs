using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Rendering;
using PdfPixel.Rendering.Text;
using PdfPixel.Resources;

namespace PdfPixel.Fonts;

/// <summary>
/// The recording of a Type 3 glyph description and the graphics state it started in.
/// </summary>
internal sealed class PdfType3GlyphRecording
{
    private readonly PdfPaint _fillPaint;
    private readonly PdfPaint _strokePaint;
    private readonly PdfTextState _textState;
    private readonly bool _hasSoftMask;
    private readonly bool _knockout;
    private readonly PdfRectangle _clipBounds;
    private readonly PdfResourceNode _resources;
    private readonly PdfType3GlyphDescription _description;

    public PdfType3GlyphRecording(PdfCommandRecorder recording, PdfGraphicsState glyphState, in PdfType3GlyphDescription description)
    {
        Recording = recording;
        _description = description;
        _fillPaint = glyphState.FillPaint;
        _strokePaint = glyphState.StrokePaint;
        _textState = glyphState.TextState;
        _hasSoftMask = glyphState.SoftMask != null;
        _knockout = glyphState.Knockout;
        _clipBounds = glyphState.ClipBounds;
        // A glyph state inherits the resources its glyph description resolves against (PdfType3Font.GetGlyphResources).
        _resources = glyphState.InheritedResources;
    }

    /// <summary>
    /// Gets the recorded glyph description.
    /// </summary>
    public PdfCommandRecorder Recording { get; }

    /// <summary>
    /// Returns whether the glyph description, started in <paramref name="glyphState"/>, records the same as
    /// <see cref="Recording"/>: a colored glyph with the same paints, an uncolored one with the same alpha, alpha source and
    /// blend mode, and stroke style (ISO 32000-2 8.6.8); the stroke paint only when the glyph strokes or shows text; the
    /// text state, soft mask presence and knockout only when it shows text; the clip bounds only when it paints a shading
    /// or shows text; the resources only when it names one.
    /// </summary>
    public bool Matches(PdfGraphicsState glyphState)
    {
        // The glyph description is the same content stream every time, so text it showed once it shows again; one that
        // showed none never reads the text state, which positioning operators alone change without painting. An inherited
        // soft mask is applied where the glyph is drawn, not recorded; only text objects inside the glyph read whether one
        // is set, as they read knockout. A soft mask the glyph sets itself is its own content. The clip bounds place a
        // shading and the clip of the Type 3 glyphs the glyph shows; the clip itself is applied where the glyph is drawn.
        bool showsText = (Recording.Features & PdfRecordingFeatures.Text) != 0;
        bool readsClipBounds = showsText || _description.PaintsShading;
        bool readsStrokePaint = showsText || _description.Strokes;
        bool samePaints;

        if (_description.BoundingBox == null)
        {
            samePaints = _fillPaint.Equals(glyphState.FillPaint)
                && (!readsStrokePaint || _strokePaint.Equals(glyphState.StrokePaint));
        }
        else
        {
            samePaints = HasSameCompositing(_fillPaint, glyphState.FillPaint)
                && (!readsStrokePaint || HasSameStroking(glyphState.StrokePaint));
        }

        return samePaints
            && (!showsText || HasSameTextObjects(glyphState))
            && (!readsClipBounds || _clipBounds == glyphState.ClipBounds)
            && (!_description.UsesResources || ReferenceEquals(_resources, glyphState.InheritedResources));
    }

    private bool HasSameTextObjects(PdfGraphicsState glyphState)
    {
        return _textState.Equals(glyphState.TextState)
            && _hasSoftMask == (glyphState.SoftMask != null)
            && _knockout == glyphState.Knockout;
    }

    private bool HasSameStroking(PdfPaint strokePaint)
    {
        return HasSameCompositing(_strokePaint, strokePaint)
            && Equals(_strokePaint.StrokeStyle, strokePaint.StrokeStyle);
    }

    private static bool HasSameCompositing(PdfPaint recordedPaint, PdfPaint paint)
    {
        return recordedPaint.Alpha == paint.Alpha
            && recordedPaint.AlphaIsShape == paint.AlphaIsShape
            && recordedPaint.BlendMode == paint.BlendMode;
    }
}
