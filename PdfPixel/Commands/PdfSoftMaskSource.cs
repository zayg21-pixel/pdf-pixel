using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Rendering;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Commands;

/// <summary>
/// A soft mask (ISO 32000-2 11.6.5), positioned in the space current when it was set.
/// </summary>
public sealed class PdfSoftMaskSource : IPdfGroupContent
{
    internal PdfSoftMaskSource(
        PdfSoftMaskSubtype subtype,
        PdfCommandRecorder recording,
        PdfGroup group,
        PdfTransparencyGroupContext transparencyGroup,
        in PdfRectangle boundingBox,
        PdfPaint? backdropPaint,
        PdfTransferFunction? transferFunction)
    {
        Subtype = subtype;
        Recording = recording ?? throw new ArgumentNullException(nameof(recording));
        Group = group ?? throw new ArgumentNullException(nameof(group));
        TransparencyGroup = transparencyGroup;
        BoundingBox = boundingBox;
        BackdropPaint = backdropPaint;
        TransferFunction = transferFunction;
        Bounds = PaintBounds.GetGroupBounds(recording, group);
    }

    /// <summary>
    /// Gets whether the mask values are the group's alpha or its luminosity.
    /// </summary>
    public PdfSoftMaskSubtype Subtype { get; }

    /// <inheritdoc />
    public PdfCommandRecorder Recording { get; }

    /// <inheritdoc />
    public PdfGroup Group { get; }

    /// <summary>
    /// Gets the transparency group the mask is drawn through, the one <see cref="Group"/> holds.
    /// </summary>
    public PdfTransparencyGroupContext TransparencyGroup { get; }

    /// <inheritdoc />
    public PdfRectangle? Bounds { get; }

    /// <summary>
    /// Gets the group's bounding box, in the space of its recording.
    /// </summary>
    public PdfRectangle BoundingBox { get; }

    /// <summary>
    /// Gets the backdrop the group is composited onto for a luminosity mask, or <see langword="null"/> for an alpha mask.
    /// </summary>
    public PdfPaint? BackdropPaint { get; }

    /// <summary>
    /// Gets the transfer function the mask values are mapped through, or <see langword="null"/> for the identity.
    /// </summary>
    public PdfTransferFunction? TransferFunction { get; }

    /// <inheritdoc />
    public override string ToString() => $"{Subtype} {Group}";
}
