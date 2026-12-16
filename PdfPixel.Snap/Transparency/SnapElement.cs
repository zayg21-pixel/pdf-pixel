using PdfPixel.Color.Paint;
using PdfPixel.Transparency;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// What every row of one element composites with: its blend mode, constant alpha, whether alpha is shape, and the layer
/// components it leaves to the backdrop by overprinting.
/// </summary>
internal readonly struct SnapElement
{
    /// <summary>
    /// Initializes the element painted with <paramref name="paint"/>, at <paramref name="constantAlpha"/>, keeping
    /// <paramref name="keptComponents"/>.
    /// </summary>
    public SnapElement(PdfPaint paint, float constantAlpha, ulong keptComponents)
    {
        BlendMode = paint.BlendMode;
        ConstantAlpha = constantAlpha;
        AlphaIsShape = paint.AlphaIsShape;
        KeptComponents = keptComponents;
    }

    public PdfBlendMode BlendMode { get; }

    public float ConstantAlpha { get; }

    /// <summary>
    /// Gets whether the mask and the constant alpha are shape (AIS).
    /// </summary>
    public bool AlphaIsShape { get; }

    /// <summary>
    /// Gets the layer components the element leaves to the backdrop by overprinting (ISO 32000-2 11.7.4), one bit each
    /// from bit 0; none for an element that paints every component.
    /// </summary>
    public ulong KeptComponents { get; }
}
