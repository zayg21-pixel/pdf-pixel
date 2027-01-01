using PdfPixel.Annotations;
using PdfPixel.Forms;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.PdfPanel;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Rendering;
using System.Text;

namespace PdfPixel.PanelDiagnostics.Scripting;

/// <summary>
/// Finds and describes the form fields on the visible pages of a panel context.
/// </summary>
internal static class PanelFormWidgets
{
    /// <summary>
    /// Returns the center, in panel pixels, of a widget on the visible pages of <paramref name="context"/>, or
    /// <see langword="null"/> when they have no such widget or its annotations are not loaded.
    /// </summary>
    /// <param name="context">The panel context.</param>
    /// <param name="fieldName">The full name of the widget's field.</param>
    /// <param name="widgetNumber">The number of the widget among those of the field on the visible pages, from 1.</param>
    public static PdfPoint? FindCenter(PdfPanelContext context, string fieldName, int widgetNumber)
    {
        if (context.Frame == null)
        {
            return null;
        }

        int foundCount = 0;

        foreach (PdfPanelFramePage framePage in context.Frame.Pages)
        {
            foreach (PdfWidgetAnnotation widget in GetWidgets(framePage.Page, fieldName))
            {
                foundCount++;

                if (foundCount == widgetNumber)
                {
                    PdfRectangle bounds = framePage.Page.PdfToPageMatrix.PostConcat(framePage.ContentToPanel).MapRect(widget.Rectangle);

                    return new PdfPoint((bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the focused field of <paramref name="context"/> and the values of the edited fields on its visible pages,
    /// empty when there are none.
    /// </summary>
    public static string Describe(PdfPanelContext context)
    {
        StringBuilder description = new();

        if (context.Forms.FocusedWidget?.PageAnnotation.Content is PdfWidgetAnnotation { Field: not null } focusedWidget)
        {
            string? fieldName = focusedWidget.Field.GetFullName();
            IEnumerable<PdfWidgetAnnotation> visibleWidgets = (context.Frame?.Pages ?? []).SelectMany(framePage => GetWidgets(framePage.Page, fieldName));
            int widgetNumber = visibleWidgets.ToList().IndexOf(focusedWidget) + 1;

            description.Append($" | focused {fieldName}, widget {widgetNumber}");
        }

        if (context.Frame == null)
        {
            return description.ToString();
        }

        HashSet<PdfTerminalFormField> describedFields = [];

        foreach (PdfPanelFramePage framePage in context.Frame.Pages)
        {
            foreach (PdfWidgetAnnotation widget in GetWidgets(framePage.Page))
            {
                if (widget.Field?.IsEdited == true && describedFields.Add(widget.Field))
                {
                    description.Append($" | edited {widget.Field.GetFullName()}: {DescribeValue(widget.Field, framePage.Page)}");
                }
            }
        }

        return description.ToString();
    }

    private static string DescribeValue(PdfTerminalFormField field, PdfPanelPage page)
    {
        switch (field)
        {
            case PdfToggleButtonFormField toggleButton:
                IEnumerable<string> states = GetWidgets(page)
                    .Where(widget => widget.Field == field)
                    .Select(widget => toggleButton.IsOn(widget) ? "on" : "off");

                return string.Join(" ", states);
            case PdfTextFormField text:
                return $"'{text.Value?.DecodePdfString()}'";
            case PdfChoiceFormField choice:
                return string.Join(", ", choice.Value.Select(value => $"'{value.DecodePdfString()}'"));
            default:
                return "no value";
        }
    }

    private static IEnumerable<PdfWidgetAnnotation> GetWidgets(PdfPanelPage page, string? fieldName)
        => GetWidgets(page).Where(widget => widget.Field?.GetFullName() == fieldName);

    private static IEnumerable<PdfWidgetAnnotation> GetWidgets(PdfPanelPage page)
    {
        IEnumerable<PdfAnnotationPopup> popups = page.Popups ?? [];

        return popups.Select(popup => popup.PageAnnotation.Content)
            .OfType<PdfWidgetAnnotation>()
            .Where(widget => widget.Field != null);
    }
}
