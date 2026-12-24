using PdfPixel.PostScript.Tokens;
using System.Globalization;

namespace PdfPixel.PostScript.Tokenization;

internal static class PostScriptNumberFormatter
{
    private const string Digits = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    public static string Format(PostScriptNumber number)
    {
        if (number is PostScriptInteger integer)
        {
            return integer.IntegerValue.ToString(CultureInfo.InvariantCulture);
        }

        string text = number.Number.ToString("R", CultureInfo.InvariantCulture);
        bool isReal = text.IndexOf('.') >= 0 || text.IndexOf('E') >= 0;

        return isReal ? text : text + ".0";
    }

    /// <summary>
    /// Returns the digits of an integer whose bits are taken as an unsigned number.
    /// </summary>
    public static string FormatRadix(int value, int radix)
    {
        uint remaining = unchecked((uint)value);
        string text = string.Empty;

        do
        {
            text = Digits[(int)(remaining % (uint)radix)] + text;
            remaining /= (uint)radix;
        }
        while (remaining > 0);

        return text;
    }
}
