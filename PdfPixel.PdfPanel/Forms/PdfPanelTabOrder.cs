using PdfPixel.Annotations;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Annotations;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Order in which the Tab key visits the form fields of a page.
/// </summary>
internal static class PdfPanelTabOrder
{
    /// <summary>
    /// Returns the widgets among <paramref name="popups"/>, the annotations of <paramref name="page"/>, in the page's tab
    /// order.
    /// </summary>
    public static List<PdfAnnotationPopup> GetWidgets(PdfPanelPage page, IReadOnlyList<PdfAnnotationPopup> popups)
    {
        List<PdfAnnotationPopup> widgets = [];

        foreach (PdfAnnotationPopup popup in popups)
        {
            if (popup.PageAnnotation.Content is PdfWidgetAnnotation)
            {
                widgets.Add(popup);
            }
        }

        switch (page.PdfPage.Tabs)
        {
            case PdfTabOrder.Row:
                return SortByLines(page, widgets, isColumn: false);

            case PdfTabOrder.Column:
                return SortByLines(page, widgets, isColumn: true);

            // TODO: [LOW] visit the widgets of a page in structure order as the structure tree lists them (12.5.1)
            case PdfTabOrder.Structure:
            case PdfTabOrder.AnnotationsArray:
            case PdfTabOrder.Widget:
            case PdfTabOrder.Unknown:
            case null:
                return widgets;

            default:
                throw new ArgumentOutOfRangeException(nameof(page), page.PdfPage.Tabs, "Unknown tab order.");
        }
    }

    /// <summary>
    /// Returns <paramref name="widgets"/> row by row from the top, or column by column from the left. A line holds the
    /// widgets whose center lies within the extent of its first one.
    /// </summary>
    private static List<PdfAnnotationPopup> SortByLines(PdfPanelPage page, List<PdfAnnotationPopup> widgets, bool isColumn)
    {
        // TODO: [LOW] order rows and columns from right to left when the viewer preferences say so (/Direction, 12.2)
        PdfMatrix pdfToUpright = page.PdfToPageMatrix.PostConcat(PdfMatrix.CreateRotationDegrees(page.PdfPage.Rotation));
        List<PlacedWidget> placedWidgets = [];

        foreach (PdfAnnotationPopup widget in widgets)
        {
            PdfRectangle bounds = pdfToUpright.MapRect(widget.PageAnnotation.Content.Rectangle);

            if (isColumn)
            {
                bounds = new PdfRectangle(bounds.Top, bounds.Left, bounds.Bottom, bounds.Right);
            }

            placedWidgets.Add(new PlacedWidget(widget, bounds, placedWidgets.Count));
        }

        placedWidgets.Sort((first, second) => Compare(first.Bounds.Top, second.Bounds.Top, first, second));

        List<PdfAnnotationPopup> sortedWidgets = [];
        int lineStart = 0;

        while (lineStart < placedWidgets.Count)
        {
            float lineEnd = placedWidgets[lineStart].Bounds.Bottom;
            List<PlacedWidget> line = [placedWidgets[lineStart]];

            while (lineStart + line.Count < placedWidgets.Count && placedWidgets[lineStart + line.Count].Bounds.MidY < lineEnd)
            {
                line.Add(placedWidgets[lineStart + line.Count]);
            }

            lineStart += line.Count;
            line.Sort((first, second) => Compare(first.Bounds.Left, second.Bounds.Left, first, second));

            foreach (PlacedWidget placedWidget in line)
            {
                sortedWidgets.Add(placedWidget.Widget);
            }
        }

        return sortedWidgets;
    }

    private static int Compare(float firstPosition, float secondPosition, PlacedWidget first, PlacedWidget second)
    {
        int result = firstPosition.CompareTo(secondPosition);

        if (result == 0)
        {
            return first.Index.CompareTo(second.Index);
        }

        return result;
    }

    /// <summary>
    /// A widget with its bounds on the upright page, the axes swapped for column order, and its index on the page.
    /// </summary>
    private sealed class PlacedWidget
    {
        public PlacedWidget(PdfAnnotationPopup widget, in PdfRectangle bounds, int index)
        {
            Widget = widget;
            Bounds = bounds;
            Index = index;
        }

        public PdfAnnotationPopup Widget { get; }

        public PdfRectangle Bounds { get; }

        public int Index { get; }
    }
}
