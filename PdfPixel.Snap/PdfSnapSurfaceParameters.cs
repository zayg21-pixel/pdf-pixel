using PdfPixel.Color.ColorSpace;
using PdfPixel.Memory;
using System;

namespace PdfPixel.Snap;

/// <summary>
/// What a <see cref="PdfSnapSurface"/> is created with and keeps for its lifetime, chosen by its owner.
/// </summary>
public sealed class PdfSnapSurfaceParameters
{
    /// <summary>
    /// Initializes the parameters surfaces share.
    /// </summary>
    /// <param name="rootColorSpace">The color space the root layer composites in.</param>
    /// <param name="memoryPool">The memory layers are drawn in.</param>
    /// <param name="cache">What the surfaces reuse across draws.</param>
    public PdfSnapSurfaceParameters(PdfColorSpaceConverter rootColorSpace, PdfMemoryPool memoryPool, PdfSnapCache cache)
        : this(rootColorSpace, PdfDeviceColorMapping.None, memoryPool, cache)
    {
    }

    /// <summary>
    /// Initializes the parameters surfaces of a device share.
    /// </summary>
    /// <param name="rootColorSpace">The color space the root layer composites in.</param>
    /// <param name="deviceColorMapping">The color spaces of the device drawn on.</param>
    /// <param name="memoryPool">The memory layers are drawn in.</param>
    /// <param name="cache">What the surfaces reuse across draws.</param>
    public PdfSnapSurfaceParameters(PdfColorSpaceConverter rootColorSpace, PdfDeviceColorMapping deviceColorMapping, PdfMemoryPool memoryPool, PdfSnapCache cache)
    {
        RootColorSpace = rootColorSpace ?? throw new ArgumentNullException(nameof(rootColorSpace));
        DeviceColorMapping = deviceColorMapping ?? throw new ArgumentNullException(nameof(deviceColorMapping));
        MemoryPool = memoryPool ?? throw new ArgumentNullException(nameof(memoryPool));
        Cache = cache ?? throw new ArgumentNullException(nameof(cache));
    }

    /// <summary>
    /// Gets the color space the root layer composites in.
    /// </summary>
    public PdfColorSpaceConverter RootColorSpace { get; }

    /// <summary>
    /// Gets the color spaces of the device drawn on: those of the device colors of the root, and of the device colors
    /// of the content that its default color spaces and its output intent leave.
    /// </summary>
    public PdfDeviceColorMapping DeviceColorMapping { get; }

    /// <summary>
    /// Gets the memory layers are drawn in.
    /// </summary>
    public PdfMemoryPool MemoryPool { get; }

    /// <summary>
    /// Gets what the surfaces reuse across draws.
    /// </summary>
    public PdfSnapCache Cache { get; }
}
