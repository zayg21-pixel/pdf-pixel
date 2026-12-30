using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Forms.Rendering;
using PdfPixel.Objects;
using PdfPixel.Rendering;

namespace PdfPixel.Forms;

/// <summary>
/// A push button, which has no value.
/// </summary>
public sealed class PdfPushButtonFormField : PdfTerminalFormField
{
    internal PdfPushButtonFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes)
    {
    }

    /// <inheritdoc />
    internal override PdfAnnotationVisualStateKind GetFallbackStates(PdfWidgetAnnotation widget)
    {
        PdfAppearanceCharacteristics? characteristics = widget.AppearanceCharacteristics;
        var states = PdfAnnotationVisualStateKind.Normal;

        if (characteristics?.RolloverCaption != null || characteristics?.RolloverIcon != null)
        {
            states |= PdfAnnotationVisualStateKind.Rollover;
        }

        if (characteristics?.DownCaption != null || characteristics?.DownIcon != null)
        {
            states |= PdfAnnotationVisualStateKind.Down;
        }

        return states;
    }

    /// <inheritdoc />
    internal override void RenderFallback(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfWidgetAnnotation widget,
        PdfAnnotationVisualStateKind visualState,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfPushButtonRenderer.Render(processor, page, widget, DefaultAppearance, visualState, renderer, renderingParameters, observer);
    }
}
