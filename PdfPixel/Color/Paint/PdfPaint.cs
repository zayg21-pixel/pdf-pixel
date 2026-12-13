using System;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Commands;
using PdfPixel.Rendering;
using PdfPixel.Transparency;

namespace PdfPixel.Color.Paint;

/// <summary>
/// Represents the current paint (color or pattern) for stroke/fill operations, plus the paint-level
/// state of that operation (alpha, blend mode, overprint, stroke styling).
/// Immutable; the <c>With*</c> methods return a new instance.
/// </summary>
public sealed class PdfPaint
{
    private PdfPaint(
        PdfPaintStyle style,
        PdfColorSpaceConverter colorSpace,
        in PdfColor color,
        float alpha,
        PdfRenderingIntent renderingIntent,
        bool useBlackPointCompensation,
        PdfTransferFunction? transferFunction,
        PdfBlendMode blendMode,
        bool overprint,
        PdfOverprintMode overprintMode,
        PdfPatternContent? patternContent,
        PdfStrokeStyle? strokeStyle,
        bool alphaIsShape)
    {
        Style = style;
        ColorSpace = colorSpace;
        Color = color;
        Alpha = alpha;
        RenderingIntent = renderingIntent;
        UseBlackPointCompensation = useBlackPointCompensation;
        TransferFunction = transferFunction;
        BlendMode = blendMode;
        Overprint = overprint;
        OverprintMode = overprintMode;
        PatternContent = patternContent;
        StrokeStyle = strokeStyle;
        AlphaIsShape = alphaIsShape;
    }

    /// <summary>
    /// Initializes a new paint for the given fill, stroke or clip role. <see cref="StrokeStyle"/> is populated only
    /// when <paramref name="style"/> is <see cref="PdfPaintStyle.Stroke"/>.
    /// </summary>
    public PdfPaint(PdfPaintStyle style)
        : this(style, (style == PdfPaintStyle.Stroke) ? new PdfStrokeStyle() : null)
    {
    }

    /// <summary>
    /// Initializes a new stroke paint that uses <paramref name="strokeStyle"/> directly.
    /// </summary>
    public PdfPaint(PdfStrokeStyle strokeStyle)
        : this(PdfPaintStyle.Stroke, strokeStyle ?? throw new ArgumentNullException(nameof(strokeStyle)))
    {
    }

    /// <summary>
    /// Initializes a new paint for the given fill, stroke or clip role with <paramref name="color"/> in DeviceRGB and
    /// its alpha. <see cref="StrokeStyle"/> is populated only when <paramref name="style"/> is
    /// <see cref="PdfPaintStyle.Stroke"/>.
    /// </summary>
    public PdfPaint(PdfPaintStyle style, in PdfRgbaColor color)
        : this(style, (style == PdfPaintStyle.Stroke) ? new PdfStrokeStyle() : null, color)
    {
    }

    /// <summary>
    /// Initializes a new stroke paint that uses <paramref name="strokeStyle"/> directly, with <paramref name="color"/>
    /// in DeviceRGB and its alpha.
    /// </summary>
    public PdfPaint(PdfStrokeStyle strokeStyle, in PdfRgbaColor color)
        : this(PdfPaintStyle.Stroke, strokeStyle ?? throw new ArgumentNullException(nameof(strokeStyle)), color)
    {
    }

    private PdfPaint(PdfPaintStyle style, PdfStrokeStyle? strokeStyle, in PdfRgbaColor color)
        : this(
            style,
            PdfDeviceRgbColorSpaceConverter.Instance,
            new PdfColor([color.Red, color.Green, color.Blue]),
            color.Alpha,
            PdfRenderingIntent.RelativeColorimetric,
            true,
            null,
            PdfBlendMode.Normal,
            false,
            PdfOverprintMode.Standard,
            null,
            strokeStyle,
            false)
    {
    }

    private PdfPaint(PdfPaintStyle style, PdfStrokeStyle? strokeStyle)
        : this(
            style,
            PdfDeviceGrayColorSpaceConverter.Instance,
            new PdfColor(PdfDeviceGrayColorSpaceConverter.Instance.GetInitialComponents()),
            1f,
            PdfRenderingIntent.RelativeColorimetric,
            true,
            null,
            PdfBlendMode.Normal,
            false,
            PdfOverprintMode.Standard,
            null,
            strokeStyle,
            false)
    {
    }

    /// <summary>
    /// Gets whether this paint is used for filling, stroking or clipping.
    /// </summary>
    public PdfPaintStyle Style { get; }

    /// <summary>
    /// Gets the color space <see cref="Color"/> is given in.
    /// </summary>
    public PdfColorSpaceConverter ColorSpace { get; }

    /// <summary>
    /// Gets the color components for solid color paints, or the tint of uncolored (stencil) patterns.
    /// </summary>
    public PdfColor Color { get; }

    /// <summary>
    /// Gets the alpha constant (ca for fill paints, CA for stroke paints).
    /// </summary>
    public float Alpha { get; }

    /// <summary>
    /// Gets the alpha source flag (AIS): true when the alpha constant and the soft mask are shape, false when opacity.
    /// </summary>
    public bool AlphaIsShape { get; }

    /// <summary>
    /// Gets the rendering intent the color is converted with.
    /// </summary>
    public PdfRenderingIntent RenderingIntent { get; }

    /// <summary>
    /// Gets whether black point compensation is applied when the color is converted.
    /// </summary>
    public bool UseBlackPointCompensation { get; }

    /// <summary>
    /// Gets the transfer function (TR) applied to the converted color, or null when none applies.
    /// </summary>
    public PdfTransferFunction? TransferFunction { get; }

    /// <summary>
    /// Gets the blend mode (BM) used when compositing this paint.
    /// </summary>
    public PdfBlendMode BlendMode { get; }

    /// <summary>
    /// Gets the overprint flag (OP for stroke, op for fill) for this paint.
    /// </summary>
    public bool Overprint { get; }

    /// <summary>
    /// Gets the overprint mode (OPM), which applies only while <see cref="Overprint"/> is set.
    /// </summary>
    public PdfOverprintMode OverprintMode { get; }

    /// <summary>
    /// Gets the content the pattern of the operation paints with, or <see langword="null"/> for a solid color paint.
    /// </summary>
    public PdfPatternContent? PatternContent { get; }

    /// <summary>
    /// Gets the stroke-specific styling (line width, cap, join, miter limit, dash). Non-null when
    /// <see cref="Style"/> is <see cref="PdfPaintStyle.Stroke"/>; null for fill paints.
    /// </summary>
    public PdfStrokeStyle? StrokeStyle { get; }

    /// <summary>
    /// True if this paint represents a pattern (colored or uncolored), otherwise false for solid colors.
    /// </summary>
    public bool IsPattern => PatternContent != null;

    /// <summary>
    /// Returns <see cref="StrokeStyle"/>, guaranteed non-null because <see cref="Style"/> is
    /// <see cref="PdfPaintStyle.Stroke"/>. Throws if called on a fill paint.
    /// </summary>
    public PdfStrokeStyle RequireStrokeStyle()
    {
        if (StrokeStyle == null)
        {
            throw new InvalidOperationException($"{nameof(StrokeStyle)} is only available on paints with {nameof(PdfPaintStyle)}.{nameof(PdfPaintStyle.Stroke)}.");
        }

        return StrokeStyle;
    }

    /// <summary>
    /// Returns a copy of this paint with <see cref="ColorSpace"/> and <see cref="Color"/> replaced, clearing any
    /// pattern.
    /// </summary>
    public PdfPaint WithSolidColor(PdfColorSpaceConverter colorSpace, in PdfColor color)
    {
        if (colorSpace == null)
        {
            throw new ArgumentNullException(nameof(colorSpace));
        }

        return new PdfPaint(
            Style,
            colorSpace,
            color,
            Alpha,
            RenderingIntent,
            UseBlackPointCompensation,
            TransferFunction,
            BlendMode,
            Overprint,
            OverprintMode,
            null,
            StrokeStyle,
            AlphaIsShape);
    }

    /// <summary>
    /// Returns a copy of this paint with <see cref="ColorSpace"/> replaced and no <see cref="Color"/>, for content that
    /// carries its own colors in <paramref name="colorSpace"/>.
    /// </summary>
    public PdfPaint WithColorSpace(PdfColorSpaceConverter colorSpace)
    {
        if (colorSpace == null)
        {
            throw new ArgumentNullException(nameof(colorSpace));
        }

        return new PdfPaint(
            Style,
            colorSpace,
            PdfColor.Empty,
            Alpha,
            RenderingIntent,
            UseBlackPointCompensation,
            TransferFunction,
            BlendMode,
            Overprint,
            OverprintMode,
            PatternContent,
            StrokeStyle,
            AlphaIsShape);
    }

    /// <summary>
    /// Returns a copy of this paint with <see cref="Alpha"/> replaced.
    /// </summary>
    public PdfPaint WithAlpha(float alpha)
    {
        return new(
            Style,
            ColorSpace,
            Color,
            alpha,
            RenderingIntent,
            UseBlackPointCompensation,
            TransferFunction,
            BlendMode,
            Overprint,
            OverprintMode,
            PatternContent,
            StrokeStyle,
            AlphaIsShape);
    }

    /// <summary>
    /// Returns a copy of this paint with <see cref="BlendMode"/> replaced.
    /// </summary>
    public PdfPaint WithBlendMode(PdfBlendMode blendMode)
    {
        return new(
            Style,
            ColorSpace,
            Color,
            Alpha,
            RenderingIntent,
            UseBlackPointCompensation,
            TransferFunction,
            blendMode,
            Overprint,
            OverprintMode,
            PatternContent,
            StrokeStyle,
            AlphaIsShape);
    }

    /// <summary>
    /// Returns a copy of this paint with <see cref="StrokeStyle"/> replaced. Only valid on stroke paints.
    /// </summary>
    public PdfPaint WithStrokeStyle(PdfStrokeStyle strokeStyle)
    {
        if (Style != PdfPaintStyle.Stroke)
        {
            throw new InvalidOperationException($"{nameof(WithStrokeStyle)} is only available on paints with {nameof(PdfPaintStyle)}.{nameof(PdfPaintStyle.Stroke)}.");
        }

        return new PdfPaint(
            Style,
            ColorSpace,
            Color,
            Alpha,
            RenderingIntent,
            UseBlackPointCompensation,
            TransferFunction,
            BlendMode,
            Overprint,
            OverprintMode,
            PatternContent,
            strokeStyle ?? throw new ArgumentNullException(nameof(strokeStyle)),
            AlphaIsShape);
    }

    /// <summary>
    /// Returns a copy of this paint with <see cref="RenderingIntent"/> replaced.
    /// </summary>
    internal PdfPaint WithRenderingIntent(PdfRenderingIntent renderingIntent)
    {
        return new(
            Style,
            ColorSpace,
            Color,
            Alpha,
            renderingIntent,
            UseBlackPointCompensation,
            TransferFunction,
            BlendMode,
            Overprint,
            OverprintMode,
            PatternContent,
            StrokeStyle,
            AlphaIsShape);
    }

    /// <summary>
    /// Returns a copy of this paint with <see cref="PatternContent"/> replaced.
    /// </summary>
    internal PdfPaint WithPatternContent(PdfPatternContent patternContent)
    {
        return new(
            Style,
            ColorSpace,
            Color,
            Alpha,
            RenderingIntent,
            UseBlackPointCompensation,
            TransferFunction,
            BlendMode,
            Overprint,
            OverprintMode,
            patternContent,
            StrokeStyle,
            AlphaIsShape);
    }

    /// <summary>
    /// Returns a copy of this paint with <see cref="RenderingIntent"/>, <see cref="UseBlackPointCompensation"/> and
    /// <see cref="TransferFunction"/> replaced.
    /// </summary>
    public PdfPaint WithColorConversion(PdfRenderingIntent renderingIntent, bool useBlackPointCompensation, PdfTransferFunction? transferFunction)
    {
        return new(
            Style,
            ColorSpace,
            Color,
            Alpha,
            renderingIntent,
            useBlackPointCompensation,
            transferFunction,
            BlendMode,
            Overprint,
            OverprintMode,
            PatternContent,
            StrokeStyle,
            AlphaIsShape);
    }

    /// <summary>
    /// Returns a copy of this paint with every field present in <paramref name="parameters"/> (from a <c>gs</c>
    /// ExtGState application) applied: alpha (ca for fill paints, CA for stroke paints), blend mode, overprint
    /// (op/OP), overprint mode (OPM), rendering intent, black point compensation, transfer function and stroke styling. Fields absent from
    /// <paramref name="parameters"/> are left unchanged.
    /// Returns this instance unchanged when nothing in <paramref name="parameters"/> applies.
    /// </summary>
    internal PdfPaint WithGraphicsState(PdfGraphicsStateParameters parameters)
    {
        bool isStroke = Style == PdfPaintStyle.Stroke;
        float? alpha = isStroke ? parameters.StrokeAlpha : parameters.FillAlpha;
        bool? overprint = isStroke ? parameters.OverprintStroke : parameters.OverprintFill;
        PdfStrokeStyle? strokeStyle = StrokeStyle?.WithGraphicsState(parameters);
        bool changesTransferFunction = parameters.TransferFunction != null || parameters.ShouldUnsetTransferFunction;

        if (alpha == null
            && parameters.AlphaIsShape == null
            && overprint == null
            && parameters.OverprintMode == null
            && parameters.BlendMode == null
            && parameters.PdfRenderingIntent == null
            && parameters.UseBlackPtComp == null
            && !changesTransferFunction
            && ReferenceEquals(strokeStyle, StrokeStyle))
        {
            return this;
        }

        bool useBlackPointCompensation = UseBlackPointCompensation;
        if (parameters.UseBlackPtComp != null)
        {
            useBlackPointCompensation = parameters.UseBlackPtComp.Value != PdfBlackPointCompensation.Off;
        }

        PdfTransferFunction? transferFunction = TransferFunction;
        if (changesTransferFunction)
        {
            transferFunction = parameters.TransferFunction;
        }

        return new PdfPaint(
            Style,
            ColorSpace,
            Color,
            alpha ?? Alpha,
            parameters.PdfRenderingIntent ?? RenderingIntent,
            useBlackPointCompensation,
            transferFunction,
            parameters.BlendMode ?? BlendMode,
            overprint ?? Overprint,
            parameters.OverprintMode ?? OverprintMode,
            PatternContent,
            strokeStyle,
            parameters.AlphaIsShape ?? AlphaIsShape);
    }
}
