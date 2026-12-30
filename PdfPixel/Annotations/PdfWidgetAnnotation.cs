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

        HighlightMode = dictionary.GetName(PdfTokens.HighlightModeKey);
        AppearanceCharacteristics = PdfAppearanceCharacteristics.FromDictionary(dictionary.GetDictionary(PdfTokens.AppearanceCharacteristicsKey));
        Action = PdfAction.GetAction(dictionary, PdfTokens.AKey);
        Field = PdfFormField.GetWidgetField(dictionary, annotationObject.Reference);
    }

    /// <summary>
    /// Gets the field the widget shows, or <see langword="null"/> when it belongs to none.
    /// </summary>
    public PdfTerminalFormField? Field { get; }

    /// <summary>
    /// Gets the highlighting mode.
    /// </summary>
    public PdfString? HighlightMode { get; }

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
            Field.RenderFallback(processor, page, this, renderer, renderingParameters, observer);
        }
        else
        {
            PdfAppearanceRenderer.DrawFieldBox(processor, Rectangle, BorderStyle, AppearanceCharacteristics);
        }
    }
}
