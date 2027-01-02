using Microsoft.Extensions.Logging;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Xml;

namespace PdfPixel.Text.RichText;

/// <summary>
/// Reads rich text, a subset of XHTML (XFA 3.3, chapter 27): the contents of an annotation (/RC) and the value of a text
/// field (/RV).
/// </summary>
public sealed class PdfRichTextReader
{
    private const string DocumentTypeStart = "<!DOCTYPE";

    private readonly ILogger<PdfRichTextReader> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PdfRichTextReader"/> class.
    /// </summary>
    /// <param name="loggerFactory">The factory of the logger invalid markup is reported to.</param>
    public PdfRichTextReader(ILoggerFactory loggerFactory)
    {
        if (loggerFactory == null)
        {
            throw new ArgumentNullException(nameof(loggerFactory));
        }

        _logger = loggerFactory.CreateLogger<PdfRichTextReader>();
    }

    /// <summary>
    /// Reads <paramref name="source"/>. Elements and styles that are unknown are left out, but not the text inside them.
    /// When it is not valid XML or has no elements, it is the text itself.
    /// </summary>
    /// <param name="source">The markup.</param>
    /// <param name="defaultStyle">The style of text the markup does not style (/DS), or <see langword="null"/>.</param>
    public PdfRichText Read(string source, string? defaultStyle = null)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        try
        {
            PdfRichText? richText = ReadMarkup(source, CreateDefaultState(defaultStyle));

            if (richText != null)
            {
                return richText;
            }
        }
        catch (Exception exception) when (exception is XmlException or ArgumentException)
        {
            _logger.LogWarning(exception, "Rich text is not valid markup, and is used as plain text.");
        }

        return CreatePlainText(source, CreateDefaultState(defaultStyle));
    }

    /// <summary>
    /// Reads the rich text at <paramref name="key"/> with the default style of <paramref name="dictionary"/> (/DS).
    /// </summary>
    internal static PdfRichText? ReadEntry(PdfDictionary dictionary, in PdfString key)
    {
        PdfString? source = dictionary.GetObject(key)?.GetText();

        if (source == null)
        {
            return null;
        }

        PdfRichTextReader reader = new(dictionary.Document.LoggerFactory);

        return reader.Read(source.Value.DecodePdfString(), dictionary.GetString(PdfTokens.DSKey)?.DecodePdfString());
    }

    private static PdfRichText? ReadMarkup(string source, PdfRichTextElementState defaultState)
    {
        // Only character references can add a carriage return after this.
        string markup = source.TrimStart().Replace("\r\n", "\n").Replace('\r', '\n');

        using XmlTextReader reader = CreateXmlReader(markup);
        PdfRichTextBuilder builder = new();
        Stack<PdfRichTextElementState> states = [];
        states.Push(defaultState);
        var hasElements = false;
        bool hasNode = reader.Read();

        while (hasNode)
        {
            PdfRichTextElementState state = states.Peek();
            var isSkipped = false;

            switch (reader.NodeType)
            {
                case XmlNodeType.Element:
                {
                    hasElements = true;
                    string name = GetLocalName(reader);
                    PdfRichTextElementState elementState = StartElement(name, reader.GetAttribute(PdfRichTextNames.StyleAttribute), state, builder);
                    isSkipped = name == PdfRichTextNames.HeadElement || IsTab(name, elementState);

                    if (reader.IsEmptyElement)
                    {
                        EndElement(name, elementState, builder);
                    }
                    else if (!isSkipped)
                    {
                        states.Push(elementState);
                    }

                    break;
                }
                case XmlNodeType.EndElement:
                {
                    EndElement(GetLocalName(reader), states.Pop(), builder);
                    break;
                }
                case XmlNodeType.EntityReference:
                {
                    builder.AppendText(WebUtility.HtmlDecode($"&{reader.Name};"), state);
                    break;
                }
                case XmlNodeType.Text:
                case XmlNodeType.CDATA:
                case XmlNodeType.Whitespace:
                case XmlNodeType.SignificantWhitespace:
                {
                    builder.AppendText(reader.Value, state);
                    break;
                }
            }

            if (isSkipped)
            {
                reader.Skip();
                hasNode = !reader.EOF;
            }
            else
            {
                hasNode = reader.Read();
            }
        }

        return hasElements ? builder.Build(source, defaultState) : null;
    }

    private static XmlTextReader CreateXmlReader(string markup)
    {
        // A fragment can have several root elements but no document type.
        XmlTextReader reader = (markup.Contains(DocumentTypeStart))
            ? new XmlTextReader(new StringReader(markup))
            : new XmlTextReader(markup, XmlNodeType.Element, context: null);

        reader.Namespaces = false;
        reader.Normalization = false;
        reader.EntityHandling = EntityHandling.ExpandCharEntities;
        reader.DtdProcessing = DtdProcessing.Ignore;
        reader.XmlResolver = null;

        return reader;
    }

    private static PdfRichTextElementState StartElement(string name, string? styleText, PdfRichTextElementState parentState, PdfRichTextBuilder builder)
    {
        bool isBlock = IsParagraph(name) || IsContainer(name);

        // Acrobat writes styles of the paragraph, such as text-align, on the spans inside it.
        PdfRichTextParagraphStyle? openParagraphStyle = isBlock ? null : builder.ParagraphStyle;
        PdfRichTextElementState state = new(parentState.Style.Clone(), openParagraphStyle ?? parentState.ParagraphStyle.Clone());

        switch (name)
        {
            case PdfRichTextNames.BoldElement:
            {
                state.Style.FontWeight = PdfSubstitutionInfo.BoldWeight;
                break;
            }
            case PdfRichTextNames.ItalicElement:
            {
                state.Style.IsItalic = true;
                break;
            }
            case PdfRichTextNames.SubscriptElement:
            {
                state.Style.Script = PdfRichTextScript.Subscript;
                break;
            }
            case PdfRichTextNames.SuperscriptElement:
            {
                state.Style.Script = PdfRichTextScript.Superscript;
                break;
            }
        }

        if (styleText != null)
        {
            PdfRichTextStyleReader.Apply(styleText, state);
        }

        if (IsParagraph(name))
        {
            builder.StartParagraph(state.ParagraphStyle);
        }
        else if (IsContainer(name))
        {
            builder.CloseParagraph();
        }
        else if (name == PdfRichTextNames.LineBreakElement)
        {
            builder.AppendLineBreak(state);
        }
        else if (IsTab(name, state))
        {
            builder.AppendTabs(state);
        }

        return state;
    }

    private static void EndElement(string name, PdfRichTextElementState state, PdfRichTextBuilder builder)
    {
        if (IsParagraph(name))
        {
            builder.EndParagraph(state.Style);
        }
        else if (IsContainer(name))
        {
            builder.CloseParagraph();
        }
    }

    private static PdfRichTextElementState CreateDefaultState(string? defaultStyle)
    {
        PdfRichTextElementState state = new(new PdfRichTextStyle(), new PdfRichTextParagraphStyle());

        if (defaultStyle != null)
        {
            PdfRichTextStyleReader.Apply(defaultStyle, state);
        }

        return state;
    }

    private static PdfRichText CreatePlainText(string source, PdfRichTextElementState state)
    {
        PdfRichTextStyle[] styles = Enumerable.Repeat(state.Style, source.Length).ToArray();
        PdfRichTextParagraph[] paragraphs = [new PdfRichTextParagraph(source.Length, state.ParagraphStyle)];

        return new PdfRichText(source, hasMarkup: false, source, styles, paragraphs);
    }

    private static string GetLocalName(XmlTextReader reader)
    {
        string name = reader.Name;

        return name.Substring(name.IndexOf(':') + 1);
    }

    private static bool IsTab(string name, PdfRichTextElementState state) => name == PdfRichTextNames.SpanElement && state.TabCount > 0;

    private static bool IsParagraph(string name) => name is PdfRichTextNames.ParagraphElement or PdfRichTextNames.ListItemElement;

    private static bool IsContainer(string name)
    {
        return name is PdfRichTextNames.HtmlElement
            or PdfRichTextNames.BodyElement
            or PdfRichTextNames.DivisionElement
            or PdfRichTextNames.OrderedListElement
            or PdfRichTextNames.UnorderedListElement;
    }
}
