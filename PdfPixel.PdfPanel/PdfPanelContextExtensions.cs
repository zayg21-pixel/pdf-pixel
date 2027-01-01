using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Text;
using System;
using System.Linq;

namespace PdfPixel.PdfPanel;

/// <summary>
/// Extension methods for <see cref="PdfPanelContext"/>.
/// </summary>
public static class PdfPanelContextExtensions
{
    /// <summary>
    /// Determines the currently centered page in the panel.
    /// </summary>
    /// <param name="context">The panel context containing pages and panel information.</param>
    /// <returns>The page number of the page whose center is closest to the panel center.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is <see langword="null"/>.</exception>
    public static int GetCurrentPage(this PdfPanelContext context)
    {
        if (context == null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        int pageCount = context.Document.Pages.Count;
        float panelCenterX = context.HorizontalOffset + (context.PanelWidth / 2f);
        float panelCenterY = context.VerticalOffset + (context.PanelHeight / 2f);
        int closestPageNumber = 1;
        float closestDistance = float.MaxValue;

        for (int i = 0; i < pageCount; i++)
        {
            PdfPanelPage page = context.Document.Pages[i];
            PdfSize rotatedScaledSize = page.GetRotatedScaledSize(context.Scale);

            float pageCenterX = page.Offset.X + (rotatedScaledSize.Width / 2f);
            float pageCenterY = page.Offset.Y + (rotatedScaledSize.Height / 2f);

            float deltaX = pageCenterX - panelCenterX;
            float deltaY = pageCenterY - panelCenterY;
            float distanceSquared = (deltaX * deltaX) + (deltaY * deltaY);

            if (distanceSquared < closestDistance)
            {
                closestDistance = distanceSquared;
                closestPageNumber = page.PageNumber;
            }
        }

        return closestPageNumber;
    }

    /// <summary>
    /// Scrolls the panel so the specified page is positioned considering the minimum page gap.
    /// </summary>
    /// <param name="context">The panel context containing pages and panel information.</param>
    /// <param name="pageNumber">The page number to scroll to.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is <see langword="null"/>.</exception>
    public static void ScrollToPage(this PdfPanelContext context, int pageNumber)
    {
        if (context == null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        PdfPanelPage? page = context.Document.Pages.FirstOrDefault(p => p.PageNumber == pageNumber);
        if (page != null)
        {
            float pageGap = context.Layout.PageGap;
            context.VerticalOffset = page.Offset.Y - (pageGap * context.Scale);
            context.HorizontalOffset = page.Offset.X - (pageGap * context.Scale);
        }
    }

    /// <summary>
    /// Updates the scale of the context and adjusts the horizontal and vertical offsets so the specified
    /// panel center remains focused after the scale change.
    /// </summary>
    /// <param name="context">The panel context to update.</param>
    /// <param name="newScale">The new scale to apply.</param>
    /// <param name="centerX">X coordinate in panel space to preserve while scaling.</param>
    /// <param name="centerY">Y coordinate in panel space to preserve while scaling.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is <see langword="null"/>.</exception>
    public static void UpdateScalePreserveOffset(this PdfPanelContext context, float newScale, float centerX, float centerY)
    {
        if (context == null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        float oldScale = context.Scale;

        context.VerticalOffset =
            ((context.VerticalOffset + centerY) * (newScale / oldScale)) - centerY;

        context.HorizontalOffset =
            ((context.HorizontalOffset + centerX) * (newScale / oldScale)) - centerX;

        context.Scale = newScale;
    }

    /// <summary>
    /// Finds the page at the specified panel point.
    /// </summary>
    /// <param name="context">The panel context.</param>
    /// <param name="panelPoint">Point in panel coordinate space.</param>
    /// <returns>The page at the specified point, or <see langword="null"/> if no page is found.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is <see langword="null"/>.</exception>
    public static PdfPanelPage? GetPageAtPanelPoint(this PdfPanelContext context, in PdfPoint panelPoint)
    {
        if (context == null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        if (context.Document == null)
        {
            return null;
        }

        PdfPanelPagePoint? pagePoint = context.ResolvePointerPosition(panelPoint).PagePoint;

        if (pagePoint == null)
        {
            return null;
        }

        context.Document.TryGetPage(pagePoint.Value.PageNumber, out PdfPanelPage? page);

        return page;
    }

    /// <summary>
    /// Scrolls the panel so the specified search match is centered in it.
    /// </summary>
    /// <param name="context">The panel context to scroll.</param>
    /// <param name="match">The search match to navigate to.</param>
    public static void ScrollToSearchMatch(this PdfPanelContext context, in PdfPanelSearchMatch match)
    {
        if (context == null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        if (!context.Document.TryGetPage(match.Range.PageNumber, out PdfPanelPage? targetPage) || targetPage == null)
        {
            return;
        }

        PdfMatrix pageToExtent = targetPage.PanelToPageMatrix(context.Scale, 0, 0).Invert();
        PdfPoint extentCenter = pageToExtent.MapPoint(new PdfPoint(match.Bounds.MidX, match.Bounds.MidY));

        context.HorizontalOffset = extentCenter.X - (context.PanelWidth / 2);
        context.VerticalOffset = extentCenter.Y - (context.PanelHeight / 2);
    }

    /// <summary>
    /// Scrolls the panel as little as needed to show <paramref name="bounds"/> of <paramref name="page"/>, in page
    /// coordinates; of bounds larger than the panel it shows the top-left corner.
    /// </summary>
    internal static void ScrollIntoView(this PdfPanelContext context, PdfPanelPage page, in PdfRectangle bounds)
    {
        PdfMatrix pageToExtent = page.PanelToPageMatrix(context.Scale, 0, 0).Invert();
        PdfRectangle extentBounds = pageToExtent.MapRect(bounds);

        context.HorizontalOffset = GetOffsetInView(context.HorizontalOffset, context.PanelWidth, extentBounds.Left, extentBounds.Right);
        context.VerticalOffset = GetOffsetInView(context.VerticalOffset, context.PanelHeight, extentBounds.Top, extentBounds.Bottom);
    }

    private static float GetOffsetInView(float offset, float panelLength, float start, float end)
        => Math.Min(Math.Max(offset, end - panelLength), start);
}
