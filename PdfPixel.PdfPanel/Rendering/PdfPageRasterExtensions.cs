using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using System;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// Rasterizes pages onto premultiplied 8-bit RGBA samples blending in DeviceRGB, starting from white paper.
/// </summary>
internal static class PdfPageRasterExtensions
{
    /// <summary>
    /// The bytes of one pixel of the samples pages are rasterized onto.
    /// </summary>
    public const int RasterBytesPerPixel = 4;

    private const int BitsPerComponent = 8;

    /// <summary>
    /// The white paper the samples are cleared to before a page is drawn.
    /// </summary>
    public static readonly PdfPaint PaperPaint = new PdfPaint(PdfPaintStyle.Fill)
        .WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, PdfColors.RgbWhite);

    private static readonly PdfImageChannel[] RgbaChannels = [PdfImageChannel.Component(0), PdfImageChannel.Component(1), PdfImageChannel.Component(2), PdfImageChannel.Alpha];
    private static readonly PdfImageChannel[] BgraChannels = [PdfImageChannel.Component(2), PdfImageChannel.Component(1), PdfImageChannel.Component(0), PdfImageChannel.Alpha];

    /// <summary>
    /// Creates premultiplied 8-bit samples of <paramref name="width"/> by <paramref name="height"/> pixels in
    /// <paramref name="channelOrder"/> over <paramref name="buffer"/>, at least <paramref name="width"/> ×
    /// <paramref name="height"/> × 4 bytes long.
    /// </summary>
    public static PdfImageSamples CreateRasterSamples(in Memory<byte> buffer, int width, int height, PdfPanelTileChannelOrder channelOrder)
        => new(buffer, width, height, PdfImageSampleFormat.Integer, BitsPerComponent, GetChannels(channelOrder), isPremultiplied: true);

    /// <summary>
    /// Creates opaque 8-bit samples of <paramref name="width"/> by <paramref name="height"/> pixels in
    /// <paramref name="channelOrder"/>, alpha last and always opaque, over <paramref name="buffer"/>, at least
    /// <paramref name="width"/> × <paramref name="height"/> × 4 bytes long.
    /// </summary>
    public static PdfImageSamples CreateOpaqueSamples(in Memory<byte> buffer, int width, int height, PdfPanelTileChannelOrder channelOrder)
        => new(buffer, width, height, PdfImageSampleFormat.Integer, BitsPerComponent, GetChannels(channelOrder), isPremultiplied: false);

    private static PdfImageChannel[] GetChannels(PdfPanelTileChannelOrder channelOrder)
        => (channelOrder == PdfPanelTileChannelOrder.Bgra) ? BgraChannels : RgbaChannels;

    /// <summary>
    /// Writes <paramref name="region"/> of these 8-bit samples into <paramref name="target"/>, samples the size of the
    /// region in the same channel order.
    /// </summary>
    public static void CopyRegion(this PdfImageSamples samples, in PdfIntegerRectangle region, PdfImageSamples target)
    {
        int rowBytes = region.Width * RasterBytesPerPixel;

        for (int row = 0; row < region.Height; row++)
        {
            samples.GetRow(region.Top + row).Slice(region.Left * RasterBytesPerPixel, rowBytes).CopyTo(target.GetRow(row));
        }
    }
}
