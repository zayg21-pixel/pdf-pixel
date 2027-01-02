using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PdfPixel.Fonts.Cff;
using PdfPixel.Geometry;
using System;

namespace PdfPixel.Fonts;

/// <summary>
/// An <see cref="IPdfTypeface"/> backed by a bare CFF font program.
/// </summary>
public sealed class CffPdfTypeface : IPdfTypeface
{
    // Default values of the Top DICT operators.
    private const float DefaultUnderlinePosition = -100f;
    private const float DefaultUnderlineThickness = 50f;

    private static readonly CffCharStringEvaluator PathEvaluator = new(NullLogger<CffCharStringEvaluator>.Instance);

    private readonly CffFont _font;
    private readonly ReadOnlyFontStream _fontStream;

    /// <summary>
    /// Initializes a new instance of the <see cref="CffPdfTypeface"/> class by parsing the CFF font program
    /// <paramref name="fontStream"/> holds. Takes ownership of <paramref name="fontStream"/>, which glyphs are
    /// read from on demand; it is disposed together with this instance.
    /// </summary>
    /// <param name="fontStream">The stream holding the CFF font program.</param>
    /// <param name="loggerFactory">Logger factory used for structured diagnostics during parsing.</param>
    public CffPdfTypeface(ReadOnlyFontStream fontStream, ILoggerFactory loggerFactory)
        : this(fontStream, ParseTypeface(fontStream, loggerFactory))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CffPdfTypeface"/> class from a CFF typeface already parsed
    /// from <paramref name="fontStream"/>. Takes ownership of <paramref name="fontStream"/>, which glyphs are
    /// read from on demand; it is disposed together with this instance.
    /// </summary>
    /// <param name="fontStream">The stream <paramref name="typeface"/> was read from.</param>
    /// <param name="typeface">The parsed CFF typeface. Must contain at least one font.</param>
    public CffPdfTypeface(ReadOnlyFontStream fontStream, CffTypeface typeface)
    {
        if (fontStream == null)
        {
            throw new ArgumentNullException(nameof(fontStream));
        }

        if (typeface == null)
        {
            throw new ArgumentNullException(nameof(typeface));
        }

        if (typeface.Fonts.Length == 0)
        {
            throw new ArgumentException("Typeface has no fonts.", nameof(typeface));
        }

        _fontStream = fontStream;
        CffTypeface = typeface;
        _font = typeface.Fonts[0];

        Metrics = BuildMetrics(_font);
    }

    private static CffTypeface ParseTypeface(ReadOnlyFontStream fontStream, ILoggerFactory loggerFactory)
    {
        if (fontStream == null)
        {
            throw new ArgumentNullException(nameof(fontStream));
        }

        CffTypefaceReader reader = new(loggerFactory);
        CffTypeface? typeface = reader.Read(fontStream, offset: 0, (int)fontStream.Length);
        if (typeface == null)
        {
            throw new ArgumentException("Data is not a valid CFF font program.", nameof(fontStream));
        }

        return typeface;
    }

    /// <summary>
    /// Gets the parsed CFF typeface data this instance wraps.
    /// </summary>
    public CffTypeface CffTypeface { get; }

    /// <inheritdoc/>
    public PdfFontMetrics Metrics { get; }

    /// <inheritdoc/>
    public bool IsGidExists(ushort gid) => gid < _font.Characters.Length;

    /// <inheritdoc/>
    public float? GetWidth(ushort gid) => (IsGidExists(gid)) ? PathEvaluator.ResolveWidth(_font, gid) / Metrics.UnitsPerEm : null;

    /// <inheritdoc/>
    public PdfPath? GetPath(ushort gid) => (IsGidExists(gid)) ? PathEvaluator.ResolvePath(_font, gid) : null;

    /// <summary>
    /// Always returns null.
    /// </summary>
    public ushort? GetGid(string unicode) => null;

    private static PdfFontMetrics BuildMetrics(CffFont font)
    {
        float[]? fontBBox = font.Dict.TopDict.FontBBox;
        float italicAngle = font.Dict.TopDict.ItalicAngle ?? 0f;
        float unitsPerEm = 1f / CffTopDict.CombineFontMatrix(font.Dict.TopDict, null).ScaleX;

        PdfFontMetrics metrics = new()
        {
            FontName = font.Name,
            UnitsPerEm = unitsPerEm,
            UnderlinePosition = (font.Dict.TopDict.UnderlinePosition ?? DefaultUnderlinePosition) / unitsPerEm,
            UnderlineThickness = (font.Dict.TopDict.UnderlineThickness ?? DefaultUnderlineThickness) / unitsPerEm,
            ItalicAngle = italicAngle,
            IsItalic = italicAngle != 0f
        };

        if (fontBBox?.Length == 4)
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
    public void Dispose() => _fontStream.Dispose();
}
