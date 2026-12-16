using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Forms;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Rendering;
using PdfPixel.Resources;

namespace PdfPixel.Transparency;

/// <summary>
/// Represents a PDF soft mask for advanced transparency effects.
/// </summary>
public class PdfSoftMask
{
    private PdfSoftMask(PdfSoftMaskSubtype subtype, PdfForm maskForm, PdfColor? backdropColor, PdfTransferFunction? transferFunction)
    {
        Subtype = subtype;
        MaskForm = maskForm;
        BackdropColor = backdropColor;
        TransferFunction = transferFunction;
    }

    /// <summary>
    /// Parsed soft mask subtype (/S). Defaults to Unknown when not /Alpha or /Luminosity.
    /// </summary>
    public PdfSoftMaskSubtype Subtype { get; }

    /// <summary>
    /// Reference to the Form XObject that defines the mask (/G entry).
    /// </summary>
    public PdfForm MaskForm { get; }

    /// <summary>
    /// Backdrop color (BC), in the color space of the mask group.
    /// </summary>
    public PdfColor? BackdropColor { get; }

    /// <summary>
    /// Optional transfer function transform (TR) applied to device output before using as soft mask input.
    /// </summary>
    internal PdfTransferFunction? TransferFunction { get; }

    /// <summary>
    /// Parses a soft mask dictionary, or returns <see langword="null"/> when it is absent or its /G entry is not a form XObject.
    /// </summary>
    /// <param name="softMaskDictionary">The soft mask dictionary.</param>
    internal static PdfSoftMask? FromDictionary(PdfDictionary? softMaskDictionary)
    {
        if (softMaskDictionary == null)
        {
            return null;
        }

        var maskForm = PdfXObject.GetXObject(softMaskDictionary, PdfTokens.SoftMaskGroupKey) as PdfForm;
        if (maskForm == null)
        {
            return null;
        }

        PdfSoftMaskSubtype subtype = softMaskDictionary.GetNameOrDefault(PdfTokens.SoftMaskSubtypeKey).AsEnum<PdfSoftMaskSubtype>();

        PdfColor? backdropColor = null;
        PdfArray? backdropColorArray = softMaskDictionary.GetArray(PdfTokens.SoftMaskBCKey);
        if (backdropColorArray?.Count > 0)
        {
            backdropColor = PdfColor.FromArray(backdropColorArray);
        }

        PdfTransferFunction? transferFunction = PdfTransferFunction.GetTransferFunction(softMaskDictionary, PdfTokens.TransferFunctionKey);

        return new PdfSoftMask(subtype, maskForm, backdropColor, transferFunction);
    }

    /// <summary>
    /// Returns the paint the backdrop is drawn with: the backdrop color in the group's color space, the initial color
    /// of that space when the backdrop color is absent, or black when there is no group color space.
    /// </summary>
    /// <param name="state">Graphics state the mask is applied in.</param>
    /// <returns>Backdrop paint.</returns>
    internal PdfPaint GetBackdropPaint(PdfGraphicsState state)
    {
        if (MaskForm.TransparencyGroup == null)
        {
            return new PdfPaint(PdfPaintStyle.Fill);
        }

        PdfColorSpaceConverter? converter = MaskForm.TransparencyGroup.ColorSpace;

        if (converter == null)
        {
            return new PdfPaint(PdfPaintStyle.Fill);
        }

        PdfColor color;

        if (BackdropColor != null)
        {
            color = BackdropColor.Value;
        }
        else
        {
            color = new PdfColor(converter.GetInitialComponents());
        }

        return PdfPaintFactory.CreateBackgroundPaint(state, converter, color);
    }
}
