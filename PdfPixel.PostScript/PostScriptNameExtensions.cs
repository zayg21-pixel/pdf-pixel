using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

/// <summary>
/// Conversion of enums whose members are spelled as names in PostScript.
/// </summary>
public static class PostScriptNameExtensions
{
    /// <summary>
    /// Returns the literal name of an enum member.
    /// </summary>
    /// <param name="member">The enum member.</param>
    public static PostScriptLiteralName ToLiteralName<TEnum>(this TEnum member)
        where TEnum : struct, Enum
    {
        return new(member.ToString());
    }
}
