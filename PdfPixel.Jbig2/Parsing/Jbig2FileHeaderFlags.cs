using System;

namespace PdfPixel.Jbig2.Parsing;

/// <summary>
/// Flags of the JBIG2 file header (ITU-T T.88 Section D.4.2).
/// </summary>
[Flags]
internal enum Jbig2FileHeaderFlags : byte
{
    /// <summary>
    /// Random-access organization with a known number of pages.
    /// </summary>
    None = 0,

    /// <summary>
    /// Sequential organization: each segment header is followed by its data.
    /// </summary>
    Sequential = 1 << 0,

    /// <summary>
    /// The number of pages is unknown and absent from the header.
    /// </summary>
    UnknownPageCount = 1 << 1
}
