namespace PdfPixel.Jpx;

/// <summary>
/// Represents color specification information from colr box or similar.
/// </summary>
public sealed class JpxColorSpecification
{
    /// <summary>
    /// Gets or sets how the color space is specified.
    /// </summary>
    public JpxColorSpecificationMethod Method { get; internal set; }

    /// <summary>
    /// Gets or sets the precedence (for method 3 and 4).
    /// </summary>
    public sbyte Precedence { get; internal set; }

    /// <summary>
    /// Gets or sets the color space approximation (0 = not specified, 1 = accurate).
    /// </summary>
    public byte Approximation { get; internal set; }

    /// <summary>
    /// Gets or sets the enumerated color space (for method 1).
    /// </summary>
    public JpxEnumeratedColorSpace EnumeratedColorSpace { get; internal set; }

    /// <summary>
    /// Gets the parameters of a CIELab enumerated color space, or <see langword="null"/> when the box gives none.
    /// </summary>
    public JpxLabParameters? LabParameters { get; internal set; }

    /// <summary>
    /// Gets or sets the ICC profile data (for methods 2 and 3).
    /// </summary>
    public byte[]? IccProfile { get; internal set; }
}
