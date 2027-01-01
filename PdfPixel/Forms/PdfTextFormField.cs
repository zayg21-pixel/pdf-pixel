using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Forms.Rendering;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Rendering;

namespace PdfPixel.Forms;

/// <summary>
/// A text field. Its value is the text, or <see langword="null"/> when absent.
/// </summary>
public sealed class PdfTextFormField : PdfValueFormField<PdfString?>
{
    internal PdfTextFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes, ReadText(attributes.Value), ReadText(attributes.DefaultValue))
    {
    }

    /// <summary>
    /// Gets the maximum length of the text in characters (/MaxLen), or <see langword="null"/> when unlimited.
    /// </summary>
    public int? MaximumLength => Attributes.MaximumLength;

    /// <summary>
    /// Gets the number of equal cells the characters are laid out in, one in each, or <see langword="null"/> when the
    /// field is not divided into cells.
    /// </summary>
    public int? CellCount
    {
        get
        {
            bool hasCells = (Flags & PdfFormFieldFlags.Comb) != 0
                && (Flags & (PdfFormFieldFlags.Multiline | PdfFormFieldFlags.Password | PdfFormFieldFlags.FileSelect)) == 0
                && MaximumLength > 0;

            return hasCells ? MaximumLength : null;
        }
    }

    /// <summary>
    /// Whether the widgets are drawn from the field; an edited one always is, as the appearance streams show the original
    /// value.
    /// </summary>
    internal override bool NeedsAppearance => IsEdited || base.NeedsAppearance;

    /// <summary>
    /// Changes the text. It is taken as it is, also when it is longer than <see cref="MaximumLength"/>.
    /// </summary>
    /// <param name="text">The new text, or <see langword="null"/> for none.</param>
    public void SetText(PdfString? text)
    {
        if (text != Value)
        {
            EditValue(text);
        }
    }

    /// <inheritdoc />
    public override void ResetToDefault() => SetText(DefaultValue);

    // TODO: draw the rich text value (/RV) of fields with the RichText flag.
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
        PdfTextFieldRenderer.Render(processor, page, widget, this, renderer, renderingParameters, observer);
    }

    private static PdfString? ReadText(PdfObject? valueObject)
    {
        if (valueObject?.HasStream == true)
        {
            using PdfMemoryBlock textBlock = valueObject.Stream.DecodeAsMemory((int)PdfMemoryCategory.Resources);
            return new PdfString(textBlock.Span.ToArray());
        }

        return valueObject?.Value.AsString();
    }
}
