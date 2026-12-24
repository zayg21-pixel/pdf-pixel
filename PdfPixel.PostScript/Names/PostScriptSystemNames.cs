namespace PdfPixel.PostScript.Names;

/// <summary>
/// Names of the values in systemdict that are not operators.
/// </summary>
internal static class PostScriptSystemNames
{
    public const string True = "true";
    public const string False = "false";
    public const string Null = "null";

    public const string SystemDictionary = "systemdict";
    public const string GlobalDictionary = "globaldict";
    public const string SharedDictionary = "shareddict";
    public const string UserDictionary = "userdict";
    public const string StatusDictionary = "statusdict";

    public const string ErrorDictionary = "errordict";
    public const string ErrorRecord = "$error";
    public const string HandleError = "handleerror";

    public const string FontDirectory = "FontDirectory";
    public const string GlobalFontDirectory = "GlobalFontDirectory";
    public const string SharedFontDirectory = "SharedFontDirectory";
    public const string FindFont = "findfont";

    public const string PrintText = "=";
    public const string PrintSyntax = "==";
    public const string Stack = "stack";
    public const string Pstack = "pstack";

    public const string StandardEncoding = "StandardEncoding";
    public const string IsoLatin1Encoding = "ISOLatin1Encoding";

    public const string LanguageLevel = "languagelevel";
    public const string Version = "version";
    public const string Product = "product";
    public const string Revision = "revision";
    public const string SerialNumber = "serialnumber";
}
