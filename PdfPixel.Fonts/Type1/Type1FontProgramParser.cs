using Microsoft.Extensions.Logging;
using PdfPixel.Fonts.Encodings;
using PdfPixel.PostScript;
using PdfPixel.PostScript.Tokens;
using System;
using System.IO;
using System.Linq;

namespace PdfPixel.Fonts.Type1;

/// <summary>
/// Parses a Type1 font program embedded in a PDF into its font dictionary.
/// </summary>
public static class Type1FontProgramParser
{
    /// <summary>
    /// Parses a raw Type1 font program into its font dictionary.
    /// </summary>
    /// <param name="rawProgram">The raw Type1 font program, either PFA-style or (spec violation, but
    /// tolerated) PFB-wrapped. Its lengths are not used: the program itself tells where its parts end.</param>
    /// <param name="loggerFactory">Logger factory for PostScript evaluation diagnostics.</param>
    /// <returns>The font dictionary the program defines.</returns>
    /// <exception cref="InvalidDataException">Invalid font data.</exception>
    public static PostScriptDictionary Parse(in Type1RawFontProgram rawProgram, ILoggerFactory loggerFactory)
    {
        if (rawProgram.Data.IsEmpty)
        {
            throw new InvalidDataException("Empty Type1 font stream.");
        }

        PostScriptEvaluator evaluator = new(loggerFactory.CreateLogger<PostScriptEvaluator>());
        PostScriptDictionary fontDirectory = new();

        evaluator.SetSystemValue(Type1FontDictionaryUtilities.FontDirectoryKey, fontDirectory, isGlobal: false);
        evaluator.SetSystemValue(Type1FontDictionaryUtilities.StandardEncodingName, Type1FontDictionaryUtilities.GetEncodingArray(PdfFontEncoding.StandardEncoding), isGlobal: true);
        evaluator.SetSystemValue(Type1FontDictionaryUtilities.MacRomanEncodingName, Type1FontDictionaryUtilities.GetEncodingArray(PdfFontEncoding.MacRomanEncoding), isGlobal: true);
        evaluator.SetSystemValue(Type1FontDictionaryUtilities.MacExpertEncodingName, Type1FontDictionaryUtilities.GetEncodingArray(PdfFontEncoding.MacExpertEncoding), isGlobal: true);
        evaluator.SetSystemValue(Type1FontDictionaryUtilities.WinAnsiEncodingName, Type1FontDictionaryUtilities.GetEncodingArray(PdfFontEncoding.WinAnsiEncoding), isGlobal: true);

        ReadOnlyMemory<byte> program = (Type1PfbSegmentReader.IsPfb(rawProgram.Data.Span))
            ? Type1PfbSegmentReader.ExtractSegments(rawProgram.Data.Span)
            : rawProgram.Data;

        evaluator.Evaluate(new PostScriptFile(program));

        PostScriptDictionary? fontResources = evaluator.GetResourceCategory(PostScriptEvaluator.FontResourceCategory);
        PostScriptDictionary? fontDictionary = fontResources?.Entries.FirstOrDefault().Value as PostScriptDictionary ?? fontDirectory.Entries.Values.OfType<PostScriptDictionary>().LastOrDefault();

        if (fontDictionary == null)
        {
            throw new InvalidDataException("The Type1 font program defines no font.");
        }

        return fontDictionary;
    }
}
