using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Thumbnails;
using System.Windows;
using System.Windows.Media;

namespace PdfPixel.PdfPanel.Wpf.Drawing;

/// <summary>
/// The visuals of a visible page and what its drawing was made with: the page with its shadow, and its highlights over
/// it, all drawn in page content coordinates.
/// </summary>
internal sealed class WpfPageVisual
{
    public WpfPageVisual(in PdfPanelFramePage framePage)
    {
        FramePage = framePage;

        Highlights.Children.Add(SearchMatches.Visual);
        Highlights.Children.Add(CurrentSearchMatch.Visual);
        Highlights.Children.Add(Selection.Visual);

        Root.Children.Add(Content);
        Root.Children.Add(Highlights);
        Root.Children.Add(Overlay);
    }

    /// <summary>
    /// Gets the visual holding the content, the highlights and the overlay of the page.
    /// </summary>
    public ContainerVisual Root { get; } = new();

    /// <summary>
    /// Gets the visual the page and its shadow are drawn into, in page content coordinates.
    /// </summary>
    public DrawingVisual Content { get; } = new();

    /// <summary>
    /// Gets the visual over <see cref="Content"/> holding the visuals of the highlight layers, in draw order.
    /// </summary>
    public ContainerVisual Highlights { get; } = new();

    /// <summary>
    /// Gets the visual over the highlights the user interface of the page is drawn into, in page content coordinates:
    /// the bubbles of its annotations.
    /// </summary>
    public DrawingVisual Overlay { get; } = new();

    /// <summary>
    /// Gets the highlight of the search matches other than the current one.
    /// </summary>
    public WpfHighlightLayer SearchMatches { get; } = new();

    /// <summary>
    /// Gets the highlight of the current search match.
    /// </summary>
    public WpfHighlightLayer CurrentSearchMatch { get; } = new();

    /// <summary>
    /// Gets the highlight of the text selection.
    /// </summary>
    public WpfHighlightLayer Selection { get; } = new();

    /// <summary>
    /// Gets or sets the drawing of the page shown by <see cref="Content"/> and the highlights: the paper, the
    /// placeholder and the tiles clipped to the page, or <see langword="null"/> before the page is drawn.
    /// </summary>
    public DrawingGroup? PageDrawing { get; set; }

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
