using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Mvvm;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Thumbnails;
using PdfPixel.PdfPanel.Web.Rendering;
using PdfPixel.Snap.Rasterization;
using System.Collections.Generic;
using System.Runtime.Versioning;
using System.Text.Json;

namespace PdfPixel.PdfPanel.Web.Dto.Converters;

/// <summary>
/// Converts the frame of a panel to DTOs.
/// </summary>
[SupportedOSPlatform("browser")]
internal static class FrameDtoConverter
{
    /// <summary>
    /// Builds the JSON frame <c>{ panelWidth, panelHeight, hostToPanel, pageCornerRadius, pages }</c> of the visible
    /// pages of <paramref name="context"/>, with their tiles and their drawn <paramref name="placeholders"/>.
    /// </summary>
    public static string CreateFrame(PdfPanelContext context, WebPlaceholders placeholders, PdfPanelConfiguration configuration)
    {
        List<FramePageDto> pages = [];

        if (context.Frame != null)
        {
            foreach (PdfPanelFramePage framePage in context.Frame.Pages)
            {
                PdfPanelPage page = framePage.Page;
                PdfSize rotatedSize = framePage.RotatedSize;
                PdfRectangle pageBounds = PdfRectangle.FromLocationAndSize(0, 0, page.Size.Width, page.Size.Height);
                PdfRectangle snappedBounds = PdfSnapGrid.SnapToWholeDevicePixels(pageBounds, framePage.ContentToPanel);
                int? thumbnail = null;
                PdfIntegerSize? thumbnailSize = null;

                PdfPanelThumbnailRequest? placeholder = placeholders.Find(page.PageNumber);

                if (placeholder?.Target is WebRasterTarget target && placeholder.Size != null)
                {
                    thumbnail = target.Id;
                    thumbnailSize = placeholder.Size;
                }

                FramePageDto pageDto = new()
                {
                    PageNumber = page.PageNumber,
                    Label = page.Label,
                    Width = page.Size.Width,
                    Height = page.Size.Height,
                    Rotation = framePage.Rotation,
                    RotatedWidth = rotatedSize.Width,
                    RotatedHeight = rotatedSize.Height,
                    ContentToPanel = ToDomMatrix(framePage.ContentToPanel),
                    PanelToContent = ToDomMatrix(framePage.GetPanelToPage(0)),
                    Bounds = ToRectangle(snappedBounds),
                    Thumbnail = thumbnail,
                    ThumbnailWidth = thumbnailSize?.Width,
                    ThumbnailHeight = thumbnailSize?.Height,
                    Tiles = CreateTiles(context.Tiles.GetTiles(framePage))
                };

                pages.Add(pageDto);
            }
        }

        FrameDto frameDto = new()
        {
            PanelWidth = context.PanelWidth,
            PanelHeight = context.PanelHeight,
            HostToPanel = ToDomMatrix(PdfMatrix.Identity),
            PageCornerRadius = configuration.PageCornerRadius,
            Pages = pages
        };

        return JsonSerializer.Serialize(frameDto, DtoJsonContext.Default.FrameDto);
    }

    private static List<FrameTileDto> CreateTiles(IReadOnlyList<PdfPanelTile> tiles)
    {
        List<FrameTileDto> tileDtos = new(tiles.Count);

        foreach (PdfPanelTile tile in tiles)
        {
            if (tile.Target is WebRasterTarget target)
            {
                FrameTileDto tileDto = new()
                {
                    Id = target.Id,
                    Destination = ToRectangle(tile.Destination)
                };

                tileDtos.Add(tileDto);
            }
        }

        return tileDtos;
    }

    private static RectangleDto ToRectangle(in PdfRectangle rectangle)
    {
        return new()
        {
            Left = rectangle.Left,
            Top = rectangle.Top,
            Right = rectangle.Right,
            Bottom = rectangle.Bottom
        };
    }

    /// <summary>
    /// Returns the <c>DOMMatrix</c> component order <c>[a, b, c, d, e, f]</c> of <paramref name="matrix"/>.
    /// </summary>
    private static float[] ToDomMatrix(in PdfMatrix matrix)
        => [matrix.ScaleX, matrix.SkewY, matrix.SkewX, matrix.ScaleY, matrix.TranslateX, matrix.TranslateY];
}
