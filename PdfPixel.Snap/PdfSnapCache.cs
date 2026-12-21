using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Text;
using PdfPixel.Snap.Transparency;
using System.Collections.Generic;

namespace PdfPixel.Snap;

/// <summary>
/// What <see cref="PdfSnapSurface"/>s reuse across draws: the glyph stencils of every typeface, those of uncolored
/// Type 3 glyphs and the rasters of colored ones, each up to <see cref="GlyphStencilCapacity"/>, and the color
/// converters of every color space and set of device profiles the drawn commands use, built on first use and kept until
/// <see cref="Clear"/>.
/// </summary>
public sealed class PdfSnapCache
{
    private const long DefaultGlyphStencilCapacity = 16 * 1024 * 1024;
    private const int DefaultMaximumGlyphStencilArea = 65536;

    private readonly Dictionary<SnapColorConverterKey, SnapColorConverter> _colorConverters = [];

    /// <summary>
    /// Initializes a cache keeping 16 MB of glyph stencils, of glyphs covering up to 65536 pixels.
    /// </summary>
    public PdfSnapCache()
        : this(DefaultGlyphStencilCapacity, DefaultMaximumGlyphStencilArea)
    {
    }

    /// <summary>
    /// Initializes a cache keeping <paramref name="glyphStencilCapacity"/> bytes of glyph stencils, of glyphs covering up
    /// to <paramref name="maximumGlyphStencilArea"/> pixels.
    /// </summary>
    /// <param name="glyphStencilCapacity">The bytes of glyph stencils kept at most.</param>
    /// <param name="maximumGlyphStencilArea">The pixels a glyph covers at most to be kept as a stencil.</param>
    public PdfSnapCache(long glyphStencilCapacity, int maximumGlyphStencilArea)
    {
        GlyphStencilCapacity = glyphStencilCapacity;
        MaximumGlyphStencilArea = maximumGlyphStencilArea;
        GlyphStencils = new SnapGlyphStencilCache(glyphStencilCapacity, maximumGlyphStencilArea);
        Type3Stencils = new SnapType3StencilCache(glyphStencilCapacity, maximumGlyphStencilArea);
        Type3Rasters = new SnapType3RasterCache(glyphStencilCapacity, maximumGlyphStencilArea);
    }

    /// <summary>
    /// Gets the bytes of glyph stencils kept at most; the stencils used longest ago are dropped first.
    /// </summary>
    public long GlyphStencilCapacity { get; }

    /// <summary>
    /// Gets the pixels a glyph covers at most to be kept as a stencil; larger glyphs are rasterized each time they are
    /// drawn.
    /// </summary>
    public int MaximumGlyphStencilArea { get; }

    /// <summary>
    /// Gets the glyph stencils of every typeface.
    /// </summary>
    internal SnapGlyphStencilCache GlyphStencils { get; }

    /// <summary>
    /// Gets the stencils of uncolored Type 3 glyphs.
    /// </summary>
    internal SnapType3StencilCache Type3Stencils { get; }

    /// <summary>
    /// Gets the rasters of colored Type 3 glyphs.
    /// </summary>
    internal SnapType3RasterCache Type3Rasters { get; }

    /// <summary>
    /// Returns the converter <paramref name="key"/> identifies, creating it on first use, with the mixer of the source's
    /// spot colorants when it mixes them.
    /// </summary>
    internal SnapColorConverter GetColorConverter(in SnapColorConverterKey key)
    {
        if (!_colorConverters.TryGetValue(key, out SnapColorConverter? converter))
        {
            SnapSpotMixer? spotMixer = null;

            if (key.MixesSpotColorants)
            {
                spotMixer = new SnapSpotMixer(key, this);
            }

            converter = new SnapColorConverter(key, spotMixer);
            _colorConverters.Add(key, converter);
        }

        return converter;
    }

    /// <summary>
    /// Drops everything the cache holds.
    /// </summary>
    public void Clear()
    {
        GlyphStencils.Clear();
        Type3Stencils.Clear();
        Type3Rasters.Clear();
        _colorConverters.Clear();
    }
}
