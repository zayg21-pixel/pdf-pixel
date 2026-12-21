using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Pattern;
using PdfPixel.Rendering.Text;
using PdfPixel.Resources;
using PdfPixel.Transparency;
using System;
using System.Collections.Generic;

namespace PdfPixel.Rendering;

/// <summary>
/// Graphics state for PDF rendering - corresponds to the PDF graphics state stack (q/Q operators).
/// </summary>
public class PdfGraphicsState
{
    /// <summary>
    /// Initializes a new graphics state for content that starts a rendering.
    /// </summary>
    /// <param name="inheritedResources">The resources nested content without its own resources resolves against.</param>
    /// <param name="clipBounds">Initial clip bounds.</param>
    /// <param name="recursionGuard">Guard set used to detect and break XObject recursion cycles.</param>
    /// <param name="observer">Execution observer to notify on long-running operations.</param>
    /// <param name="renderingParameters">Parameters for PDF page rendering.</param>
    internal PdfGraphicsState(PdfResourceNode inheritedResources, in PdfRectangle clipBounds, HashSet<uint> recursionGuard, IPdfExecutionObserver? observer, PdfRenderingParameters renderingParameters)
    {
        InheritedResources = inheritedResources ?? throw new ArgumentNullException(nameof(inheritedResources));
        RecursionGuard = recursionGuard ?? throw new ArgumentNullException(nameof(recursionGuard));
        ExecutionObserver = observer;
        RenderingParameters = renderingParameters ?? throw new ArgumentNullException(nameof(renderingParameters));
        ClipBounds = clipBounds;

        PdfColorSpaceConverter deviceGray = PdfColorSpaceResolver.ResolveDeviceConverter(PdfColorSpaceType.DeviceGray);
        PdfColor initialGray = new(deviceGray.GetInitialComponents());
        FillPaint = new PdfPaint(PdfPaintStyle.Fill).WithSolidColor(deviceGray, initialGray);
        StrokePaint = new PdfPaint(PdfPaintStyle.Stroke).WithSolidColor(deviceGray, initialGray);
    }

    /// <summary>
    /// Initializes a new graphics state for a nested content stream that starts from the initial graphics state,
    /// sharing the recursion guard, execution observer and rendering parameters of <paramref name="sourceState"/>.
    /// </summary>
    /// <param name="inheritedResources">The resources nested content without its own resources resolves against.</param>
    /// <param name="clipBounds">Initial clip bounds.</param>
    /// <param name="sourceState">The state the nested content stream is drawn in.</param>
    internal PdfGraphicsState(PdfResourceNode inheritedResources, in PdfRectangle clipBounds, PdfGraphicsState sourceState)
        : this(inheritedResources, clipBounds, sourceState.RecursionGuard, sourceState.ExecutionObserver, sourceState.RenderingParameters)
    {
    }

    /// <summary>
    /// The resources a form XObject or Type 3 font without its own resources resolves against: those of the page the
    /// content is drawn on, or, inside a tiling pattern cell or the glyph of a Type 3 font with resources of its own,
    /// those of the pattern or font (ISO 32000-2 7.8.3).
    /// </summary>
    internal PdfResourceNode InheritedResources { get; }

    /// <summary>
    /// Recursion guard to prevent infinite loops.
    /// </summary>
    public HashSet<uint> RecursionGuard { get; }

    /// <summary>
    /// Observer to notify on PDF processing that some work has been done.
    /// </summary>
    public IPdfExecutionObserver? ExecutionObserver { get; }

    /// <summary>
    /// Parameters for PDF page rendering.
    /// </summary>
    public PdfRenderingParameters RenderingParameters { get; }

    /// <summary>
    /// Current stroking paint (solid color or pattern).
    /// </summary>
    public PdfPaint StrokePaint { get; set; }

    /// <summary>
    /// Current non-stroking (fill) paint (solid color or pattern).
    /// </summary>
    public PdfPaint FillPaint { get; set; }

    /// <summary>
    /// Active soft mask (SMask entry in ExtGState) or null when none.
    /// </summary>
    public PdfSoftMaskSource? SoftMask { get; set; }

    /// <summary>
    /// Mask rendering mode used internally while rendering soft mask content streams.
    /// </summary>
    public PdfMaskRenderMode MaskRenderMode { get; set; } = PdfMaskRenderMode.None;

    /// <summary>
    /// Knockout flag (TK). Default true.
    /// </summary>
    public bool Knockout { get; set; } = true;

    /// <summary>
    /// Text state parameters (Tf, Tc, Tw, Tz, TL, Ts, Tr).
    /// </summary>
    public PdfTextState TextState { get; set; } = PdfTextState.Initial;

    /// <summary>
    /// Current text matrix (Tm).
    /// </summary>
    public PdfMatrix TextMatrix { get; set; } = PdfMatrix.Identity;

    /// <summary>
    /// Current text line matrix (start of line position).
    /// </summary>
    public PdfMatrix TextLineMatrix { get; set; } = PdfMatrix.Identity;

    /// <summary>
    /// Current transformation matrix (CTM) from user space to device space.
    /// Stored to enable proper coordinate system transformations for patterns and other operations.
    /// </summary>
    public PdfMatrix CTM { get; set; } = PdfMatrix.Identity;

    /// <summary>
    /// Bounding box of the current clipping path, in the same space <see cref="CTM"/> maps to, starting
    /// at the clip bounds given on construction. A non-rectangular clip contributes the bounds of its path, so this is
    /// always a superset of the area the clip actually keeps.
    /// </summary>
    public PdfRectangle ClipBounds { get; set; }

    /// <summary>
    /// Narrows <see cref="ClipBounds"/> by <paramref name="bounds"/>, given in current user space.
    /// </summary>
    public void IntersectClipBounds(in PdfRectangle bounds)
        => ClipBounds = PdfRectangle.Intersect(ClipBounds, CTM.MapRect(bounds));

    /// <summary>
    /// Returns <see cref="ClipBounds"/> mapped back into current user space, which is the area content
    /// with no extent of its own - a shading that declared no bounding box, a glyph whose font reports
    /// none - can still reach.
    /// </summary>
    public PdfRectangle GetUserSpaceClipBounds() => CTM.Invert().MapRect(ClipBounds);

    /// <summary>
    /// Create a copy for stack push (q operator).
    /// </summary>
    public PdfGraphicsState Clone() => Copy(InheritedResources, RenderingParameters);

    /// <summary>
    /// Create a copy for the glyph description of a Type 3 character shown in this state. The glyph inherits the
    /// graphics state aside from the CTM, which starts in glyph space, and the clip bounds, which are given in it.
    /// </summary>
    /// <param name="glyphResources">The resources the glyph description resolves against, which nested content
    /// without its own resources resolves against too.</param>
    /// <param name="glyphClipBounds">The clip bounds the glyph description starts with, in glyph space.</param>
    /// <returns>The graphics state the glyph description starts in.</returns>
    internal PdfGraphicsState CloneForType3Glyph(PdfResourceNode glyphResources, in PdfRectangle glyphClipBounds)
    {
        PdfGraphicsState glyphState = Copy(glyphResources, RenderingParameters.ForType3Rendering());

        // The CTM is the one parameter a glyph description does not inherit (ISO 32000-2 9.6.4): it starts at the
        // identity in glyph space, and the glyph's group carries the font matrix and the text rendering matrix that
        // place glyph space, so one recording serves every placement of the character.
        glyphState.CTM = PdfMatrix.Identity;
        glyphState.ClipBounds = glyphClipBounds;

        return glyphState;
    }

    /// <summary>
    /// Overwrites this state with the values of <paramref name="source"/> that q saves.
    /// </summary>
    /// <param name="source">The state to copy from.</param>
    internal void CopyFrom(PdfGraphicsState source)
    {
        StrokePaint = source.StrokePaint;
        FillPaint = source.FillPaint;
        SoftMask = source.SoftMask;
        Knockout = source.Knockout;
        TextState = source.TextState;
        TextMatrix = source.TextMatrix;
        TextLineMatrix = source.TextLineMatrix;
        CTM = source.CTM;
        ClipBounds = source.ClipBounds;
    }

    private PdfGraphicsState Copy(PdfResourceNode inheritedResources, PdfRenderingParameters renderingParameters)
    {
        PdfGraphicsState copy = new(inheritedResources, ClipBounds, RecursionGuard, ExecutionObserver, renderingParameters);
        copy.CopyFrom(this);

        return copy;
    }
}
