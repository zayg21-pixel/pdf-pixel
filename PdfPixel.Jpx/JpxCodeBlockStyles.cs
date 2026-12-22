using System;

namespace PdfPixel.Jpx;

/// <summary>
/// Code-block style flags of a COD or COC marker segment (SPcod, SPcoc).
/// </summary>
[Flags]
public enum JpxCodeBlockStyles : byte
{
    /// <summary>
    /// No flags.
    /// </summary>
    None = 0,

    /// <summary>
    /// Selective arithmetic coding bypass.
    /// </summary>
    ArithmeticBypass = 1 << 0,

    /// <summary>
    /// Context probabilities reset on coding pass boundaries.
    /// </summary>
    ContextReset = 1 << 1,

    /// <summary>
    /// Termination on each coding pass.
    /// </summary>
    TerminationOnEachPass = 1 << 2,

    /// <summary>
    /// Vertically causal context.
    /// </summary>
    VerticallyCausalContext = 1 << 3,

    /// <summary>
    /// Predictable termination.
    /// </summary>
    PredictableTermination = 1 << 4,

    /// <summary>
    /// Segmentation symbols.
    /// </summary>
    SegmentationSymbols = 1 << 5
}
