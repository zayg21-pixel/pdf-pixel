using System;

namespace PdfPixel.Commands;

/// <summary>
/// What the commands of a recording paint with.
/// </summary>
[Flags]
public enum PdfRecordingFeatures
{
    /// <summary>
    /// Nothing below.
    /// </summary>
    None = 0,

    /// <summary>
    /// A paint with overprint.
    /// </summary>
    Overprint = 1 << 0,

    /// <summary>
    /// A paint with a blend mode other than Normal.
    /// </summary>
    NonNormalBlendMode = 1 << 1,

    /// <summary>
    /// A soft mask set, or a paint with an alpha below 1 or a blend mode other than Normal.
    /// </summary>
    Transparency = 1 << 2,

    /// <summary>
    /// Text shown.
    /// </summary>
    Text = 1 << 3
}
