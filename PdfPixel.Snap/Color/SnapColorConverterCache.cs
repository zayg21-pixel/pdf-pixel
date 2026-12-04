using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using System.Collections.Generic;

namespace PdfPixel.Snap.Color;

/// <summary>
/// The color converters of one document under one set of device profiles, built on first use.
/// </summary>
internal sealed class SnapColorConverterCache
{
    private readonly Dictionary<SnapColorConverterKey, SnapColorConverter> _converters = [];
    private readonly PdfDeviceProfiles _deviceProfiles;

    public SnapColorConverterCache(PdfDeviceProfiles deviceProfiles) => _deviceProfiles = deviceProfiles;

    /// <summary>
    /// Returns the converter for the colors of <paramref name="paint"/> into <paramref name="targetColorSpace"/>.
    /// </summary>
    public SnapColorConverter GetConverter(PdfPaint paint, PdfColorSpaceConverter targetColorSpace)
    {
        SnapColorConverterKey key = new(
            paint.ColorSpace,
            paint.DeviceColorMapping,
            paint.RenderingIntent,
            paint.UseBlackPointCompensation,
            paint.TransferFunction,
            targetColorSpace);

        if (!_converters.TryGetValue(key, out SnapColorConverter? converter))
        {
            converter = new SnapColorConverter(key, _deviceProfiles);
            _converters.Add(key, converter);
        }

        return converter;
    }
}
