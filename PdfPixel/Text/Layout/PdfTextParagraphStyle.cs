using System;
using System.Collections.Generic;

namespace PdfPixel.Text.Layout;

/// <summary>
/// The alignment, margins and tab stops of a paragraph. Its distances stay the same when the font size is fitted.
/// </summary>
internal sealed class PdfTextParagraphStyle
{
    public PdfTextParagraphStyle(
        PdfTextAlignment alignment = PdfTextAlignment.Left,
        PdfTextJustification justification = PdfTextJustification.None,
        float leftMargin = 0f,
        float rightMargin = 0f,
        float firstLineIndent = 0f,
        float spaceBefore = 0f,
        float spaceAfter = 0f,
        float? tabInterval = null,
        IReadOnlyList<PdfTextTabStop>? tabStops = null,
        char decimalSeparator = '.',
        float? lineHeight = null)
    {
        Alignment = alignment;
        Justification = justification;
        LeftMargin = leftMargin;
        RightMargin = rightMargin;
        FirstLineIndent = firstLineIndent;
        SpaceBefore = spaceBefore;
        SpaceAfter = spaceAfter;
        TabInterval = tabInterval;
        TabStops = tabStops ?? Array.Empty<PdfTextTabStop>();
        DecimalSeparator = decimalSeparator;
        LineHeight = lineHeight;
    }

    /// <summary>
    /// The alignment of the lines that are not stretched.
    /// </summary>
    public PdfTextAlignment Alignment { get; }

    public PdfTextJustification Justification { get; }

    public float LeftMargin { get; }

    public float RightMargin { get; }

    /// <summary>
    /// The distance from the left margin to the first line, negative for a hanging indent.
    /// </summary>
    public float FirstLineIndent { get; }

    /// <summary>
    /// The space above the paragraph. Between two paragraphs, the larger of this and <see cref="SpaceAfter"/> counts.
    /// </summary>
    public float SpaceBefore { get; }

    public float SpaceAfter { get; }

    /// <summary>
    /// The distance between the left-aligned tab stops after the last of <see cref="TabStops"/>.
    /// </summary>
    public float? TabInterval { get; }

    public IReadOnlyList<PdfTextTabStop> TabStops { get; }

    /// <summary>
    /// The character put at a tab stop with <see cref="PdfTextTabAlignment.Decimal"/>.
    /// </summary>
    public char DecimalSeparator { get; }

    /// <summary>
    /// The distance from the baseline above to the one of each line, or <see langword="null"/> for
    /// <see cref="PdfTextLayoutOptions.LineHeight"/>.
    /// </summary>
    public float? LineHeight { get; }

    public bool HasTabStops => TabStops.Count > 0 || TabInterval > 0f;

    /// <summary>
    /// Returns the first tab stop after <paramref name="position"/>, a distance from the left margin.
    /// </summary>
    public PdfTextTabStop? FindTabStop(float position)
    {
        PdfTextTabStop? nearestStop = null;

        foreach (PdfTextTabStop tabStop in TabStops)
        {
            if (tabStop.Position > position && (nearestStop == null || tabStop.Position < nearestStop.Value.Position))
            {
                nearestStop = tabStop;
            }
        }

        if (nearestStop == null && TabInterval > 0f)
        {
            float stopIndex = Math.Max(MathF.Floor(position / TabInterval.Value) + 1f, 1f);
            nearestStop = new PdfTextTabStop(stopIndex * TabInterval.Value, PdfTextTabAlignment.Left);
        }

        return nearestStop;
    }
}
