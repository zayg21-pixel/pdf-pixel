namespace PdfPixel.Text.RichText;

/// <summary>
/// The names of XHTML elements, attributes and namespaces in rich text (XFA 3.3, chapter 27).
/// </summary>
internal static class PdfRichTextNames
{
    public const string HtmlElement = "html";
    public const string HeadElement = "head";
    public const string BodyElement = "body";
    public const string DivisionElement = "div";
    public const string ParagraphElement = "p";
    public const string LineBreakElement = "br";
    public const string SpanElement = "span";
    public const string BoldElement = "b";
    public const string ItalicElement = "i";
    public const string SubscriptElement = "sub";
    public const string SuperscriptElement = "sup";
    public const string OrderedListElement = "ol";
    public const string UnorderedListElement = "ul";
    public const string ListItemElement = "li";

    public const string StyleAttribute = "style";

    public const string XhtmlNamespace = "http://www.w3.org/1999/xhtml";
    public const string XfaNamespace = "http://www.xfa.org/schema/xfa-data/1.0/";
}
