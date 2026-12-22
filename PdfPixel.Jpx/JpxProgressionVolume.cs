namespace PdfPixel.Jpx;

/// <summary>
/// Represents the packets one progression of a POC marker segment covers, and their order.
/// </summary>
public sealed class JpxProgressionVolume
{
    /// <summary>
    /// Gets or sets the progression order (Ppoc parameter).
    /// </summary>
    public JpxProgressionOrder ProgressionOrder { get; internal set; }

    /// <summary>
    /// Gets or sets the first resolution level (RSpoc parameter).
    /// </summary>
    public int FirstResolution { get; internal set; }

    /// <summary>
    /// Gets or sets the resolution level after the last one (REpoc parameter).
    /// </summary>
    public int EndResolution { get; internal set; }

    /// <summary>
    /// Gets or sets the index of the first component (CSpoc parameter).
    /// </summary>
    public int FirstComponent { get; internal set; }

    /// <summary>
    /// Gets or sets the index after the last component (CEpoc parameter).
    /// </summary>
    public int EndComponent { get; internal set; }

    /// <summary>
    /// Gets or sets the layer after the last one (LYEpoc parameter).
    /// </summary>
    public int EndLayer { get; internal set; }
}
