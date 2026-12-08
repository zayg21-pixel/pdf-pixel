using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Text;
using PdfPixel.Snap.Transparency;
using System.Collections.Generic;

namespace PdfPixel.Snap;

/// <summary>
/// What <see cref="PdfSnapSurface"/>s reuse across draws: the glyph stencils of every typeface, up to
/// <see cref="GlyphStencilCapacity"/>, and the color converters of every color space and set of device profiles the
/// drawn commands use, built on first use and kept until <see cref="Clear"/>.
/// </summary>
public sealed class PdfSnapCache
{
    private const long DefaultGlyphStencilCapacity = 16 * 1024 * 1024;
    private const int DefaultMaximumGlyphStencilArea = 65536;

    private readonly Dictionary<SnapColorConverterKey, SnapColorConverter> _colorConverters = [];
    private readonly Dictionary<SnapColorConverterKey, SnapSpotMixer> _spotMixers = [];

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
    /// Returns the converter for the colors of <paramref name="paint"/> into <paramref name="targetColorSpace"/> and
    /// <paramref name="spotColorants"/>, device colors meaning what <paramref name="deviceProfiles"/> give them,
    /// creating it on first use.
    /// </summary>
    internal SnapColorConverter GetColorConverter(
        PdfPaint paint,
        PdfColorSpaceConverter targetColorSpace,
        SnapSpotColorants spotColorants,
        PdfDeviceProfiles deviceProfiles)
    {
        SnapColorConverterKey key = new(
            paint.ColorSpace,
            paint.DeviceColorMapping,
            paint.RenderingIntent,
            paint.UseBlackPointCompensation,
            paint.TransferFunction,
            targetColorSpace,
            spotColorants,
            deviceProfiles);

        if (!_colorConverters.TryGetValue(key, out SnapColorConverter? converter))
        {
            converter = new SnapColorConverter(key);
            _colorConverters.Add(key, converter);
        }

        return converter;
    }

    /// <summary>
    /// Returns the mixer of the colors of <paramref name="paint"/> with <paramref name="spotColorants"/> into
    /// <paramref name="targetColorSpace"/>, device colors meaning what <paramref name="deviceProfiles"/> give them,
    /// creating it on first use.
    /// </summary>
    internal SnapSpotMixer GetSpotMixer(
        PdfPaint paint,
        SnapSpotColorants spotColorants,
        PdfColorSpaceConverter targetColorSpace,
        PdfDeviceProfiles deviceProfiles)
    {
        SnapColorConverterKey key = new(
            paint.ColorSpace,
            paint.DeviceColorMapping,
            paint.RenderingIntent,
            paint.UseBlackPointCompensation,
            paint.TransferFunction,
            targetColorSpace,
            spotColorants,
            deviceProfiles);

        if (!_spotMixers.TryGetValue(key, out SnapSpotMixer? spotMixer))
        {
            spotMixer = new SnapSpotMixer(
                spotColorants,
                paint.ColorSpace,
                targetColorSpace,
                deviceProfiles,
                paint.RenderingIntent,
                paint.UseBlackPointCompensation);
            _spotMixers.Add(key, spotMixer);
        }

        return spotMixer;
    }

    /// <summary>
    /// Drops everything the cache holds.
    /// </summary>
    public void Clear()
    {
        GlyphStencils.Clear();
        _colorConverters.Clear();
        _spotMixers.Clear();
    }
}
