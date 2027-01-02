using PdfPixel.Actions;
using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Forms.Rendering;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Rendering;
using PdfPixel.Text.Layout;
using System.Collections.Generic;

namespace PdfPixel.Forms;

/// <summary>
/// A field the user fills in or presses, shown on the pages by its widgets.
/// </summary>
public abstract class PdfTerminalFormField : PdfFormField
{
    private readonly IPdfDocumentInternal _document;
    private readonly List<PdfReference> _widgetReferences;
    private List<PdfWidgetAnnotation>? _widgets;

    private protected PdfTerminalFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes)
    {
        _document = dictionary.Document;
        _widgetReferences = ReadWidgetReferences(reference, dictionary);
        AlternateName = dictionary.GetString(PdfTokens.AlternateFieldNameKey);
        MappingName = dictionary.GetString(PdfTokens.MappingFieldNameKey);
        AdditionalActions = PdfFormFieldAdditionalActions.FromField(dictionary);
    }

    /// <summary>
    /// Gets the name shown to the user in place of the field name (/TU), or <see langword="null"/> when absent.
    /// </summary>
    public PdfString? AlternateName { get; }

    /// <summary>
    /// Gets the name the field is exported under (/TM), or <see langword="null"/> when absent.
    /// </summary>
    public PdfString? MappingName { get; }

    /// <summary>
    /// Gets the additional actions (/AA), or <see langword="null"/> when absent.
    /// </summary>
    public PdfFormFieldAdditionalActions? AdditionalActions { get; }

    /// <summary>
    /// Gets whether the value was changed and the change not discarded.
    /// </summary>
    public bool IsEdited { get; private protected set; }

    /// <summary>
    /// Gets the field flags (/Ff).
    /// </summary>
    public PdfFormFieldFlags Flags => Attributes.Flags;

    /// <summary>
    /// Gets the default appearance string (/DA), or <see langword="null"/> when absent.
    /// </summary>
    public PdfString? DefaultAppearance => Attributes.DefaultAppearance;

    /// <summary>
    /// Gets the justification of the field's text (/Q).
    /// </summary>
    public PdfTextAlignment TextAlignment => Attributes.TextAlignment;

    /// <summary>
    /// Whether the widgets are drawn from the field in place of their appearance streams. By default when the
    /// interactive form asks for it (/NeedAppearances).
    /// </summary>
    internal virtual bool NeedsAppearance => _document.InteractiveForm?.NeedAppearances ?? false;

    /// <summary>
    /// Whether the widgets react to being pressed. By default not: a press only starts editing the field.
    /// </summary>
    internal virtual bool HasPressedEffect => false;

    /// <summary>
    /// Returns the widgets that show the field, in order.
    /// </summary>
    public IReadOnlyList<PdfWidgetAnnotation> GetWidgets()
    {
        if (_widgets == null)
        {
            List<PdfWidgetAnnotation> widgets = new(_widgetReferences.Count);

            foreach (PdfReference reference in _widgetReferences)
            {
                if (PdfAnnotation.GetAnnotation(_document, reference) is PdfWidgetAnnotation widget && widget.Field == this)
                {
                    widgets.Add(widget);
                }
            }

            _widgets = widgets;
        }

        return _widgets;
    }

    /// <summary>
    /// Returns the field to the value it has in the file.
    /// </summary>
    public virtual void DiscardEdit() => IsEdited = false;

    /// <summary>
    /// Changes the value of the field to its default one (/DV), or to none when it has no default. Does nothing for a
    /// field without a value to edit.
    /// </summary>
    public virtual void ResetToDefault()
    {
    }

    /// <summary>
    /// Returns the name of the appearance state <paramref name="widget"/> is in by the value of the field, or
    /// <see langword="null"/> when the value selects none.
    /// </summary>
    internal virtual PdfString? GetAppearanceState(PdfWidgetAnnotation widget) => null;

    /// <summary>
    /// Returns the visual states <paramref name="widget"/> is drawn differently in when it has no appearance stream.
    /// </summary>
    internal virtual PdfAnnotationVisualStateKind GetFallbackStates(PdfWidgetAnnotation widget) => PdfAnnotationVisualStateKind.Normal;

    /// <summary>
    /// Creates the box of <paramref name="widget"/>, whose border is the edge of the widget when it has no appearance
    /// stream.
    /// </summary>
    internal virtual PdfFieldBox CreateBox(PdfWidgetAnnotation widget) => new(widget);

    /// <summary>
    /// Draws <paramref name="widget"/> when it has no appearance stream to draw.
    /// </summary>
    internal virtual void RenderFallback(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfWidgetAnnotation widget,
        PdfAnnotationVisualStateKind visualState,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        CreateBox(widget).Draw(processor, PdfAnnotationVisualStateKind.Normal);
    }

    private static List<PdfReference> ReadWidgetReferences(in PdfReference reference, PdfDictionary dictionary)
    {
        PdfArray? kids = dictionary.GetArray(PdfTokens.KidsKey);
        if (kids == null || kids.Count == 0)
        {
            return new List<PdfReference> { reference };
        }

        List<PdfReference> references = new(kids.Count);
        for (int index = 0; index < kids.Count; index++)
        {
            PdfReference? kidReference = kids.GetReference(index);
            if (kidReference != null)
            {
                references.Add(kidReference.Value);
            }
        }

        return references;
    }
}
