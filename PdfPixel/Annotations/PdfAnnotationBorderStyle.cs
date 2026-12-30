using PdfPixel.Geometry;
using System;

namespace PdfPixel.Annotations;

/// <summary>
/// Parsed annotation border style (BS dictionary, or legacy Border array).
/// </summary>
public sealed class PdfAnnotationBorderStyle
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfAnnotationBorderStyle"/> class.
    /// </summary>
    public PdfAnnotationBorderStyle(
        PdfAnnotationBorderStyleType styleType,
        PdfStrokeStyle strokeStyle,
        float horizontalCornerRadius,
        float verticalCornerRadius)
    {
        StyleType = styleType;
        StrokeStyle = strokeStyle;
        HorizontalCornerRadius = horizontalCornerRadius;
        VerticalCornerRadius = verticalCornerRadius;
    }

    /// <summary>
    /// Gets the border style type.
    /// </summary>
    public PdfAnnotationBorderStyleType StyleType { get; }

    /// <summary>
    /// Gets the stroke style (width, dash pattern) used to render this border.
    /// </summary>
    public PdfStrokeStyle StrokeStyle { get; }

    /// <summary>
    /// Gets the horizontal radius of the border's rounded corners, 0 for square corners.
    /// </summary>
    public float HorizontalCornerRadius { get; }

    /// <summary>
    /// Gets the vertical radius of the border's rounded corners, 0 for square corners.
    /// </summary>
    public float VerticalCornerRadius { get; }

    /// <summary>
    /// Gets whether the border has rounded corners.
    /// </summary>
    public bool HasRoundedCorners => HorizontalCornerRadius > 0f && VerticalCornerRadius > 0f;

    /// <summary>
    /// Returns this style with the corners of an outline <paramref name="distance"/> outside the border, or inside it
    /// when negative. Square corners stay square.
    /// </summary>
    internal PdfAnnotationBorderStyle WithCornerOffset(float distance)
    {
        if (!HasRoundedCorners)
        {
            return this;
        }

        return new PdfAnnotationBorderStyle(
            StyleType,
            StrokeStyle,
            Math.Max(HorizontalCornerRadius + distance, 0f),
            Math.Max(VerticalCornerRadius + distance, 0f));
    }
}
