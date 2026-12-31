using PdfPixel.Files;
using PdfPixel.Parsing;
using PdfPixel.Rendering;
using PdfPixel.Annotations.Parsing;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Color;
using PdfPixel.Color.Paint;
using System;
using System.Collections.Generic;
using PdfPixel.Geometry;
using PdfPixel.Commands;
using PdfPixel.Forms.Rendering;
using PdfPixel.Objects;
using PdfPixel.OptionalContent;
using PdfPixel.Tagging;
using PdfPixel.Transparency;

namespace PdfPixel.Annotations;

/// <summary>
/// Base class for all PDF annotations containing common fields and properties.
/// </summary>
public abstract class PdfAnnotation : IPdfAssociatedFilesHost
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfAnnotation"/> class.
    /// </summary>
    /// <param name="annotationObject">The PDF object representing this annotation.</param>
    /// <param name="subtype">The annotation subtype.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="annotationObject"/> is null.</exception>
    private protected PdfAnnotation(PdfObject annotationObject, PdfAnnotationSubType subtype)
    {
        if (annotationObject == null)
        {
            throw new ArgumentNullException(nameof(annotationObject));
        }

        Reference = annotationObject.Reference;
        Document = annotationObject.Document;
        Subtype = subtype;

        Rectangle = annotationObject.Dictionary.GetArray(PdfTokens.RectKey).GetRectangle() ?? PdfRectangle.Empty;
        Contents = annotationObject.Dictionary.GetString(PdfTokens.ContentsKey);
        Name = annotationObject.Dictionary.GetString(PdfTokens.AnnotationNameKey);
        ModificationDate = PdfDateParser.ParsePdfDate(annotationObject.Dictionary.GetString(PdfTokens.ModificationDateKey));

        Flags = (PdfAnnotationFlags)annotationObject.Dictionary.GetIntegerOrDefault(PdfTokens.FKey);
        IsHidden = (Flags & PdfAnnotationFlags.Hidden) != 0;
        AppearanceState = annotationObject.Dictionary.GetString(PdfTokens.AppearanceStateKey);
        Appearance = PdfAppearanceDictionary.FromDictionary(annotationObject.Dictionary.GetDictionary(PdfTokens.AppearanceKey));

        PdfDictionary? borderStyleDict = annotationObject.Dictionary.GetDictionary(PdfTokens.BorderStyleKey);
        PdfArray? borderArray = annotationObject.Dictionary.GetArray(PdfTokens.BorderKey);
        BorderStyle = PdfAnnotationBorderParser.ParseBorderStyle(borderStyleDict, borderArray);
        StrokeStyle = PdfAppearanceRenderer.GetStrokeStyle(BorderStyle);

        Color = PdfColor.FromArray(annotationObject.Dictionary.GetArray(PdfTokens.ColorKey));
        InteriorColor = PdfColor.FromArray(annotationObject.Dictionary.GetArray(PdfTokens.InteriorColorKey));
        Opacity = annotationObject.Dictionary.GetFloat(PdfTokens.StrokeAlphaKey) ?? 1.0f;
        FillOpacity = annotationObject.Dictionary.GetFloat(PdfTokens.FillAlphaKey);
        PageReference = annotationObject.Dictionary.GetReference(PdfTokens.PageKey);
        StructuralParent = annotationObject.Dictionary.GetInteger(PdfTokens.StructParentKey);
        AssociatedFiles = PdfFileSpecification.GetFileSpecifications(annotationObject.Dictionary.GetArray(PdfTokens.AssociatedFilesKey));
        OptionalContent = PdfOptionalContentMembership.FromDictionary(annotationObject.Dictionary);

        PdfString? blendModeName = annotationObject.Dictionary.GetName(PdfTokens.BlendModeKey);
        if (blendModeName != null)
        {
            PdfBlendMode blendMode = blendModeName.Value.AsEnum<PdfBlendMode>();
            BlendMode = (blendMode == PdfBlendMode.Unknown) ? PdfBlendMode.Normal : blendMode;
        }
    }

    /// <summary>
    /// Gets the reference of the PDF object that represents this annotation, or <see langword="null"/> when it is a direct object.
    /// </summary>
    public PdfReference? Reference { get; }

    /// <summary>
    /// Gets the document the annotation belongs to.
    /// </summary>
    internal IPdfDocumentInternal Document { get; }

    /// <summary>
    /// Gets the annotation subtype (e.g., Text, Link, Widget, etc.).
    /// </summary>
    public PdfAnnotationSubType Subtype { get; }

    /// <summary>
    /// Gets the rectangle defining the annotation's location on the page.
    /// </summary>
    public PdfRectangle Rectangle { get; }

    /// <summary>
    /// Gets the bounds of everything the fallback rendering draws, borders and line endings included. By default
    /// <see cref="Rectangle"/>, for annotations drawn inside it.
    /// </summary>
    public virtual PdfRectangle ContentBounds => Rectangle;

    /// <summary>
    /// Starting point of actual content.
    /// </summary>
    public virtual PdfPoint ContentStart => new(Rectangle.Left, Rectangle.Bottom);

    /// <summary>
    /// Gets the visual states the annotation has its own look in. It looks as in
    /// <see cref="PdfAnnotationVisualStateKind.Normal"/> in every other.
    /// </summary>
    public PdfAnnotationVisualStateKind SupportedStates => ContentStates | EffectStates;

    /// <summary>
    /// Gets the visual states the content differs in, <see cref="PdfAnnotationVisualStateKind.Normal"/> always among
    /// them. By default those of the appearance streams, or <see cref="FallbackStates"/> when there is none to draw.
    /// </summary>
    protected virtual PdfAnnotationVisualStateKind ContentStates
    {
        get
        {
            PdfAnnotationVisualStateKind states = Appearance?.GetSupportedStates(AppearanceState) ?? PdfAnnotationVisualStateKind.None;

            if (states == PdfAnnotationVisualStateKind.None)
            {
                states = FallbackStates;
            }

            return states | PdfAnnotationVisualStateKind.Normal;
        }
    }

    /// <summary>
    /// Gets the visual states the fallback content differs in. By default only
    /// <see cref="PdfAnnotationVisualStateKind.Normal"/>.
    /// </summary>
    protected virtual PdfAnnotationVisualStateKind FallbackStates => PdfAnnotationVisualStateKind.Normal;

    /// <summary>
    /// Gets the visual states <see cref="RenderEffect"/> draws something in. By default none.
    /// </summary>
    protected virtual PdfAnnotationVisualStateKind EffectStates => PdfAnnotationVisualStateKind.None;

    /// <summary>
    /// Gets the annotation's contents, which is typically the text displayed
    /// for the annotation or associated with it.
    /// </summary>
    public virtual PdfString? Contents { get; }

    /// <summary>
    /// Gets the annotation's name, a text string uniquely identifying it among
    /// all the annotations on its page.
    /// </summary>
    public PdfString? Name { get; }

    /// <summary>
    /// Gets the modification date of the annotation, or null when absent or unparsable.
    /// </summary>
    public DateTime? ModificationDate { get; }

    /// <summary>
    /// Gets the annotation flags that specify various characteristics of the annotation.
    /// </summary>
    public PdfAnnotationFlags Flags { get; }

    /// <summary>
    /// Gets or sets whether the annotation is hidden; initially whether <see cref="Flags"/> has
    /// <see cref="PdfAnnotationFlags.Hidden"/>.
    /// </summary>
    public bool IsHidden { get; set; }

    /// <summary>
    /// Gets the appearance dictionary that specifies how the annotation is presented visually on the page,
    /// or null when the annotation carries no appearance stream for any visual state.
    /// </summary>
    public PdfAppearanceDictionary? Appearance { get; }

    /// <summary>
    /// Gets the name of the appearance state (/AS), which chooses among the named forms of <see cref="Appearance"/>, or
    /// null when absent.
    /// </summary>
    public virtual PdfString? AppearanceState { get; }

    /// <summary>
    /// Gets the border style of the annotation, or null when absent.
    /// </summary>
    public PdfAnnotationBorderStyle? BorderStyle { get; }

    /// <summary>
    /// Gets the stroke style the lines of the annotation are drawn with: the one of <see cref="BorderStyle"/>, or solid
    /// of width 1 when it is absent.
    /// </summary>
    public virtual PdfStrokeStyle StrokeStyle { get; }

    /// <summary>
    /// Gets the annotation's color (/C), or <see langword="null"/> when absent.
    /// </summary>
    public PdfColor? Color { get; }

    /// <summary>
    /// Gets the annotation's interior color (/IC), or <see langword="null"/> when absent.
    /// </summary>
    public PdfColor? InteriorColor { get; }

    /// <summary>
    /// Gets the constant opacity of the annotation (CA entry), 1.0 when absent.
    /// </summary>
    public float Opacity { get; }

    // TODO: [LOW] use it when drawing without an appearance stream, Opacity applies to everything so far.
    /// <summary>
    /// Gets the opacity of everything the annotation fills rather than strokes, such as its background (ca entry,
    /// PDF 2.0), or null when absent: <see cref="Opacity"/> then applies to fills too. Not used for an annotation with an
    /// appearance stream, which sets its own (ISO 32000-2, 12.5.2, Table 166).
    /// </summary>
    public float? FillOpacity { get; }

    /// <summary>
    /// Gets the reference of the page this annotation appears on, or null when absent.
    /// </summary>
    public PdfReference? PageReference { get; }

    /// <summary>
    /// Gets the structural parent key that indicates this annotation's structural parent
    /// in the document's structure tree.
    /// </summary>
    public int? StructuralParent { get; }

    /// <inheritdoc />
    public IReadOnlyList<PdfFileSpecification>? AssociatedFiles { get; }

    /// <summary>
    /// Gets the optional content membership controlling the visibility of the annotation (OC entry),
    /// or null when absent.
    /// </summary>
    public PdfOptionalContentMembership? OptionalContent { get; }

    /// <summary>
    /// Gets the blend mode the annotation is painted onto the page with (BM entry), or null when absent. Not used for
    /// an annotation with an appearance stream, which sets its own.
    /// </summary>
    public PdfBlendMode? BlendMode { get; }

    /// <summary>
    /// Gets the hover area of the annotation as a path, by default <see cref="Rectangle"/> grown by
    /// <paramref name="tolerance"/>.
    /// </summary>
    /// <param name="tolerance">Distance the hover area reaches beyond what is drawn.</param>
    internal virtual PdfPath GetHoverPath(float tolerance)
        => PdfAnnotationGeometry.CreateRectanglePath(Rectangle.Inflate(tolerance), borderStyle: null);

    /// <summary>
    /// Renders this annotation via the command processor.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="page">The PDF page containing this annotation.</param>
    /// <param name="visualStateKind">The visual state to render (Normal, Rollover, Down).</param>
    /// <param name="renderer">The renderer context for rendering appearance streams.</param>
    /// <param name="renderingParameters">Parameters for PDF page rendering.</param>
    /// <param name="observer">Observer for long-running operations.</param>
    internal virtual void Render(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfStructureTree? structureTree = null;
        if (renderingParameters.ExtractContent)
        {
            structureTree = page.Document.StructureTree;
        }

        PdfAnnotationScope? annotationScope = PdfAnnotationScope.FromAnnotation(this, structureTree);

        if (annotationScope != null)
        {
            processor.Process(new BeginScopeCommand(annotationScope));
        }

        RenderContent(processor, page, visualStateKind, renderer, renderingParameters, observer);

        if (annotationScope != null)
        {
            processor.Process(new EndScopeCommand());
        }
    }

    /// <summary>
    /// Renders the fallback content for this annotation when no appearance stream is available.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="page">The PDF page containing this annotation.</param>
    /// <param name="visualStateKind">The visual state to render (Normal, Rollover, Down).</param>
    /// <param name="renderer">The renderer context.</param>
    /// <param name="renderingParameters">Parameters for PDF page rendering.</param>
    /// <param name="observer">Observer for long-running operations.</param>
    internal abstract void RenderFallback(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer);

    /// <summary>
    /// Renders the effect of <paramref name="visualStateKind"/>, one of <see cref="EffectStates"/>, over the content of
    /// the annotation when it has none of its own for that state. By default nothing.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="visualStateKind">The visual state to render the effect of.</param>
    internal virtual void RenderEffect(IPdfCommandProcessor processor, PdfAnnotationVisualStateKind visualStateKind)
    {
    }

    /// <summary>
    /// Creates the paint the fallback content is composited onto the page with as a group, or null to draw it
    /// directly. By default it carries <see cref="Opacity"/> and <see cref="BlendMode"/>.
    /// </summary>
    protected virtual PdfPaint? CreateGroupPaint()
        => PdfAnnotationPaintFactory.CreateGroupPaint(Opacity, BlendMode ?? PdfBlendMode.Normal);

    /// <summary>
    /// Returns the annotation rectangle after applying RD (RectDifferences) insets, or the original
    /// rectangle unchanged when <paramref name="differences"/> is null.
    /// </summary>
    protected static PdfRectangle ApplyRectDifferences(in PdfRectangle rect, PdfRectangle? differences)
    {
        if (differences == null)
        {
            return rect;
        }

        return new PdfRectangle(
            rect.Left + differences.Value.Left,
            rect.Top + differences.Value.Bottom,
            rect.Right - differences.Value.Right,
            rect.Bottom - differences.Value.Top);
    }

    /// <summary>
    /// Returns a string representation of this annotation.
    /// </summary>
    /// <returns>A string containing the annotation subtype and basic information.</returns>
    public override string ToString()
    {
        if (Contents != null)
        {
            return $"{Subtype} Annotation: {Contents}";
        }

        if (Name != null)
        {
            return $"{Subtype} Annotation: {Name}";
        }

        return $"{Subtype} Annotation";
    }

    private void RenderContent(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        bool hasOwnContent = (ContentStates & visualStateKind) != 0;
        PdfAnnotationVisualStateKind contentState = hasOwnContent ? visualStateKind : PdfAnnotationVisualStateKind.Normal;

        processor.Process(SaveStateCommand.Instance);

        DrawContent(processor, page, contentState, renderer, renderingParameters, observer);

        if (!hasOwnContent && (EffectStates & visualStateKind) != 0)
        {
            RenderEffect(processor, visualStateKind);
        }

        processor.Process(RestoreStateCommand.Instance);
    }

    /// <summary>
    /// Draws the content in one of <see cref="ContentStates"/>, without its effect. By default the appearance stream, or
    /// the fallback when there is none to draw.
    /// </summary>
    private protected virtual void DrawContent(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        var appearanceRendered = false;

        if (Appearance != null && Appearance.GetSupportedStates(AppearanceState) != PdfAnnotationVisualStateKind.None)
        {
            processor.ClipRectangle(Rectangle);

            appearanceRendered = PdfAnnotationAppearanceRenderer.RenderAppearanceStream(
                processor,
                this,
                page,
                visualStateKind,
                renderer,
                renderingParameters,
                observer);
        }

        if (!appearanceRendered)
        {
            DrawFallbackContent(processor, page, visualStateKind, renderer, renderingParameters, observer);
        }
    }

    /// <summary>
    /// Draws the fallback, composited as a group when <see cref="CreateGroupPaint"/> returns a paint.
    /// </summary>
    private protected void DrawFallbackContent(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfPaint? groupPaint = CreateGroupPaint();

        if (groupPaint != null)
        {
            PdfCommandRecorder recorder = new();
            RenderFallback(recorder, page, visualStateKind, renderer, renderingParameters, observer);
            PdfAnnotationGraphics.DrawGroup(processor, ContentBounds, recorder, groupPaint);
        }
        else
        {
            RenderFallback(processor, page, visualStateKind, renderer, renderingParameters, observer);
        }
    }

    /// <summary>
    /// The annotation at <paramref name="index"/> of <paramref name="array"/>, or <see langword="null"/> when absent.
    /// </summary>
    internal static PdfAnnotation? GetAnnotation(PdfArray array, int index)
        => array.Document.ObjectCache.GetOrCreate(array, index, CreateAnnotation);

    /// <summary>
    /// The annotation at <paramref name="reference"/> of <paramref name="document"/>, or <see langword="null"/> when absent.
    /// </summary>
    internal static PdfAnnotation? GetAnnotation(IPdfDocumentInternal document, in PdfReference reference)
        => document.ObjectCache.GetOrCreate(reference, CreateAnnotation);

    /// <summary>
    /// Creates an annotation instance from a PDF object.
    /// </summary>
    /// <param name="annotationObject">The PDF object representing an annotation.</param>
    /// <returns>A concrete annotation instance, or null if the object is not a valid annotation.</returns>
    internal static PdfAnnotation? CreateAnnotation(PdfObject annotationObject)
    {
        if (annotationObject == null)
        {
            return null;
        }

        PdfAnnotationSubType subtype = annotationObject.Dictionary.GetNameOrDefault(PdfTokens.SubtypeKey).AsEnum<PdfAnnotationSubType>();

        return subtype switch
        {
            PdfAnnotationSubType.Text => new PdfTextAnnotation(annotationObject),
            PdfAnnotationSubType.Link => new PdfLinkAnnotation(annotationObject),
            PdfAnnotationSubType.FreeText => new PdfFreeTextAnnotation(annotationObject),
            PdfAnnotationSubType.Line => new PdfLineAnnotation(annotationObject),
            PdfAnnotationSubType.Square => new PdfSquareAnnotation(annotationObject),
            PdfAnnotationSubType.Circle => new PdfCircleAnnotation(annotationObject),
            PdfAnnotationSubType.Polygon => new PdfPolygonAnnotation(annotationObject),
            PdfAnnotationSubType.PolyLine => new PdfPolyLineAnnotation(annotationObject),
            PdfAnnotationSubType.Highlight => new PdfHighlightAnnotation(annotationObject),
            PdfAnnotationSubType.Underline => new PdfUnderlineAnnotation(annotationObject),
            PdfAnnotationSubType.Squiggly => new PdfSquigglyAnnotation(annotationObject),
            PdfAnnotationSubType.StrikeOut => new PdfStrikeOutAnnotation(annotationObject),
            PdfAnnotationSubType.Stamp => new PdfStampAnnotation(annotationObject),
            PdfAnnotationSubType.Caret => new PdfCaretAnnotation(annotationObject),
            PdfAnnotationSubType.Ink => new PdfInkAnnotation(annotationObject),
            PdfAnnotationSubType.Popup => new PdfPopupAnnotation(annotationObject),
            PdfAnnotationSubType.FileAttachment => new PdfFileAttachmentAnnotation(annotationObject),
            PdfAnnotationSubType.Redact => new PdfRedactAnnotation(annotationObject),
            PdfAnnotationSubType.Widget => new PdfWidgetAnnotation(annotationObject), // TODO: [LOW] Widget is not fully implemented yet
            _ => new PdfGenericAnnotation(annotationObject, subtype)
        };
    }
}
