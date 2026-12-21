using System;

namespace PdfPixel.Geometry;

/// <summary>
/// Stroke-specific styling: the width, caps, joins and dashes a stroke outline is built with.
/// Immutable; the <c>With*</c> methods return a new instance. Two styles are equal when all their values are; an empty dash pattern equals none (a solid line).
/// </summary>
public sealed class PdfStrokeStyle : IEquatable<PdfStrokeStyle>
{
    /// <summary>
    /// Initializes a new stroke style.
    /// </summary>
    public PdfStrokeStyle(
        float lineWidth = 1.0f,
        PdfStrokeCap lineCap = PdfStrokeCap.Butt,
        PdfStrokeJoin lineJoin = PdfStrokeJoin.Miter,
        float miterLimit = 10.0f,
        float[]? dashPattern = null,
        float dashPhase = 0f)
    {
        LineWidth = lineWidth;
        LineCap = lineCap;
        LineJoin = lineJoin;
        MiterLimit = miterLimit;
        DashPattern = dashPattern;
        DashPhase = dashPhase;
    }

    /// <summary>
    /// Line width (w operator). Default 1.
    /// </summary>
    public float LineWidth { get; }

    /// <summary>
    /// Line cap style (J operator). Default Butt.
    /// </summary>
    public PdfStrokeCap LineCap { get; }

    /// <summary>
    /// Line join style (j operator). Default Miter.
    /// </summary>
    public PdfStrokeJoin LineJoin { get; }

    /// <summary>
    /// Miter limit (M operator). Default 10.
    /// </summary>
    public float MiterLimit { get; }

    /// <summary>
    /// Dash pattern array (d operator). Null means solid line.
    /// </summary>
    public float[]? DashPattern { get; }

    /// <summary>
    /// Dash phase (d operator). Default 0.
    /// </summary>
    public float DashPhase { get; }

    /// <summary>
    /// Returns a copy of this style with <see cref="LineWidth"/> replaced.
    /// </summary>
    public PdfStrokeStyle WithLineWidth(float lineWidth)
        => new(lineWidth, LineCap, LineJoin, MiterLimit, DashPattern, DashPhase);

    /// <summary>
    /// Returns a copy of this style with <see cref="LineCap"/> replaced.
    /// </summary>
    public PdfStrokeStyle WithLineCap(PdfStrokeCap lineCap)
        => new(LineWidth, lineCap, LineJoin, MiterLimit, DashPattern, DashPhase);

    /// <summary>
    /// Returns a copy of this style with <see cref="LineJoin"/> replaced.
    /// </summary>
    public PdfStrokeStyle WithLineJoin(PdfStrokeJoin lineJoin)
        => new(LineWidth, LineCap, lineJoin, MiterLimit, DashPattern, DashPhase);

    /// <summary>
    /// Returns a copy of this style with <see cref="MiterLimit"/> replaced.
    /// </summary>
    public PdfStrokeStyle WithMiterLimit(float miterLimit)
        => new(LineWidth, LineCap, LineJoin, miterLimit, DashPattern, DashPhase);

    /// <summary>
    /// Returns a copy of this style with <see cref="DashPattern"/> and <see cref="DashPhase"/> replaced together.
    /// </summary>
    public PdfStrokeStyle WithDash(float[]? dashPattern, float dashPhase)
        => new(LineWidth, LineCap, LineJoin, MiterLimit, dashPattern, dashPhase);

    /// <inheritdoc />
    public bool Equals(PdfStrokeStyle? other)
    {
        return other != null
            && LineWidth == other.LineWidth
            && LineCap == other.LineCap
            && LineJoin == other.LineJoin
            && MiterLimit == other.MiterLimit
            && DashPhase == other.DashPhase
            && DashPattern.AsSpan().SequenceEqual(other.DashPattern.AsSpan());
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as PdfStrokeStyle);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(LineWidth);
        hash.Add(LineCap);
        hash.Add(LineJoin);
        hash.Add(MiterLimit);
        hash.Add(DashPhase);

        if (DashPattern != null)
        {
            foreach (float dash in DashPattern)
            {
                hash.Add(dash);
            }
        }

        return hash.ToHashCode();
    }
}
