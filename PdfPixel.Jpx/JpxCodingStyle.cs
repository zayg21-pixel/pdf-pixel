namespace PdfPixel.Jpx;

/// <summary>
/// Represents coding style parameters from COD marker segment.
/// </summary>
public sealed class JpxCodingStyle
{
    /// <summary>
    /// Gets or sets the coding style (Scod parameter).
    /// </summary>
    public JpxCodingStyleFlags Style { get; internal set; }

    /// <summary>
    /// Gets or sets the progression order (SGcod parameter).
    /// </summary>
    public JpxProgressionOrder ProgressionOrder { get; internal set; }

    /// <summary>
    /// Gets or sets the number of layers (SGcod parameter).
    /// </summary>
    public ushort NumberOfLayers { get; internal set; }

    /// <summary>
    /// Gets or sets the multiple component transform (SGcod parameter).
    /// </summary>
    public JpxMultiComponentTransform MultiComponentTransform { get; internal set; }

    /// <summary>
    /// Gets or sets the number of decomposition levels (SPcod parameter).
    /// </summary>
    public byte DecompositionLevels { get; internal set; }

    /// <summary>
    /// Gets or sets the code-block width in samples (SPcod parameter).
    /// </summary>
    public int CodeBlockWidth { get; internal set; }

    /// <summary>
    /// Gets or sets the code-block height in samples (SPcod parameter).
    /// </summary>
    public int CodeBlockHeight { get; internal set; }

    /// <summary>
    /// Gets or sets the code-block style (SPcod parameter).
    /// </summary>
    public JpxCodeBlockStyles CodeBlockStyle { get; internal set; }

    /// <summary>
    /// Gets or sets the transform (SPcod parameter).
    /// </summary>
    public JpxWaveletTransform Transform { get; internal set; }

    /// <summary>
    /// Gets or sets the precinct size exponents for each resolution level (SPcod parameter).
    /// Each byte contains width exponent (4 low bits) and height exponent (4 high bits).
    /// Actual size = 2^exponent. If null, default precinct sizes are used.
    /// Array length should be DecompositionLevels + 1.
    /// </summary>
    public byte[] PrecinctSizeExponents { get; internal set; } = [];
}
