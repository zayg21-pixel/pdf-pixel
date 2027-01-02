using PdfPixel.Color;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Text.Layout;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PdfPixel.Text.RichText;

/// <summary>
/// Reads the style attribute of an element and the default style string (/DS). Properties and values that are unknown or
/// invalid are left out one by one.
/// </summary>
internal static class PdfRichTextStyleReader
{
    private const int MinimumWeight = 100;
    private const int MaximumWeight = 900;
    private const int MaximumTabCount = 100;
    private const float PointsPerInch = 72f;
    private const float MillimetersPerInch = 25.4f;
    private const string LeaderPrefix = "leader";
    private const string RgbPrefix = "rgb(";

    private static readonly Dictionary<string, bool> ItalicKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        [PdfRichTextStyleNames.Normal] = false,
        [PdfRichTextStyleNames.Italic] = true,
        [PdfRichTextStyleNames.Oblique] = true
    };

    private static readonly Dictionary<string, PdfRichTextDecoration> Decorations = new(StringComparer.OrdinalIgnoreCase)
    {
        [PdfRichTextStyleNames.None] = PdfRichTextDecoration.None,
        [PdfRichTextStyleNames.Underline] = PdfRichTextDecoration.Underline,
        [PdfRichTextStyleNames.Double] = PdfRichTextDecoration.DoubleUnderline,
        [PdfRichTextStyleNames.Word] = PdfRichTextDecoration.WordsOnly,
        [PdfRichTextStyleNames.LineThrough] = PdfRichTextDecoration.LineThrough
    };

    private static readonly Dictionary<string, PdfTextAlignment> Alignments = new(StringComparer.OrdinalIgnoreCase)
    {
        [PdfRichTextStyleNames.Left] = PdfTextAlignment.Left,
        [PdfRichTextStyleNames.Center] = PdfTextAlignment.Centered,
        [PdfRichTextStyleNames.Right] = PdfTextAlignment.Right,
        [PdfRichTextStyleNames.Justify] = PdfTextAlignment.Left,
        [PdfRichTextStyleNames.JustifyAll] = PdfTextAlignment.Left
    };

    private static readonly Dictionary<string, PdfTextJustification> Justifications = new(StringComparer.OrdinalIgnoreCase)
    {
        [PdfRichTextStyleNames.Justify] = PdfTextJustification.AllButLastLine,
        [PdfRichTextStyleNames.JustifyAll] = PdfTextJustification.AllLines
    };

    private static readonly Dictionary<string, PdfTextTabAlignment> TabAlignments = new(StringComparer.OrdinalIgnoreCase)
    {
        [PdfRichTextStyleNames.Left] = PdfTextTabAlignment.Left,
        [PdfRichTextStyleNames.After] = PdfTextTabAlignment.Left,
        [PdfRichTextStyleNames.Right] = PdfTextTabAlignment.Right,
        [PdfRichTextStyleNames.Before] = PdfTextTabAlignment.Right,
        [PdfRichTextStyleNames.Center] = PdfTextTabAlignment.Centered,
        [PdfRichTextStyleNames.Decimal] = PdfTextTabAlignment.Decimal
    };

    /// <summary>
    /// Points in each unit of measurement (XFA 3.3, "Measurements"). A measurement without one is in inches.
    /// </summary>
    private static readonly Dictionary<string, float> Units = new(StringComparer.OrdinalIgnoreCase)
    {
        [string.Empty] = PointsPerInch,
        ["in"] = PointsPerInch,
        ["pt"] = 1f,
        ["cm"] = PointsPerInch * 10f / MillimetersPerInch,
        ["mm"] = PointsPerInch / MillimetersPerInch
    };

    /// <summary>
    /// Changes <paramref name="state"/> by the properties in <paramref name="styleText"/>.
    /// </summary>
    public static void Apply(string styleText, PdfRichTextElementState state)
    {
        foreach (string declaration in Split(styleText, IsDeclarationSeparator))
        {
            int colonIndex = declaration.IndexOf(':');

            if (colonIndex > 0)
            {
                string name = declaration.Substring(0, colonIndex).Trim();
                string value = declaration.Substring(colonIndex + 1).Trim();

                ApplyProperty(name, value, state);
            }
        }
    }

    private static void ApplyProperty(string name, string value, PdfRichTextElementState state)
    {
        PdfRichTextStyle style = state.Style;
        PdfRichTextParagraphStyle paragraphStyle = state.ParagraphStyle;

        switch (name)
        {
            case PdfRichTextStyleNames.Font:
            {
                ApplyFont(value, state);
                break;
            }
            case PdfRichTextStyleNames.FontFamily:
            {
                style.FontFamily = ReadFontFamily(value) ?? style.FontFamily;
                break;
            }
            case PdfRichTextStyleNames.FontSize:
            {
                style.FontSize = ReadFontSize(value) ?? style.FontSize;
                break;
            }
            case PdfRichTextStyleNames.FontStyle:
            {
                style.IsItalic = ReadItalic(value) ?? style.IsItalic;
                break;
            }
            case PdfRichTextStyleNames.FontWeight:
            {
                style.FontWeight = ReadWeight(value) ?? style.FontWeight;
                break;
            }
            case PdfRichTextStyleNames.Color:
            {
                style.Color = ReadColor(value) ?? style.Color;
                break;
            }
            case PdfRichTextStyleNames.TextDecoration:
            {
                style.Decoration = ReadDecoration(value) ?? style.Decoration;
                break;
            }
            case PdfRichTextStyleNames.VerticalAlign:
            {
                style.Rise = (IsKeyword(value, PdfRichTextStyleNames.Baseline)) ? 0f : ReadLength(value) ?? style.Rise;
                break;
            }
            case PdfRichTextStyleNames.TextAlign:
            {
                ApplyAlignment(value, paragraphStyle);
                break;
            }
            case PdfRichTextStyleNames.TextIndent:
            {
                paragraphStyle.FirstLineIndent = ReadLength(value) ?? paragraphStyle.FirstLineIndent;
                break;
            }
            case PdfRichTextStyleNames.LineHeight:
            {
                paragraphStyle.LineHeight = ReadLineHeight(value);
                break;
            }
            case PdfRichTextStyleNames.Margin:
            {
                ApplyMargin(value, paragraphStyle);
                break;
            }
            case PdfRichTextStyleNames.MarginLeft:
            {
                paragraphStyle.LeftMargin = ReadLength(value) ?? paragraphStyle.LeftMargin;
                break;
            }
            case PdfRichTextStyleNames.MarginRight:
            {
                paragraphStyle.RightMargin = ReadLength(value) ?? paragraphStyle.RightMargin;
                break;
            }
            case PdfRichTextStyleNames.MarginTop:
            {
                paragraphStyle.SpaceBefore = ReadLength(value) ?? paragraphStyle.SpaceBefore;
                break;
            }
            case PdfRichTextStyleNames.MarginBottom:
            {
                paragraphStyle.SpaceAfter = ReadLength(value) ?? paragraphStyle.SpaceAfter;
                break;
            }
            case PdfRichTextStyleNames.TabInterval:
            {
                float? interval = ReadLength(value);
                paragraphStyle.TabInterval = (interval > 0f) ? interval : paragraphStyle.TabInterval;
                break;
            }
            case PdfRichTextStyleNames.TabStops:
            case PdfRichTextStyleNames.XfaTabStops:
            {
                paragraphStyle.TabStops = ReadTabStops(value);
                break;
            }
            case PdfRichTextStyleNames.XfaTabCount:
            {
                if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int count))
                {
                    state.TabCount = Math.Min(count, MaximumTabCount);
                }

                break;
            }
        }
    }

    /// <summary>
    /// Reads the font property. Acrobat writes the family before the size, CSS after it; both are read.
    /// </summary>
    private static void ApplyFont(string value, PdfRichTextElementState state)
    {
        int? weight = null;
        bool? isItalic = null;
        float? lineHeight = null;
        float? fontSize = null;
        var hasSize = false;
        List<string> familyParts = [];

        foreach (string part in Split(value, char.IsWhiteSpace))
        {
            int slashIndex = part.IndexOf('/');
            string sizePart = (slashIndex > 0) ? part.Substring(0, slashIndex) : part;

            if (IsKeyword(part, PdfRichTextStyleNames.Normal))
            {
                continue;
            }

            if (weight == null && ReadWeight(part) != null)
            {
                weight = ReadWeight(part);
            }
            else if (isItalic == null && ReadItalic(part) != null)
            {
                isItalic = ReadItalic(part);
            }
            else if (!hasSize && ReadLength(sizePart) != null)
            {
                hasSize = true;
                fontSize = ReadFontSize(sizePart);
                lineHeight = (slashIndex > 0) ? ReadLineHeight(part.Substring(slashIndex + 1)) : null;
            }
            else
            {
                familyParts.Add(part);
            }
        }

        string? fontFamily = ReadFontFamily(string.Join(" ", familyParts));

        if (!hasSize && fontFamily == null)
        {
            return;
        }

        state.Style.FontFamily = fontFamily ?? state.Style.FontFamily;
        state.Style.FontSize = fontSize ?? state.Style.FontSize;
        state.Style.FontWeight = weight ?? PdfSubstitutionInfo.NormalWeight;
        state.Style.IsItalic = isItalic ?? false;
        state.ParagraphStyle.LineHeight = lineHeight;
    }

    private static void ApplyAlignment(string value, PdfRichTextParagraphStyle style)
    {
        if (Alignments.TryGetValue(value, out PdfTextAlignment alignment))
        {
            style.Alignment = alignment;
            style.Justification = (Justifications.TryGetValue(value, out PdfTextJustification justification))
                ? justification
                : PdfTextJustification.None;
        }
    }

    /// <summary>
    /// Reads one to four margins: top, right, bottom and left. A missing one is the same as the opposite one.
    /// </summary>
    private static void ApplyMargin(string value, PdfRichTextParagraphStyle style)
    {
        List<float> margins = [];

        foreach (string part in Split(value, char.IsWhiteSpace))
        {
            float? margin = ReadLength(part);

            if (margin == null)
            {
                return;
            }

            margins.Add(margin.Value);
        }

        if (margins.Count == 0 || margins.Count > 4)
        {
            return;
        }

        float top = margins[0];
        float right = (margins.Count > 1) ? margins[1] : top;

        style.SpaceBefore = top;
        style.RightMargin = right;
        style.SpaceAfter = (margins.Count > 2) ? margins[2] : top;
        style.LeftMargin = (margins.Count > 3) ? margins[3] : right;
    }

    private static string? ReadFontFamily(string value)
    {
        List<string> families = Split(value, IsListSeparator);

        if (families.Count == 0)
        {
            return null;
        }

        string family = families[0].Trim().Trim('"', '\'').Trim();

        return (family.Length > 0) ? family : null;
    }

    private static float? ReadFontSize(string value)
    {
        float? size = ReadLength(value);

        return (size > 0f) ? size : null;
    }

    private static float? ReadLineHeight(string value)
    {
        float? lineHeight = ReadLength(value);

        return (lineHeight > 0f) ? lineHeight : null;
    }

    private static bool? ReadItalic(string value) => (ItalicKeywords.TryGetValue(value, out bool isItalic)) ? isItalic : null;

    private static int? ReadWeight(string value)
    {
        if (IsKeyword(value, PdfRichTextStyleNames.Normal))
        {
            return PdfSubstitutionInfo.NormalWeight;
        }

        if (IsKeyword(value, PdfRichTextStyleNames.Bold))
        {
            return PdfSubstitutionInfo.BoldWeight;
        }

        bool isWeight = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int weight)
            && weight >= MinimumWeight
            && weight <= MaximumWeight;

        return isWeight ? weight : null;
    }

    private static PdfRichTextDecoration? ReadDecoration(string value)
    {
        var decoration = PdfRichTextDecoration.None;

        foreach (string part in Split(value, char.IsWhiteSpace))
        {
            if (!Decorations.TryGetValue(part, out PdfRichTextDecoration line))
            {
                return null;
            }

            decoration |= line;
        }

        bool hasUnderline = (decoration & (PdfRichTextDecoration.Underline | PdfRichTextDecoration.DoubleUnderline)) != 0;

        if ((decoration & PdfRichTextDecoration.WordsOnly) != 0 && !hasUnderline)
        {
            decoration |= PdfRichTextDecoration.Underline;
        }

        return decoration;
    }

    private static PdfColor? ReadColor(string value)
    {
        if (value.Length == 0)
        {
            return null;
        }

        if (value[0] == '#')
        {
            return ReadHexadecimalColor(value.Substring(1));
        }

        if (value.StartsWith(RgbPrefix, StringComparison.OrdinalIgnoreCase) && value[value.Length - 1] == ')')
        {
            return ReadDecimalColor(value.Substring(RgbPrefix.Length, value.Length - RgbPrefix.Length - 1));
        }

        return null;
    }

    private static PdfColor? ReadHexadecimalColor(string digits)
    {
        string allDigits = digits;

        if (digits.Length == 3)
        {
            allDigits = string.Concat(new string(digits[0], 2), new string(digits[1], 2), new string(digits[2], 2));
        }

        if (allDigits.Length != 6 || !int.TryParse(allDigits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int color))
        {
            return null;
        }

        return CreateColor((color >> 16) & 0xFF, (color >> 8) & 0xFF, color & 0xFF);
    }

    private static PdfColor? ReadDecimalColor(string value)
    {
        string[] parts = value.Split(',');

        if (parts.Length != 3
            || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int red)
            || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int green)
            || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int blue))
        {
            return null;
        }

        return CreateColor(red, green, blue);
    }

    private static PdfColor CreateColor(int red, int green, int blue) => new([GetComponent(red), GetComponent(green), GetComponent(blue)]);

    private static float GetComponent(int value) => Math.Min(Math.Max(value, 0), byte.MaxValue) / (float)byte.MaxValue;

    private static List<PdfTextTabStop> ReadTabStops(string value)
    {
        List<PdfTextTabStop> tabStops = [];
        var alignment = PdfTextTabAlignment.Left;

        foreach (string part in Split(value, char.IsWhiteSpace))
        {
            if (part.StartsWith(LeaderPrefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            float? position = ReadLength(part);

            if (position != null)
            {
                tabStops.Add(new PdfTextTabStop(position.Value, alignment));
                alignment = PdfTextTabAlignment.Left;
            }
            else if (TabAlignments.TryGetValue(part, out PdfTextTabAlignment partAlignment))
            {
                alignment = partAlignment;
            }
        }

        return tabStops;
    }

    /// <summary>
    /// Returns a measurement in points.
    /// </summary>
    private static float? ReadLength(string value)
    {
        int unitStart = value.Length;

        while (unitStart > 0 && char.IsLetter(value[unitStart - 1]))
        {
            unitStart--;
        }

        const NumberStyles NumberStyle = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowTrailingWhite;
        string numberText = value.Substring(0, unitStart);

        if (!Units.TryGetValue(value.Substring(unitStart), out float pointsPerUnit)
            || !float.TryParse(numberText, NumberStyle, CultureInfo.InvariantCulture, out float number)
            || float.IsInfinity(number))
        {
            return null;
        }

        return number * pointsPerUnit;
    }

    /// <summary>
    /// Returns the parts of <paramref name="value"/> that are not empty, without splitting inside quotes or brackets.
    /// </summary>
    private static List<string> Split(string value, Func<char, bool> isSeparator)
    {
        List<string> parts = [];
        int partStart = 0;
        int bracketDepth = 0;
        char? quote = null;

        for (int index = 0; index <= value.Length; index++)
        {
            bool isEnd = index == value.Length;

            if (!isEnd)
            {
                char character = value[index];

                if (quote != null)
                {
                    quote = (character == quote) ? null : quote;
                    continue;
                }

                if (character is '"' or '\'')
                {
                    quote = character;
                    continue;
                }

                if (character == '(')
                {
                    bracketDepth++;
                }
                else if (character == ')')
                {
                    bracketDepth--;
                }

                if (bracketDepth > 0 || !isSeparator(character))
                {
                    continue;
                }
            }

            if (index > partStart)
            {
                parts.Add(value.Substring(partStart, index - partStart));
            }

            partStart = index + 1;
        }

        return parts;
    }

    private static bool IsDeclarationSeparator(char character) => character == ';';

    private static bool IsListSeparator(char character) => character == ',';

    private static bool IsKeyword(string value, string keyword) => string.Equals(value, keyword, StringComparison.OrdinalIgnoreCase);
}
