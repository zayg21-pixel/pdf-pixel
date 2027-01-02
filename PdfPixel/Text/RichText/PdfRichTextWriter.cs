using System;
using System.Text;
using System.Xml;

namespace PdfPixel.Text.RichText;

/// <summary>
/// Writes rich text as the markup <see cref="PdfRichTextReader"/> reads.
/// </summary>
public static class PdfRichTextWriter
{
    private const char Space = ' ';
    private const char LineFeed = '\n';
    private const char CarriageReturn = '\r';
    private const char Tab = '\t';
    private const string XmlDeclaration = "<?xml version=\"1.0\"?>";
    private const string NamespaceAttribute = "xmlns";
    private const string XfaPrefix = "xfa";
    private const string SpecificationAttribute = "spec";
    private const string SpecificationVersion = "2.0.2";

    /// <summary>
    /// Returns the markup of <paramref name="richText"/>.
    /// </summary>
    /// <param name="richText">The text to write.</param>
    public static string Write(PdfRichText richText)
    {
        if (richText == null)
        {
            throw new ArgumentNullException(nameof(richText));
        }

        // XmlWriter would add the encoding of the string, UTF-16, to the declaration.
        StringBuilder builder = new(XmlDeclaration);
        XmlWriterSettings settings = new()
        {
            OmitXmlDeclaration = true,
            CheckCharacters = false
        };

        using (XmlWriter writer = XmlWriter.Create(builder, settings))
        {
            writer.WriteStartElement(PdfRichTextNames.BodyElement, PdfRichTextNames.XhtmlNamespace);
            writer.WriteAttributeString(NamespaceAttribute, XfaPrefix, ns: null, PdfRichTextNames.XfaNamespace);
            writer.WriteAttributeString(XfaPrefix, SpecificationAttribute, PdfRichTextNames.XfaNamespace, SpecificationVersion);

            int start = 0;

            for (int index = 0; index < richText.Paragraphs.Count; index++)
            {
                PdfRichTextParagraph paragraph = richText.Paragraphs[index];
                int end = start + paragraph.TextLength;
                bool hasSeparator = index < richText.Paragraphs.Count - 1;

                WriteParagraph(writer, richText, paragraph.Style, start, hasSeparator ? end - 1 : end);
                start = end;
            }

            writer.WriteEndElement();
        }

        return builder.ToString();
    }

    private static void WriteParagraph(XmlWriter writer, PdfRichText richText, PdfRichTextParagraphStyle style, int start, int end)
    {
        PdfRichTextStyleWriter styleWriter = new();
        styleWriter.AddParagraphStyle(style);

        // The height of an empty line comes from the style of the line break after it.
        if (start == end && end < richText.Text.Length)
        {
            styleWriter.AddStyle(richText.Styles[start]);
        }

        writer.WriteStartElement(PdfRichTextNames.ParagraphElement);
        WriteStyle(writer, styleWriter);

        int index = start;

        while (index < end)
        {
            bool isLineBreak = IsLineBreak(richText.Text[index]);
            int runEnd = isLineBreak ? GetLineBreakEnd(richText.Text, index, end) : GetRunEnd(richText, index, end);
            string text = richText.Text.Substring(index, runEnd - index);

            WriteRun(writer, text, richText.Styles[index]);

            // The last line break of a paragraph only ends its last line.
            if (isLineBreak && runEnd == end)
            {
                WriteRun(writer, text, richText.Styles[index]);
            }

            index = runEnd;
        }

        writer.WriteEndElement();
    }

    private static void WriteRun(XmlWriter writer, string text, PdfRichTextStyle style)
    {
        PdfRichTextStyleWriter styleWriter = new();
        styleWriter.AddStyle(style);
        bool isTabs = text[0] == Tab;

        if (isTabs)
        {
            styleWriter.AddTabCount(text.Length);
        }
        else if (IsSpaceRun(text))
        {
            styleWriter.AddSpaceRun();
        }

        string? scriptElement = GetScriptElement(style.Script);

        if (scriptElement != null)
        {
            writer.WriteStartElement(scriptElement);
        }

        writer.WriteStartElement(PdfRichTextNames.SpanElement);
        WriteStyle(writer, styleWriter);

        if (IsLineBreak(text[0]))
        {
            writer.WriteStartElement(PdfRichTextNames.LineBreakElement);
            writer.WriteEndElement();
        }
        else if (!isTabs)
        {
            writer.WriteString(text);
        }

        writer.WriteEndElement();

        if (scriptElement != null)
        {
            writer.WriteEndElement();
        }
    }

    private static void WriteStyle(XmlWriter writer, PdfRichTextStyleWriter styleWriter)
    {
        string styleText = styleWriter.ToString();

        if (styleText.Length > 0)
        {
            writer.WriteAttributeString(PdfRichTextNames.StyleAttribute, styleText);
        }
    }

    /// <summary>
    /// Returns the end of the characters from <paramref name="start"/> that go into one element: of one style, and either
    /// tabs, several spaces or other text.
    /// </summary>
    private static int GetRunEnd(PdfRichText richText, int start, int end)
    {
        string text = richText.Text;
        bool isTabs = text[start] == Tab;
        int index = start;

        while (index < end
            && richText.Styles[index] == richText.Styles[start]
            && !IsLineBreak(text[index])
            && (text[index] == Tab) == isTabs)
        {
            int spaceEnd = index;

            while (spaceEnd < end && text[spaceEnd] == Space && richText.Styles[spaceEnd] == richText.Styles[start])
            {
                spaceEnd++;
            }

            if (spaceEnd - index > 1)
            {
                return (index == start) ? spaceEnd : index;
            }

            index++;
        }

        return index;
    }

    private static string? GetScriptElement(PdfRichTextScript script)
    {
        return script switch
        {
            PdfRichTextScript.None => null,
            PdfRichTextScript.Subscript => PdfRichTextNames.SubscriptElement,
            PdfRichTextScript.Superscript => PdfRichTextNames.SuperscriptElement,
            _ => throw new ArgumentOutOfRangeException(nameof(script))
        };
    }

    private static int GetLineBreakEnd(string text, int index, int end)
    {
        bool isPair = text[index] == CarriageReturn && index + 1 < end && text[index + 1] == LineFeed;

        return isPair ? index + 2 : index + 1;
    }

    private static bool IsLineBreak(char character) => character is LineFeed or CarriageReturn;

    private static bool IsSpaceRun(string text) => text.Length > 1 && text[0] == Space && text[1] == Space;
}
