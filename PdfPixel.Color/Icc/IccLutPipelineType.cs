namespace PdfPixel.Color.Icc;

/// <summary>
/// ICC tag type an <see cref="IccLutPipeline"/> was parsed from.
/// </summary>
public enum IccLutPipelineType
{
    /// <summary>
    /// Legacy lut8 (mft1) pipeline.
    /// </summary>
    Lut8 = 0,

    /// <summary>
    /// Multi-process element A2B (mAB) pipeline.
    /// </summary>
    Mab = 1,

    /// <summary>
    /// Multi-process element B2A (mBA) pipeline.
    /// </summary>
    Mba = 2,

    /// <summary>
    /// Legacy lut16 (mft2) pipeline; a Lab side puts 100 at 0xFF00.
    /// </summary>
    Lut16 = 3
}
