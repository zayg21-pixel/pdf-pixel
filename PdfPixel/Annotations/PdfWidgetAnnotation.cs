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
public class PdfWidgetAnnotation : PdfAnnotation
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
    /// Gets the highlighting mode (/H).
    /// </summary>
    public PdfWidgetHighlightMode HighlightMode { get; }

    // TODO: draw the invert and outline highlighting modes, and push without a down appearance.
    /// <summary>
    /// Gets the visual states the widget is drawn differently in. The down appearance counts only in the
    /// <see cref="PdfWidgetHighlightMode.Push"/> and <see cref="PdfWidgetHighlightMode.Toggle"/> highlighting modes.
    /// </summary>
    public override PdfAnnotationVisualStateKind SupportedStates
    {
        get
        {
            PdfAnnotationVisualStateKind states = base.SupportedStates;

            if (states == PdfAnnotationVisualStateKind.None && Field != null)
            {
                states = Field.GetFallbackStates(this);
            }

            if (HighlightMode == PdfWidgetHighlightMode.Push || HighlightMode == PdfWidgetHighlightMode.Toggle)
            {
                return states;
            }
            else
            {
                return states & ~PdfAnnotationVisualStateKind.Down;
            }
        }
    }

    /// <summary>
    /// Gets the appearance characteristics, or <see langword="null"/> when absent.
    /// </summary>
    public PdfAppearanceCharacteristics? AppearanceCharacteristics { get; }

    /// <summary>
    /// Gets the action to be performed when the widget is activated.
    /// </summary>
    public PdfAction? Action { get; }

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
            PdfAppearanceRenderer.DrawFieldBox(processor, Rectangle, BorderStyle, AppearanceCharacteristics);
        }
    }
}
