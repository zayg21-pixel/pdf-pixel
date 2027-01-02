using PdfPixel.Color;
using PdfPixel.Text.Layout;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PdfPixel.Text.RichText;

/// <summary>
/// Collects the CSS properties of a style attribute, as <see cref="PdfRichTextStyleReader"/> reads them.
/// </summary>
internal sealed class PdfRichTextStyleWriter
{
    private readonly List<string> _declarations = [];

    public void AddStyle(PdfRichTextStyle style)
    {
        if (style.FontFamily != null)
        {
            Add(PdfRichTextStyleNames.FontFamily, GetFontFamily(style.FontFamily));
        }

        AddLength(PdfRichTextStyleNames.FontSize, style.FontSize);

        if (style.FontWeight != null)
        {
            Add(PdfRichTextStyleNames.FontWeight, style.FontWeight.Value.ToString(CultureInfo.InvariantCulture));
        }

        if (style.IsItalic != null)
        {
            Add(PdfRichTextStyleNames.FontStyle, (style.IsItalic.Value) ? PdfRichTextStyleNames.Italic : PdfRichTextStyleNames.Normal);
        }

        if (style.Color != null)
        {
            Add(PdfRichTextStyleNames.Color, GetColor(style.Color.Value));
        }

        if (style.Decoration != PdfTextDecoration.None)
        {
            Add(PdfRichTextStyleNames.TextDecoration, GetDecoration(style.Decoration));
        }

        AddDistance(PdfRichTextStyleNames.VerticalAlign, style.Rise);
    }

    public void AddParagraphStyle(PdfRichTextParagraphStyle style)
    {
        if (style.Alignment != null)
        {
            Add(PdfRichTextStyleNames.TextAlign, GetAlignment(style.Alignment.Value, style.Justification));
        }

        AddLength(PdfRichTextStyleNames.LineHeight, style.LineHeight);
        AddDistance(PdfRichTextStyleNames.MarginLeft, style.LeftMargin);
        AddDistance(PdfRichTextStyleNames.MarginRight, style.RightMargin);
        AddDistance(PdfRichTextStyleNames.MarginTop, style.SpaceBefore);
        AddDistance(PdfRichTextStyleNames.MarginBottom, style.SpaceAfter);
        AddDistance(PdfRichTextStyleNames.TextIndent, style.FirstLineIndent);
        AddLength(PdfRichTextStyleNames.TabInterval, style.TabInterval);

        if (style.TabStops.Count > 0)
        {
            Add(PdfRichTextStyleNames.TabStops, string.Join(" ", style.TabStops.Select(GetTabStop)));
        }
    }

    public void AddTabCount(int count) => Add(PdfRichTextStyleNames.XfaTabCount, count.ToString(CultureInfo.InvariantCulture));

    public void AddSpaceRun() => Add(PdfRichTextStyleNames.XfaSpaceRun, PdfRichTextStyleNames.Yes);

    /// <summary>
    /// Returns the value of the style attribute, empty when no properties were added.
    /// </summary>
    public override string ToString() => string.Join(";", _declarations);

    private void AddDistance(string name, float distance)
    {
        if (distance != 0f)
        {
            AddLength(name, distance);
        }
    }

    private void AddLength(string name, float? length)
    {
        if (length != null)
        {
            Add(name, GetLength(length.Value));
        }
    }

    private void Add(string name, string value) => _declarations.Add($"{name}:{value}");

    private static string GetLength(float length) => length.ToString("0.####", CultureInfo.InvariantCulture) + "pt";

    private static string GetFontFamily(string family)
    {
        // Neither can be written in quotes without escaping, which the reader does not support.
        string name = family.Replace("\\", string.Empty).Replace("\"", string.Empty);

        return (name.All(char.IsLetterOrDigit)) ? name : $"\"{name}\"";
    }

    private static string GetColor(in PdfColor color)
    {
        ReadOnlySpan<float> components = color.Components.Span;

        return $"#{GetColorByte(components[0]):X2}{GetColorByte(components[1]):X2}{GetColorByte(components[2]):X2}";
    }

    private static byte GetColorByte(float component) => (byte)MathF.Round(component * byte.MaxValue);

    private static string GetDecoration(PdfTextDecoration decoration)
    {
        List<string> parts = [];
        bool isDouble = (decoration & PdfTextDecoration.DoubleUnderline) != 0;
        bool isWordsOnly = (decoration & PdfTextDecoration.WordsOnly) != 0;

        if (isDouble)
        {
            parts.Add(PdfRichTextStyleNames.Double);
        }

        if (isWordsOnly)
        {
            parts.Add(PdfRichTextStyleNames.Word);
        }

        if (!isDouble && !isWordsOnly && (decoration & PdfTextDecoration.Underline) != 0)
        {
            parts.Add(PdfRichTextStyleNames.Underline);
        }

        if ((decoration & PdfTextDecoration.LineThrough) != 0)
        {
            parts.Add(PdfRichTextStyleNames.LineThrough);
        }

        return string.Join(" ", parts);
    }

    private static string GetAlignment(PdfTextAlignment alignment, PdfTextJustification justification)
    {
        return justification switch
        {
            PdfTextJustification.AllButLastLine => PdfRichTextStyleNames.Justify,
            PdfTextJustification.AllLines => PdfRichTextStyleNames.JustifyAll,
            PdfTextJustification.None => alignment switch
            {
                PdfTextAlignment.Left => PdfRichTextStyleNames.Left,
                PdfTextAlignment.Centered => PdfRichTextStyleNames.Center,
                PdfTextAlignment.Right => PdfRichTextStyleNames.Right,
                _ => throw new ArgumentOutOfRangeException(nameof(alignment))
            },
            _ => throw new ArgumentOutOfRangeException(nameof(justification))
        };
    }

    private static string GetTabStop(PdfTextTabStop tabStop)
    {
        string alignment = tabStop.Alignment switch
        {
            PdfTextTabAlignment.Left => PdfRichTextStyleNames.Left,
            PdfTextTabAlignment.Centered => PdfRichTextStyleNames.Center,
            PdfTextTabAlignment.Right => PdfRichTextStyleNames.Right,
            PdfTextTabAlignment.Decimal => PdfRichTextStyleNames.Decimal,
            _ => throw new ArgumentOutOfRangeException(nameof(tabStop))
        };

        return $"{alignment} {GetLength(tabStop.Position)}";
    }
}
