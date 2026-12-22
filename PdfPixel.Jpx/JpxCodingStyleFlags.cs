using System;

namespace PdfPixel.Jpx;

/// <summary>
/// Coding style flags of a COD or COC marker segment (Scod, Scoc).
/// </summary>
[Flags]
public enum JpxCodingStyleFlags : byte
{
    /// <summary>
    /// No flags.
    /// </summary>
    None = 0,

    /// <summary>
    /// The segment gives the precinct sizes.
    /// </summary>
    PrecinctSizes = 1 << 0,

    /// <summary>
    /// SOP marker segments precede the packets.
    /// </summary>
    SopMarkers = 1 << 1,

    /// <summary>
    /// EPH markers follow the packet headers.
    /// </summary>
    EphMarkers = 1 << 2
}
