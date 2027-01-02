using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Text;
using System;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// The content of a combo box, its value and its arrow, in an area whose y axis points up.
/// </summary>
public sealed class PdfFieldComboBoxContent
{
    private const float ArrowAreaWidth = 14f;
    private const float ArrowRightOffset = 8f;
    private const float ArrowWidth = 7f;
    private const float ArrowHeight = 3.75f;

    private readonly PdfFieldTextStyle _style;

    /// <summary>
    /// Initializes the content.
    /// </summary>
    /// <param name="style">The style of the text, whose color the arrow has too.</param>
    /// <param name="area">The area inside the border.</param>
    public PdfFieldComboBoxContent(PdfFieldTextStyle style, in PdfRectangle area)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));

        ArrowBox = GetArrowBox(area);
        ValueBox = new PdfRectangle(area.Left, area.Top, ArrowBox.Left, area.Bottom);
    }

    /// <summary>
    /// Gets the part of the area the value is drawn in.
    /// </summary>
    public PdfRectangle ValueBox { get; }

    /// <summary>
    /// Gets the part of the area the arrow is drawn in.
    /// </summary>
    public PdfRectangle ArrowBox { get; }

    /// <summary>
    /// Returns the part of <paramref name="area"/> the arrow of a combo box is drawn in.
    /// </summary>
    /// <param name="area">The area inside the border.</param>
    public static PdfRectangle GetArrowBox(in PdfRectangle area)
    {
        float arrowScale = Math.Min(1f, Math.Min(area.Height, area.Width / 2f) / ArrowAreaWidth);

        return new PdfRectangle(area.Right - (ArrowAreaWidth * arrowScale), area.Top, area.Right, area.Bottom);
    }

    /// <summary>
    /// Returns the text of the value of <paramref name="field"/>, which is empty when it has none.
    /// </summary>
    /// <param name="field">The combo box.</param>
    public static string GetValueText(PdfChoiceFormField field)
    {
        if (field == null)
        {
            throw new ArgumentNullException(nameof(field));
        }

        if (field.SelectedIndices.Count > 0)
        {
            return PdfFieldTextRenderer.GetOptionText(field.Options[field.SelectedIndices[0]]);
        }

        return (field.Value.Count > 0) ? PdfTextCharacters.JoinLines(field.Value[0].DecodePdfString()) : string.Empty;
    }

    /// <summary>
    /// Draws the text of the value of <paramref name="field"/>, clipped to <see cref="ValueBox"/>.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="field">The combo box.</param>
    public void DrawValue(IPdfCommandProcessor processor, PdfChoiceFormField field)
    {
        if (processor == null)
        {
            throw new ArgumentNullException(nameof(processor));
        }

        if (field == null)
        {
            throw new ArgumentNullException(nameof(field));
        }

        string text = GetValueText(field);

        if (text.Length == 0)
        {
            return;
        }

        PdfFieldTextContent content = new(_style, ValueBox) { Text = text };

        processor.Process(SaveStateCommand.Instance);
        processor.ClipRectangle(ValueBox);
        content.Draw(processor);
        processor.Process(RestoreStateCommand.Instance);
    }

    /// <summary>
    /// Draws the arrow, which points down, or up while the options are shown.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="isOpen">Whether the options are shown.</param>
    public void DrawArrow(IPdfCommandProcessor processor, bool isOpen)
    {
        if (processor == null)
        {
            throw new ArgumentNullException(nameof(processor));
        }

        float scale = ArrowBox.Width / ArrowAreaWidth;
        float centerX = ArrowBox.Right - (ArrowRightOffset * scale);
        float halfWidth = ArrowWidth * scale / 2f;
        float halfHeight = ArrowHeight * scale / 2f;

        if (isOpen)
        {
            halfHeight = -halfHeight;
        }

        PdfPathBuilder builder = new();
        builder.MoveTo(centerX - halfWidth, ArrowBox.MidY + halfHeight);
        builder.LineTo(centerX + halfWidth, ArrowBox.MidY + halfHeight);
        builder.LineTo(centerX, ArrowBox.MidY - halfHeight);
        builder.Close();

        processor.Process(SaveStateCommand.Instance);
        _style.Apply(processor);
        processor.Process(new DrawPathCommand(builder.ToPath(), _style.State.FillPaint));
        processor.Process(RestoreStateCommand.Instance);
    }
}
