using PdfPixel.Actions;
using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Rendering;

namespace PdfPixel.Annotations;

/// <summary>
/// Represents a PDF widget annotation (form field visual representation).
/// </summary>
public class PdfWidgetAnnotation : PdfAnnotation, IPdfActivationActionHost
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfWidgetAnnotation"/> class.
    /// </summary>
    /// <param name="annotationObject">The PDF object representing this widget annotation.</param>
    internal PdfWidgetAnnotation(PdfObject annotationObject)
        : base(annotationObject, PdfAnnotationSubType.Widget)
    {
        PdfDictionary dictionary = annotationObject.Dictionary;

        HighlightMode = dictionary.GetNameOrDefault(PdfTokens.HighlightModeKey).AsEnum<PdfWidgetHighlightMode>();
        AppearanceCharacteristics = PdfAppearanceCharacteristics.FromDictionary(dictionary.GetDictionary(PdfTokens.AppearanceCharacteristicsKey));
        Action = PdfAction.GetAction(dictionary, PdfTokens.AKey);
        Field = PdfFormField.GetWidgetField(dictionary, annotationObject.Reference);
    }

    /// <summary>
    /// Gets the field the widget shows, or <see langword="null"/> when it belongs to none.
    /// </summary>
    public PdfTerminalFormField? Field { get; }

    /// <summary>
    /// Gets the name of the appearance state (/AS), the one the value of the field selects when it is absent.
    /// </summary>
    public override PdfString? AppearanceState => base.AppearanceState ?? Field?.GetAppearanceState(this);

    /// <summary>
    /// Gets the highlighting mode (/H).
    /// </summary>
    public PdfWidgetHighlightMode HighlightMode { get; }

    // TODO: draw the invert and outline highlighting modes, and push without a down appearance.
    /// <summary>
    /// Gets the visual states the content differs in, <see cref="PdfAnnotationVisualStateKind.Down"/> only with
    /// <see cref="PdfWidgetHighlightMode.Push"/> and <see cref="PdfWidgetHighlightMode.Toggle"/>: every other
    /// highlighting mode overrides the down appearance.
    /// </summary>
    protected override PdfAnnotationVisualStateKind ContentStates
    {
        get
        {
            PdfAnnotationVisualStateKind states;

            if (NeedsFallback())
            {
                states = FallbackStates | PdfAnnotationVisualStateKind.Normal;
            }
            else
            {
                states = base.ContentStates;
            }

            if (HighlightMode != PdfWidgetHighlightMode.Push && HighlightMode != PdfWidgetHighlightMode.Toggle)
            {
                states &= ~PdfAnnotationVisualStateKind.Down;
            }

            return states;
        }
    }

    /// <inheritdoc />
    protected override PdfAnnotationVisualStateKind FallbackStates => Field?.GetFallbackStates(this) ?? PdfAnnotationVisualStateKind.Normal;

    /// <summary>
    /// Gets the appearance characteristics, or <see langword="null"/> when absent.
    /// </summary>
    public PdfAppearanceCharacteristics? AppearanceCharacteristics { get; }

    /// <inheritdoc />
    public PdfAction? Action { get; }

    /// <summary>
    /// Draws the appearance stream, or the fallback when there is none to draw or the field needs its appearances
    /// constructed.
    /// </summary>
    private protected override void DrawContent(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        if (NeedsFallback())
        {
            DrawFallbackContent(processor, page, visualStateKind, renderer, renderingParameters, observer);
        }
        else
        {
            base.DrawContent(processor, page, visualStateKind, renderer, renderingParameters, observer);
        }
    }

    /// <inheritdoc />
    internal override void RenderFallback(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        if (Field != null)
        {
            Field.RenderFallback(processor, page, this, visualStateKind, renderer, renderingParameters, observer);
        }
        else
        {
            new PdfFieldBox(this).Draw(processor);
        }
    }

    private bool NeedsFallback() => Field?.NeedsAppearance ?? false;
}
