using System;

namespace PdfPixel.Commands;

/// <summary>
/// What the commands of a recording paint with, nested recordings included as each command kind passes them on.
/// </summary>
[Flags]
public enum PdfRecordingFeatures
{
    /// <summary>
    /// Nothing below.
    /// </summary>
    None = 0,

    /// <summary>
    /// A paint with overprint: of nested groups, Type 3 glyphs, annotation appearances and tiling pattern cells, the
    /// paint of an uncolored one in place of its content; soft masks excluded.
    /// </summary>
    Overprint = 1 << 0,

    /// <summary>
    /// A paint with a blend mode other than Normal, nested groups, Type 3 glyphs, annotation appearances and tiling
    /// pattern cells included; soft masks excluded.
    /// </summary>
    NonNormalBlendMode = 1 << 1,

    /// <summary>
    /// A soft mask set, or a paint with an alpha below 1 or a blend mode other than Normal: of Type 3 glyphs and of
    /// nested groups without a transparency group, the content too.
    /// </summary>
    Transparency = 1 << 2,

    /// <summary>
    /// Text shown, Type 3 text included, of nested groups too: the content that inherits the text state of the stream
    /// drawing it; tiling pattern cells, soft masks and annotation appearances, which start from their own graphics
    /// state, excluded.
    /// </summary>
    Text = 1 << 3
}
