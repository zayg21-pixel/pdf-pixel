namespace PdfPixel.Transparency;

/// <summary>
/// Extension methods for <see cref="PdfBlendMode"/>.
/// </summary>
public static class PdfBlendModeExtensions
{
    /// <summary>
    /// Returns whether <paramref name="blendMode"/> acts as Normal, B(Cb, Cs) = Cs.
    /// </summary>
    /// <param name="blendMode">The blend mode.</param>
    public static bool IsNormal(this PdfBlendMode blendMode)
    {
        switch (blendMode)
        {
            case PdfBlendMode.Unknown:
            case PdfBlendMode.Normal:
            case PdfBlendMode.Compatible:
            {
                return true;
            }
            default:
            {
                return false;
            }
        }
    }
}
