using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;
using System.Collections.Generic;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// The process color space whose components a DeviceN color space includes (process dictionary).
/// </summary>
public sealed class PdfDeviceNProcess
{
    internal PdfDeviceNProcess(PdfDictionary dictionary, PdfColorSpaceResolver resolver)
    {
        ColorSpace = resolver.ResolveByObject(dictionary.GetObject(PdfTokens.ColorSpaceKey), defaultComponents: -1);
        Components = dictionary.GetArray(PdfTokens.ComponentsKey)?.GetNames() ?? Array.Empty<PdfString>();
    }

    /// <summary>
    /// Gets the process color space (ColorSpace), or <see langword="null"/> when absent or not resolved.
    /// </summary>
    public PdfColorSpaceConverter? ColorSpace { get; }

    /// <summary>
    /// Gets the names of the components of the DeviceN color space that are, in order, the components of
    /// <see cref="ColorSpace"/> (Components), empty when absent.
    /// </summary>
    public IReadOnlyList<PdfString> Components { get; }
}
