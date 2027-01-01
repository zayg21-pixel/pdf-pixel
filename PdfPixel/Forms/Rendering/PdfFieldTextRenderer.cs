using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Text;
using System;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// Draws the lines of text of fields that have no appearance stream.
/// </summary>
internal static class PdfFieldTextRenderer
{
    /// <summary>
    /// The padding of a box that is not small.
    /// </summary>
    public const float MaximumPadding = 2f;

    private const float PaddingFraction = 1f / 8f;

    /// <summary>
    /// Returns <paramref name="text"/> with a space in place of each line break.
    /// </summary>
    public static string JoinLines(string text) => text.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');

    /// <summary>
    /// Returns the text <paramref name="option"/> shows in one line.
    /// </summary>
    public static string GetOptionText(PdfChoiceFormFieldOption option) => JoinLines(option.DisplayText.DecodePdfString());

    /// <summary>
    /// Returns the area inside the padding of <paramref name="contentBox"/>, which is smaller in small boxes.
    /// </summary>
    public static PdfRectangle GetTextBox(in PdfRectangle contentBox)
    {
        float padding = Math.Min(MaximumPadding, Math.Min(contentBox.Width, contentBox.Height) * PaddingFraction);

        return contentBox.Inflate(-padding);
    }

    /// <summary>
    /// Returns options of one line in <paramref name="textBox"/>, as large as fits when the font size is 0 (auto size).
    /// </summary>
    public static PdfTextLayoutOptions CreateSingleLineOptions(PdfFieldTextStyle style, in PdfRectangle textBox, PdfTextAlignment alignment)
    {
        PdfTextLayoutOptions options = style.CreateLayoutOptions(alignment);
        options.MaximumWidth = textBox.Width;
        options.MaximumHeight = textBox.Height;
        options.WrapLines = false;

        if (style.State.TextState.FontSize == 0f)
        {
            options.FontSizeFit = PdfTextFontSizeFit.Fill;
        }

        return options;
    }

    /// <summary>
    /// Returns the top of <paramref name="layout"/> when it is vertically centered in <paramref name="textBox"/>.
    /// </summary>
    public static float GetCenteredTop(in PdfRectangle textBox, PdfTextLayout layout) => textBox.Bottom - ((textBox.Height - layout.Height) / 2f);

    /// <summary>
    /// Draws <paramref name="text"/> as one vertically centered line inside the padding of <paramref name="contentBox"/>.
    /// </summary>
    public static void DrawSingleLine(
        IPdfCommandProcessor processor,
        PdfFieldTextStyle style,
        string text,
        in PdfRectangle contentBox)
    {
        PdfRectangle textBox = GetTextBox(contentBox);
        PdfTextLayoutOptions options = CreateSingleLineOptions(style, textBox, style.Alignment);
        PdfTextLayout layout = style.CreateLayout(text, options);

        DrawLine(processor, style, layout, new PdfPoint(textBox.Left, GetCenteredTop(textBox, layout)));
    }

    /// <summary>
    /// Draws <paramref name="layout"/> of one line from <paramref name="origin"/>, its top-left corner. A line wider than
    /// the layout shows its beginning, whatever its alignment.
    /// </summary>
    public static void DrawLine(
        IPdfCommandProcessor processor,
        PdfFieldTextStyle style,
        PdfTextLayout layout,
        in PdfPoint origin)
    {
        float left = origin.X - Math.Min(layout.Lines[0].Left, 0f);

        style.DrawLayout(processor, layout, new PdfPoint(left, origin.Y));
    }
}
