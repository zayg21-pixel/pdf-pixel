using PdfPixel.Color;
using PdfPixel.Fonts;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Text;
using System.Collections.Generic;

namespace PdfPixel.Snap;

/// <summary>
/// What the surfaces created with one <see cref="PdfSnapSurfaceParameters"/> reuse across draws: the glyph stencils of
/// every typeface and the color converters of every set of device profiles, built on first use.
/// </summary>
internal sealed class SnapCache
{
    private readonly Dictionary<IPdfTypeface, SnapGlyphStencilCache> _glyphStencils = [];
    private readonly Dictionary<PdfDeviceProfiles, SnapColorConverterCache> _colorConverters = [];

    /// <summary>
    /// Returns the glyph stencils of <paramref name="typeface"/>, creating them on first use.
    /// </summary>
    public SnapGlyphStencilCache GetGlyphStencils(IPdfTypeface typeface)
    {
        if (!_glyphStencils.TryGetValue(typeface, out SnapGlyphStencilCache? glyphStencils))
        {
            glyphStencils = new SnapGlyphStencilCache(typeface);
            _glyphStencils.Add(typeface, glyphStencils);
        }

        return glyphStencils;
    }

    /// <summary>
    /// Returns the color converters under <paramref name="deviceProfiles"/>, creating them on first use.
    /// </summary>
    public SnapColorConverterCache GetColorConverters(PdfDeviceProfiles deviceProfiles)
    {
        if (!_colorConverters.TryGetValue(deviceProfiles, out SnapColorConverterCache? colorConverters))
        {
            colorConverters = new SnapColorConverterCache(deviceProfiles);
            _colorConverters.Add(deviceProfiles, colorConverters);
        }

        return colorConverters;
    }
}
