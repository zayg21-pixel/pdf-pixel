using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Export;
using PdfPixel.PdfPanel;
using PdfPixel.PdfPanel.Rendering;
using System.Runtime.InteropServices;

namespace PdfPixel.PanelDiagnostics.Utilities;

/// <summary>
/// Saves what a panel context whose tiles are <see cref="PanelTileTarget"/>s shows.
/// </summary>
internal static class PanelScreenshot
{
    private const uint BackgroundPixel = 0xFF808080;

    private static readonly PdfImageChannel[] RgbaChannels = [PdfImageChannel.Component(0), PdfImageChannel.Component(1), PdfImageChannel.Component(2), PdfImageChannel.Alpha];
    private static readonly PdfImageChannel[] BgraChannels = [PdfImageChannel.Component(2), PdfImageChannel.Component(1), PdfImageChannel.Component(0), PdfImageChannel.Alpha];

    /// <summary>
    /// Saves the tiles of the visible pages of <paramref name="context"/> as a PNG file of the panel's size at
    /// <paramref name="path"/>, gray where there is no tile.
    /// </summary>
    public static void Save(PdfPanelContext context, string path)
    {
        PdfImageChannel[] channels = RgbaChannels;

        if (context.TileRequests.TileChannelOrder == PdfPanelTileChannelOrder.Bgra)
        {
            channels = BgraChannels;
        }

        PdfImageSamples samples = new((int)context.PanelWidth, (int)context.PanelHeight, PdfImageSampleFormat.Integer, bitsPerComponent: 8, channels, isPremultiplied: true);
        MemoryMarshal.Cast<byte, uint>(samples.Span).Fill(BackgroundPixel);

        if (context.Frame != null)
        {
            foreach (PdfPanelFramePage page in context.Frame.Pages)
            {
                foreach (PdfPanelTile tile in context.Tiles.GetTiles(page))
                {
                    if (tile.Target is PanelTileTarget target)
                    {
                        DrawTile(samples, page, tile.Destination, target);
                    }
                }
            }
        }

        string? directory = Path.GetDirectoryName(path);

        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using FileStream output = File.Create(path);
        samples.WritePng(output, PdfDeviceRgbColorSpaceConverter.Instance, PdfImageSamplesPngOptions.Default);
    }

    /// <summary>
    /// Copies to every pixel of <paramref name="samples"/> inside the tile and its page the tile's pixel under its
    /// center, whatever the page's rotation.
    /// </summary>
    private static void DrawTile(PdfImageSamples samples, in PdfPanelFramePage page, in PdfRectangle destination, PanelTileTarget target)
    {
        PdfRectangle pageBounds = PdfRectangle.FromLocationAndSize(0, 0, page.Page.Size.Width, page.Page.Size.Height);
        PdfRectangle bounds = page.ContentToPanel.MapRect(PdfRectangle.Intersect(destination, pageBounds));
        PdfMatrix panelToContent = page.ContentToPanel.Invert();
        ReadOnlySpan<uint> tilePixels = MemoryMarshal.Cast<byte, uint>(target.Pixels.Span);

        int left = Math.Max(0, (int)MathF.Round(bounds.Left));
        int top = Math.Max(0, (int)MathF.Round(bounds.Top));
        int right = Math.Min(samples.Width, (int)MathF.Round(bounds.Right));
        int bottom = Math.Min(samples.Height, (int)MathF.Round(bounds.Bottom));

        for (int y = top; y < bottom; y++)
        {
            Span<uint> row = MemoryMarshal.Cast<byte, uint>(samples.GetRow(y));

            for (int x = left; x < right; x++)
            {
                PdfPoint point = panelToContent.MapPoint(new PdfPoint(x + 0.5f, y + 0.5f));
                int tileX = (int)((point.X - destination.Left) / destination.Width * target.Width);
                int tileY = (int)((point.Y - destination.Top) / destination.Height * target.Height);

                if (tileX >= 0 && tileX < target.Width && tileY >= 0 && tileY < target.Height)
                {
                    row[x] = tilePixels[(tileY * target.Width) + tileX];
                }
            }
        }
    }
}
