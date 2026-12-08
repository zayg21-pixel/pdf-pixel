using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Thumbnails;
using System.Windows;
using System.Windows.Media;

namespace PdfPixel.PdfPanel.Wpf.Drawing;

/// <summary>
/// The visual of a visible page and what its drawing was made with: the page with its shadow, drawn in page content
/// coordinates.
/// </summary>
internal sealed class WpfPageVisual
{
    public WpfPageVisual(in PdfPanelFramePage framePage) => FramePage = framePage;

    /// <summary>
    /// Gets the visual the page and its shadow are drawn into, in page content coordinates.
    /// </summary>
    public DrawingVisual Content { get; } = new();

    /// <summary>
    /// Gets or sets where the page is drawn on the panel.
    /// </summary>
    public PdfPanelFramePage FramePage { get; set; }

    /// <summary>
    /// Gets or sets the scale the drawing was made at, or <see langword="null"/> before the page is drawn.
    /// </summary>
    public float? DrawnScale { get; set; }

    /// <summary>
    /// Gets or sets the scale from host units to device pixels the shadow was drawn for, or <see langword="null"/>
    /// before the page is drawn.
    /// </summary>
    public Point? DrawnHostScale { get; set; }

    /// <summary>
    /// Gets or sets the page corner radius the drawing was made with.
    /// </summary>
    public float DrawnCornerRadius { get; set; }

    /// <summary>
    /// Gets or sets the placeholder mode the drawing was made with.
    /// </summary>
    public PdfPanelThumbnailPlaceholderMode DrawnPlaceholderMode { get; set; }

    /// <summary>
    /// Gets or sets the request of the page's thumbnail drawn as its placeholder, or <see langword="null"/> while no
    /// placeholder is drawn.
    /// </summary>
    public PdfPanelThumbnailRequest? PlaceholderRequest { get; set; }
}
