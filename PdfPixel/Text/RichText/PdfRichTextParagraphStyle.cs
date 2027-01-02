using PdfPixel.Text.Layout;
using System;
using System.Collections.Generic;

namespace PdfPixel.Text.RichText;

/// <summary>
/// The style of a paragraph in a <see cref="PdfRichText"/>. Distances are in points.
/// </summary>
public sealed class PdfRichTextParagraphStyle
{
    internal PdfRichTextParagraphStyle()
    {
    }

    /// <summary>
    /// Gets the alignment of the lines, or <see langword="null"/> when the markup does not set it.
    /// </summary>
    public PdfTextAlignment? Alignment { get; internal set; }

    /// <summary>
    /// Gets which lines are stretched to the whole width.
    /// </summary>
    public PdfTextJustification Justification { get; internal set; }

    /// <summary>
    /// Gets the distance between baselines, or <see langword="null"/> for the line height of the font.
    /// </summary>
    public float? LineHeight { get; internal set; }

    /// <summary>
    /// Gets the left margin.
    /// </summary>
    public float LeftMargin { get; internal set; }

    /// <summary>
    /// Gets the right margin.
    /// </summary>
    public float RightMargin { get; internal set; }

    /// <summary>
    /// Gets the distance from the left margin to the first line, negative for a hanging indent.
    /// </summary>
    public float FirstLineIndent { get; internal set; }

    /// <summary>
    /// Gets the space above the paragraph.
    /// </summary>
    public float SpaceBefore { get; internal set; }

    /// <summary>
    /// Gets the space below the paragraph.
    /// </summary>
    public float SpaceAfter { get; internal set; }

    /// <summary>
    /// Gets the distance between the left-aligned tab stops after the last of <see cref="TabStops"/>, or
    /// <see langword="null"/> for none.
    /// </summary>
    public float? TabInterval { get; internal set; }

    /// <summary>
    /// Gets the tab stops in the order of the markup.
    /// </summary>
    public IReadOnlyList<PdfTextTabStop> TabStops { get; internal set; } = Array.Empty<PdfTextTabStop>();

    internal PdfRichTextParagraphStyle Clone() => (PdfRichTextParagraphStyle)MemberwiseClone();
}
