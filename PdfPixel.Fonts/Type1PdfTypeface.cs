using Microsoft.Extensions.Logging;
using PdfPixel.Fonts.Cff;
using PdfPixel.Fonts.Encodings;
using PdfPixel.Fonts.Type1;
using PdfPixel.Geometry;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;

namespace PdfPixel.Fonts;

/// <summary>
/// An <see cref="IPdfTypeface"/> backed by a Type1 font program. Glyph 0 is <c>.notdef</c>, the others follow in
/// the order of the program's CharStrings dictionary; each glyph's outline and width are evaluated from its
/// charstring on demand.
/// </summary>
public sealed class Type1PdfTypeface : IPdfTypeface
{
    private const string FallbackFontName = "UnnamedFont";

    private readonly Type1CharStringEvaluator _evaluator;
    private readonly Dictionary<PdfFontString, byte[]> _charStrings;
    private readonly Dictionary<int, byte[]> _subrs;
    private readonly byte[]?[] _glyphCharStrings;
    private readonly PdfPath?[] _paths;
    private readonly float?[] _widths;
    private readonly PdfMatrix _matrix;

    /// <summary>
    /// Initializes a new instance of the <see cref="Type1PdfTypeface"/> class by parsing a Type1 font program.
    /// </summary>
    /// <param name="rawProgram">The raw Type1 font program.</param>
    /// <param name="loggerFactory">Logger factory used for structured diagnostics during parsing and evaluation.</param>
    /// <exception cref="System.IO.InvalidDataException">Invalid font data.</exception>
    public Type1PdfTypeface(in Type1RawFontProgram rawProgram, ILoggerFactory loggerFactory)
    {
        if (loggerFactory == null)
        {
            throw new ArgumentNullException(nameof(loggerFactory));
        }

        PostScriptDictionary fontDictionary = Type1FontProgramParser.Parse(rawProgram, loggerFactory);

        _evaluator = new Type1CharStringEvaluator(loggerFactory.CreateLogger<Type1CharStringEvaluator>());
        _charStrings = Type1FontDictionaryUtilities.GetCharStrings(fontDictionary);
        _subrs = Type1FontDictionaryUtilities.GetSubroutines(fontDictionary);

        float[] fontMatrix = Type1FontDictionaryUtilities.GetFontMatrix(fontDictionary) ?? [0.001f, 0f, 0f, 0.001f, 0f, 0f];
        _matrix = fontMatrix.GetMatrix() ?? PdfMatrix.CreateScale(CffTopDict.DefaultFontMatrixScale, CffTopDict.DefaultFontMatrixScale);

        List<byte[]?> glyphCharStrings = [];
        Dictionary<PdfFontString, ushort> nameToGid = [];
        AddGlyph(SingleByteEncodings.UndefinedCharacter, glyphCharStrings, nameToGid);

        foreach (PdfFontString glyphName in _charStrings.Keys)
        {
            if (glyphName != SingleByteEncodings.UndefinedCharacter)
            {
                AddGlyph(glyphName, glyphCharStrings, nameToGid);
            }
        }

        _glyphCharStrings = [.. glyphCharStrings];
        _paths = new PdfPath?[_glyphCharStrings.Length];
        _widths = new float?[_glyphCharStrings.Length];
        NameToGid = nameToGid;
        CodeToName = BuildCodeToName(Type1FontDictionaryUtilities.GetEncodingVector(fontDictionary));

        string fontName = Type1FontDictionaryUtilities.GetFontName(fontDictionary) ?? FallbackFontName;
        float[] fontBBox = Type1FontDictionaryUtilities.GetFontBBox(fontDictionary) ?? [0f, 0f, 0f, 0f];
        Metrics = BuildMetrics((PdfFontString)fontName, fontBBox, 1f / _matrix.ScaleX);
    }

    /// <summary>
    /// Gets the program's built-in code-to-glyph-name table (indexed 0-255), from its Encoding, or null when it has
    /// none.
    /// </summary>
    public PdfFontString[]? CodeToName { get; }

    /// <summary>
    /// Gets the glyph-name-to-GID table.
    /// </summary>
    public IReadOnlyDictionary<PdfFontString, ushort> NameToGid { get; }

    /// <inheritdoc/>
    public PdfFontMetrics Metrics { get; }

    /// <inheritdoc/>
    public bool IsGidExists(ushort gid) => gid < _glyphCharStrings.Length;

    /// <inheritdoc/>
    public float? GetWidth(ushort gid)
    {
        if (!IsGidExists(gid))
        {
            return null;
        }

        float? width = _widths[gid];

        if (width == null)
        {
            byte[]? charString = _glyphCharStrings[gid];
            width = 0f;

            if (charString != null)
            {
                width = _evaluator.EvaluateWidth(charString, _subrs, _charStrings);
            }

            _widths[gid] = width;
        }

        return width.Value / Metrics.UnitsPerEm;
    }

    /// <inheritdoc/>
    public PdfPath? GetPath(ushort gid)
    {
        if (!IsGidExists(gid))
        {
            return null;
        }

        PdfPath? path = _paths[gid];

        if (path == null)
        {
            byte[]? charString = _glyphCharStrings[gid];
            path = PdfPath.Empty;

            if (charString != null)
            {
                path = _evaluator.EvaluatePath(charString, _subrs, _charStrings, _matrix);
            }

            _paths[gid] = path;
        }

        return path;
    }

    /// <summary>
    /// Always returns null.
    /// </summary>
    public ushort? GetGid(string unicode) => null;

    private void AddGlyph(in PdfFontString glyphName, List<byte[]?> glyphCharStrings, Dictionary<PdfFontString, ushort> nameToGid)
    {
        nameToGid[glyphName] = (ushort)glyphCharStrings.Count;

        if (_charStrings.TryGetValue(glyphName, out byte[]? charString))
        {
            glyphCharStrings.Add(charString);
        }
        else
        {
            glyphCharStrings.Add(null);
        }
    }

    private static PdfFontString[]? BuildCodeToName(PdfFontString[]? encodingVector)
    {
        if (encodingVector == null || encodingVector.Length == 0)
        {
            return null;
        }

        var codeToName = new PdfFontString[256];
        for (int code = 0; code < encodingVector.Length && code < 256; code++)
        {
            codeToName[code] = encodingVector[code];
        }

        return codeToName;
    }

    private static PdfFontMetrics BuildMetrics(in PdfFontString fontName, float[] fontBBox, float unitsPerEm)
    {
        PdfFontMetrics metrics = new()
        {
            FontName = fontName,
            UnitsPerEm = unitsPerEm
        };

        if (fontBBox.Length == 4)
        {
            metrics.BoundingBox = new PdfRectangle(
                fontBBox[0] / unitsPerEm,
                fontBBox[1] / unitsPerEm,
                fontBBox[2] / unitsPerEm,
                fontBBox[3] / unitsPerEm);
            metrics.Ascent = fontBBox[3] / unitsPerEm;
            metrics.Descent = fontBBox[1] / unitsPerEm;
            metrics.LineHeight = metrics.Ascent - metrics.Descent;
        }

        return metrics;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
    }
}
