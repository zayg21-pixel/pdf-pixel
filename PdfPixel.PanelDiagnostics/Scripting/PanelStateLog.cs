using PdfPixel.Geometry;
using PdfPixel.PdfPanel;
using PdfPixel.PdfPanel.Rendering;
using System.Text;

namespace PdfPixel.PanelDiagnostics.Scripting;

/// <summary>
/// Describes what a panel context shows, so that two hosts replaying the same script can be compared line by line.
/// </summary>
public static class PanelStateLog
{
    /// <summary>
    /// Returns, on one line, the panel size, scale and offsets of <paramref name="context"/>, and for every visible page
    /// its rectangle in the panel and its tiles: their grid of columns and rows, and the part of each tile the panel
    /// shows, in panel pixels; then the focused form field and the values of the edited ones on the visible pages.
    /// </summary>
    public static string Describe(PdfPanelContext context)
    {
        StringBuilder description = new();
        description.Append($"panel {context.PanelWidth:F1}x{context.PanelHeight:F1} scale {context.Scale:F5} offset {context.HorizontalOffset:F1},{context.VerticalOffset:F1}");

        if (context.Frame != null)
        {
            PdfRectangle panelRectangle = PdfRectangle.FromLocationAndSize(0, 0, context.PanelWidth, context.PanelHeight);

            foreach (PdfPanelFramePage framePage in context.Frame.Pages)
            {
                PdfRectangle pageBounds = PdfRectangle.FromLocationAndSize(0, 0, framePage.Page.Size.Width, framePage.Page.Size.Height);
                PdfRectangle pageRectangle = framePage.ContentToPanel.MapRect(pageBounds);
                PdfRectangle shownPage = PdfRectangle.Intersect(pageRectangle, panelRectangle);
                IReadOnlyList<PdfPanelTile> tiles = context.Tiles.GetTiles(framePage);
                HashSet<float> columns = [];
                HashSet<float> rows = [];
                List<string> shownSizes = [];

                foreach (PdfPanelTile tile in tiles)
                {
                    PdfRectangle destination = framePage.ContentToPanel.MapRect(tile.Destination);
                    PdfRectangle shown = PdfRectangle.Intersect(destination, shownPage);

                    columns.Add(MathF.Round(destination.Left));
                    rows.Add(MathF.Round(destination.Top));
                    shownSizes.Add($"{Math.Max(0, shown.Width):F0}x{Math.Max(0, shown.Height):F0}");
                }

                description.Append($" | page {framePage.Page.PageNumber} at {pageRectangle.Left:F1},{pageRectangle.Top:F1} size {pageRectangle.Width:F1}x{pageRectangle.Height:F1}");
                description.Append($", {tiles.Count} tiles in {columns.Count} columns x {rows.Count} rows, shown [{string.Join(" ", shownSizes)}]");
            }
        }

        description.Append(PanelFormWidgets.Describe(context));

        return description.ToString();
    }
}
