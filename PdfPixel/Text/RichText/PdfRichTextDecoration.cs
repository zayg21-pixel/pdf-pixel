using System;

namespace PdfPixel.Text.RichText;

/// <summary>
/// The lines drawn with a text.
/// </summary>
[Flags]
public enum PdfRichTextDecoration
{
    /// <summary>
    /// No lines.
    /// </summary>
    None = 0,

    /// <summary>
    /// A line under the text.
    /// </summary>
    Underline = 1 << 0,

    /// <summary>
    /// Two lines under the text.
    /// </summary>
    DoubleUnderline = 1 << 1,

    /// <summary>
    /// The lines under the text leave out the spaces.
    /// </summary>
    WordsOnly = 1 << 2,

    /// <summary>
    /// A line through the text.
    /// </summary>
    LineThrough = 1 << 3
}
