using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Fonts;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Text;
using System.Collections.Generic;

namespace PdfPixel.Snap;

/// <summary>
/// What <see cref="PdfSnapSurface"/>s reuse across draws: the glyph stencils of every typeface and the color converters
/// of every color space and set of device profiles the drawn commands use, built on first use and kept until
/// <see cref="Trim"/>.
/// </summary>
public sealed class PdfSnapCache
{
    private readonly Dictionary<IPdfTypeface, SnapGlyphStencilCache> _glyphStencils = [];
    private readonly Dictionary<SnapColorConverterKey, SnapColorConverter> _colorConverters = [];

    /// <summary>
    /// Returns the glyph stencils of <paramref name="typeface"/>, creating them on first use.
    /// </summary>
    internal SnapGlyphStencilCache GetGlyphStencils(IPdfTypeface typeface)
    {
        if (!_glyphStencils.TryGetValue(typeface, out SnapGlyphStencilCache? glyphStencils))
        {
            glyphStencils = new SnapGlyphStencilCache(typeface);
            _glyphStencils.Add(typeface, glyphStencils);
        }

        return glyphStencils;
    }

    /// <summary>
    /// Returns the converter for the colors of <paramref name="paint"/> into <paramref name="targetColorSpace"/>, device
    /// colors meaning what <paramref name="deviceProfiles"/> give them, creating it on first use.
    /// </summary>
    internal SnapColorConverter GetColorConverter(PdfPaint paint, PdfColorSpaceConverter targetColorSpace, PdfDeviceProfiles deviceProfiles)
    {
        SnapColorConverterKey key = new(
            paint.ColorSpace,
            paint.DeviceColorMapping,
            paint.RenderingIntent,
            paint.UseBlackPointCompensation,
            paint.TransferFunction,
            targetColorSpace,
            deviceProfiles);

        if (!_colorConverters.TryGetValue(key, out SnapColorConverter? converter))
        {
            converter = new SnapColorConverter(key);
            _colorConverters.Add(key, converter);
        }

        return converter;
    }

    /// <summary>
    /// Drops everything the cache holds.
    /// </summary>
    public void Trim()
    {
        _glyphStencils.Clear();
        _colorConverters.Clear();
    }
}
