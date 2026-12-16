using Microsoft.Extensions.Logging;
using PdfPixel.Geometry;
using System;
using System.Collections.Generic;

namespace PdfPixel.Fonts.Sfnt;

/// <summary>
/// Reads glyphs out of the SFNT "glyf" table, which - like "hmtx" - is not self-describing: a glyph's
/// byte range comes from "loca". A glyph is evaluated to a <see cref="GlyphOutline"/> by
/// <see cref="SfntGlyphEvaluator"/>, then <see cref="SfntGlyphPathEmitter"/> turns it into a path, which
/// is cached.
/// </summary>
public class SfntGlyfProcessor
{
    private readonly SfntGlyphEvaluator _evaluator;

    /// <summary>
    /// Initializes a new instance of the <see cref="SfntGlyfProcessor"/> class.
    /// </summary>
    /// <param name="loggerFactory">Logger factory used for structured diagnostics during evaluation.</param>
    public SfntGlyfProcessor(ILoggerFactory loggerFactory) => _evaluator = new SfntGlyphEvaluator(loggerFactory.CreateLogger<SfntGlyphEvaluator>());

    /// <summary>
    /// Resolves a single glyph's path, returning the cached one if <paramref name="glyf"/> already
    /// holds it. Otherwise evaluates the glyph, emits its path, caches it on <paramref name="glyf"/>,
    /// and returns it.
    /// </summary>
    /// <param name="glyf">The font's "glyf" table cache.</param>
    /// <param name="gid">The glyph ID to resolve.</param>
    /// <param name="source">The stream and table range to read this font's "glyf" table from.</param>
    /// <param name="matrix">Transform applied to every point of the resulting path.</param>
    public PdfPath ResolvePath(SfntGlyf glyf, int gid, in SfntGlyfSource source, in PdfMatrix matrix)
    {
        if (glyf == null)
        {
            throw new ArgumentNullException(nameof(glyf));
        }

        PdfPath? path = glyf.GetPath(gid);

        if (path == null)
        {
            ReadOnlyMemory<byte> glyphData = FetchRawGlyph(gid, glyf.Loca, source);
            GlyphOutline? outline = _evaluator.Evaluate(glyphData, this, glyf.Loca, source);

            if (outline != null)
            {
                path = SfntGlyphPathEmitter.Emit(outline, matrix);
            }
            else
            {
                path = PdfPath.Empty;
            }

            glyf.SetPath(gid, path);
        }

        return path;
    }

    /// <summary>
    /// Fetches a single glyph's raw bytes out of "glyf" via "loca", reading only that glyph's byte
    /// range from the source stream. Returns an empty span if the glyph id is out of range or the
    /// glyph has no outline (e.g. space).
    /// </summary>
    internal ReadOnlyMemory<byte> FetchRawGlyph(int gid, SfntLoca loca, in SfntGlyfSource source)
    {
        IReadOnlyList<SfntGlyphRange> ranges = loca.Ranges;
        if (gid < 0 || gid >= ranges.Count)
        {
            return ReadOnlyMemory<byte>.Empty;
        }

        SfntGlyphRange range = ranges[gid];
        if (range.Length == 0)
        {
            return ReadOnlyMemory<byte>.Empty;
        }

        return source.Stream.GetMemory(source.GlyfRecord.Offset + (int)range.Offset, (int)range.Length);
    }
}
