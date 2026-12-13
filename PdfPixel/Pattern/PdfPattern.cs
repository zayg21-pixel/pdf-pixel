using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Rendering;

namespace PdfPixel.Pattern;

/// <summary>
/// Base class for all PDF pattern types (/Pattern). Provides common metadata shared by
/// tiling and shading patterns.
/// </summary>
public abstract class PdfPattern
{
    /// <summary>
    /// Initializes the pattern with its transformation matrix and pattern type.
    /// </summary>
    protected PdfPattern(in PdfMatrix matrix, PdfPatternType patternType)
    {
        Matrix = matrix;
        PatternType = patternType;
    }

    /// <summary>
    /// Pattern transformation matrix (identity if /Matrix absent).
    /// </summary>
    public PdfMatrix Matrix { get; }

    /// <summary>
    /// Underlying pattern type enum.
    /// </summary>
    public PdfPatternType PatternType { get; }
}
