using System.Windows;
using System.Windows.Media;

namespace PdfPixel.PdfPanel.Wpf.Drawing;

/// <summary>
/// One highlight color of a page: a visual into which the page drawing is drawn again, clipped to the visible part of
/// the highlighted strips, multiplied by the color through its effect.
/// </summary>
internal sealed class WpfHighlightLayer
{
    /// <summary>
    /// Gets the visual the highlighted part of the page is drawn into, in page content coordinates.
    /// </summary>
    public DrawingVisual Visual { get; } = new();

    /// <summary>
    /// Gets the effect multiplying <see cref="Visual"/> by the highlight color, set on it while it has something drawn.
    /// </summary>
    public WpfHighlightEffect Effect { get; } = new();

    /// <summary>
    /// Gets or sets the visible region of the page <see cref="Visual"/> was clipped to, in page content coordinates,
    /// or <see langword="null"/> while it has nothing drawn.
    /// </summary>
    public Rect? DrawnRegion { get; set; }
}
