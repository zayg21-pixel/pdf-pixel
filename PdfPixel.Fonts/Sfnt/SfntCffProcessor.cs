using Microsoft.Extensions.Logging;
using PdfPixel.Fonts.Cff;
using System;

namespace PdfPixel.Fonts.Sfnt;

/// <summary>
/// Reads the SFNT "CFF " table (CFF-flavored OpenType fonts), by delegating to <see cref="CffTypefaceReader"/>.
/// </summary>
public class SfntCffProcessor
{
    private readonly CffTypefaceReader _reader;

    /// <summary>
    /// Initializes a new instance of the <see cref="SfntCffProcessor"/> class.
    /// </summary>
    /// <param name="loggerFactory">Logger factory used for structured diagnostics during parsing.</param>
    public SfntCffProcessor(ILoggerFactory loggerFactory) => _reader = new CffTypefaceReader(loggerFactory);

    /// <summary>
    /// Parses the "CFF " table <paramref name="cffRecord"/> locates within <paramref name="stream"/> into a
    /// <see cref="CffTypeface"/>, which keeps reading glyphs from <paramref name="stream"/>.
    /// </summary>
    /// <param name="stream">The font's stream.</param>
    /// <param name="cffRecord">The "CFF " table's byte range within <paramref name="stream"/>.</param>
    public CffTypeface? Read(ReadOnlyFontStream stream, in SfntTableRecord cffRecord)
    {
        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        return _reader.Read(stream, cffRecord.Offset, cffRecord.Length);
    }
}
