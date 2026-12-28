using System;
using System.Runtime.CompilerServices;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Pattern;
using PdfPixel.Rendering;
using PdfPixel.Transparency;

namespace PdfPixel.Color.Paint;

/// <summary>
/// Represents the current paint (color or pattern) for stroke/fill operations, plus the paint-level
/// state of that operation (alpha, blend mode, overprint, stroke styling).
/// Immutable; the <c>With*</c> methods return a new instance. Two paints are equal when they have the same style,
/// color space, color, pattern and paint-level values; color spaces, patterns and transfer functions compare as the
/// same instance, which a document resolves once per object.
/// </summary>
public sealed class PdfPaint : IEquatable<PdfPaint>
{
    private readonly PaintState _ownState;
    private readonly PaintState _state;

    private PdfPaint(
        PdfPaintStyle style,
        PdfColorSpaceConverter colorSpace,
        in PdfColor color,
        PdfPattern? pattern,
        in PaintState ownState)
    {
        Style = style;
        ColorSpace = colorSpace;
        Color = color;
        Pattern = pattern;
        _ownState = ownState;
        _state = ownState;

        // The graphics state of a shading pattern is in effect while the pattern is painted, over the one the content
        // stream sets (ISO 32000-2, Table 75).
        if (pattern is PdfShadingPattern { ExtGState: not null } shadingPattern)
        {
            _state = ownState.Apply(shadingPattern.ExtGState, isStroke: style == PdfPaintStyle.Stroke);
        }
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

    private PdfPaint(PdfPaintStyle style, PdfStrokeStyle? strokeStyle)
        : this(
            style,
            PdfDeviceGrayColorSpaceConverter.Instance,
            new PdfColor(PdfDeviceGrayColorSpaceConverter.Instance.GetInitialComponents()),
            pattern: null,
            new PaintState(
                alpha: 1f,
                alphaIsShape: false,
                PdfRenderingIntent.RelativeColorimetric,
                useBlackPointCompensation: true,
                transferFunction: null,
                PdfBlendMode.Normal,
                overprint: false,
                PdfOverprintMode.Standard,
                strokeStyle))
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
    /// Gets the pattern the color selects, or <see langword="null"/> for a solid color paint. While the paint holds a
    /// shading pattern with a graphics state, the paint-level values that graphics state sets are its values.
    /// </summary>
    public PdfPattern? Pattern { get; }

    /// <summary>
    /// Gets the alpha constant (ca for fill paints, CA for stroke paints).
    /// </summary>
    public float Alpha => _state.Alpha;

    /// <summary>
    /// Gets the alpha source flag (AIS): true when the alpha constant and the soft mask are shape, false when opacity.
    /// </summary>
    public bool AlphaIsShape => _state.AlphaIsShape;

    /// <summary>
    /// Gets the rendering intent the color is converted with.
    /// </summary>
    public PdfRenderingIntent RenderingIntent => _state.RenderingIntent;

    /// <summary>
    /// Gets whether black point compensation is applied when the color is converted.
    /// </summary>
    public bool UseBlackPointCompensation => _state.UseBlackPointCompensation;

    /// <summary>
    /// Gets the transfer function (TR) applied to the converted color, or null when none applies.
    /// </summary>
    public PdfTransferFunction? TransferFunction => _state.TransferFunction;

    /// <summary>
    /// Gets the blend mode (BM) used when compositing this paint.
    /// </summary>
    public PdfBlendMode BlendMode => _state.BlendMode;

    /// <summary>
    /// Gets the overprint flag (OP for stroke, op for fill) for this paint.
    /// </summary>
    public bool Overprint => _state.Overprint;

    /// <summary>
    /// Gets the overprint mode (OPM), which applies only while <see cref="Overprint"/> is set.
    /// </summary>
    public PdfOverprintMode OverprintMode => _state.OverprintMode;

    /// <summary>
    /// Gets the stroke-specific styling (line width, cap, join, miter limit, dash). Non-null when
    /// <see cref="Style"/> is <see cref="PdfPaintStyle.Stroke"/>; null for fill paints.
    /// </summary>
    public PdfStrokeStyle? StrokeStyle => _state.StrokeStyle;

    /// <summary>
    /// True if this paint represents a pattern (colored or uncolored), otherwise false for solid colors.
    /// </summary>
    public bool IsPattern => Pattern != null;

    /// <summary>
    /// Gets whether the paint composites as opaque Normal: alpha 1 and a blend mode acting as Normal.
    /// </summary>
    public bool IsOpaqueNormal => Alpha == 1 && BlendMode.IsNormal();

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

        return new PdfPaint(Style, colorSpace, color, pattern: null, _ownState);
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

        return new PdfPaint(Style, colorSpace, PdfColor.Empty, Pattern, _ownState);
    }

    /// <summary>
    /// Returns a copy of this paint with <see cref="Alpha"/> replaced.
    /// </summary>
    public PdfPaint WithAlpha(float alpha)
        => new(Style, ColorSpace, Color, Pattern, _ownState.WithAlpha(alpha));

    /// <summary>
    /// Returns a copy of this paint with <see cref="BlendMode"/> replaced.
    /// </summary>
    public PdfPaint WithBlendMode(PdfBlendMode blendMode)
        => new(Style, ColorSpace, Color, Pattern, _ownState.WithBlendMode(blendMode));

    /// <summary>
    /// Returns a copy of this paint with <see cref="StrokeStyle"/> replaced. Only valid on stroke paints.
    /// </summary>
    public PdfPaint WithStrokeStyle(PdfStrokeStyle strokeStyle)
    {
        if (Style != PdfPaintStyle.Stroke)
        {
            throw new InvalidOperationException($"{nameof(WithStrokeStyle)} is only available on paints with {nameof(PdfPaintStyle)}.{nameof(PdfPaintStyle.Stroke)}.");
        }

        if (strokeStyle == null)
        {
            throw new ArgumentNullException(nameof(strokeStyle));
        }

        return new PdfPaint(Style, ColorSpace, Color, Pattern, _ownState.WithStrokeStyle(strokeStyle));
    }

    /// <summary>
    /// Returns a copy of this paint with <see cref="RenderingIntent"/> replaced.
    /// </summary>
    internal PdfPaint WithRenderingIntent(PdfRenderingIntent renderingIntent)
        => new(Style, ColorSpace, Color, Pattern, _ownState.WithColorConversion(renderingIntent, _ownState.UseBlackPointCompensation, _ownState.TransferFunction));

    /// <summary>
    /// Returns a copy of this paint with <see cref="Pattern"/> replaced. An uncolored tiling pattern is painted in
    /// <see cref="Color"/>; any other pattern has its own colors.
    /// </summary>
    public PdfPaint WithPattern(PdfPattern pattern)
    {
        if (pattern == null)
        {
            throw new ArgumentNullException(nameof(pattern));
        }

        return new PdfPaint(Style, ColorSpace, Color, pattern, _ownState);
    }

    /// <summary>
    /// Returns a copy of this paint with <see cref="RenderingIntent"/>, <see cref="UseBlackPointCompensation"/> and
    /// <see cref="TransferFunction"/> replaced.
    /// </summary>
    public PdfPaint WithColorConversion(PdfRenderingIntent renderingIntent, bool useBlackPointCompensation, PdfTransferFunction? transferFunction)
        => new(Style, ColorSpace, Color, Pattern, _ownState.WithColorConversion(renderingIntent, useBlackPointCompensation, transferFunction));

    /// <summary>
    /// Returns a copy of this paint with every field present in <paramref name="parameters"/> (from a <c>gs</c>
    /// ExtGState application) applied: alpha (ca for fill paints, CA for stroke paints), blend mode, overprint
    /// (op/OP), overprint mode (OPM), rendering intent, black point compensation, transfer function and stroke styling. Fields absent from
    /// <paramref name="parameters"/> are left unchanged. The graphics state of a shading pattern the paint holds stays in
    /// effect over them.
    /// Returns this instance unchanged when nothing in <paramref name="parameters"/> applies.
    /// </summary>
    internal PdfPaint WithGraphicsState(PdfGraphicsStateParameters parameters)
    {
        bool isStroke = Style == PdfPaintStyle.Stroke;

        if (!PaintState.Changes(parameters, isStroke, _ownState.StrokeStyle))
        {
            return this;
        }

        return new PdfPaint(Style, ColorSpace, Color, Pattern, _ownState.Apply(parameters, isStroke));
    }

    /// <inheritdoc />
    public bool Equals(PdfPaint? other)
    {
        return other != null
            && Style == other.Style
            && ReferenceEquals(ColorSpace, other.ColorSpace)
            && ReferenceEquals(Pattern, other.Pattern)
            && Color.Equals(other.Color)
            && _ownState.Equals(other._ownState);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as PdfPaint);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Style,
            RuntimeHelpers.GetHashCode(ColorSpace),
            RuntimeHelpers.GetHashCode(Pattern),
            Color.GetHashCode(),
            _ownState.GetHashCode());
    }

    /// <summary>
    /// The paint-level values a graphics state sets.
    /// </summary>
    private readonly struct PaintState : IEquatable<PaintState>
    {
        public PaintState(
            float alpha,
            bool alphaIsShape,
            PdfRenderingIntent renderingIntent,
            bool useBlackPointCompensation,
            PdfTransferFunction? transferFunction,
            PdfBlendMode blendMode,
            bool overprint,
            PdfOverprintMode overprintMode,
            PdfStrokeStyle? strokeStyle)
        {
            Alpha = alpha;
            AlphaIsShape = alphaIsShape;
            RenderingIntent = renderingIntent;
            UseBlackPointCompensation = useBlackPointCompensation;
            TransferFunction = transferFunction;
            BlendMode = blendMode;
            Overprint = overprint;
            OverprintMode = overprintMode;
            StrokeStyle = strokeStyle;
        }

        public float Alpha { get; }

        public bool AlphaIsShape { get; }

        public PdfRenderingIntent RenderingIntent { get; }

        public bool UseBlackPointCompensation { get; }

        public PdfTransferFunction? TransferFunction { get; }

        public PdfBlendMode BlendMode { get; }

        public bool Overprint { get; }

        public PdfOverprintMode OverprintMode { get; }

        public PdfStrokeStyle? StrokeStyle { get; }

        public PaintState WithAlpha(float alpha)
            => new(alpha, AlphaIsShape, RenderingIntent, UseBlackPointCompensation, TransferFunction, BlendMode, Overprint, OverprintMode, StrokeStyle);

        public PaintState WithBlendMode(PdfBlendMode blendMode)
            => new(Alpha, AlphaIsShape, RenderingIntent, UseBlackPointCompensation, TransferFunction, blendMode, Overprint, OverprintMode, StrokeStyle);

        public PaintState WithStrokeStyle(PdfStrokeStyle strokeStyle)
            => new(Alpha, AlphaIsShape, RenderingIntent, UseBlackPointCompensation, TransferFunction, BlendMode, Overprint, OverprintMode, strokeStyle);

        public PaintState WithColorConversion(PdfRenderingIntent renderingIntent, bool useBlackPointCompensation, PdfTransferFunction? transferFunction)
            => new(Alpha, AlphaIsShape, renderingIntent, useBlackPointCompensation, transferFunction, BlendMode, Overprint, OverprintMode, StrokeStyle);

        /// <summary>
        /// Returns these values with every field present in <paramref name="parameters"/> applied.
        /// </summary>
        public PaintState Apply(PdfGraphicsStateParameters parameters, bool isStroke)
        {
            float? alpha = isStroke ? parameters.StrokeAlpha : parameters.FillAlpha;
            bool? overprint = isStroke ? parameters.OverprintStroke : parameters.OverprintFill;
            PdfStrokeStyle? strokeStyle = StrokeStyle;

            if (strokeStyle != null)
            {
                strokeStyle = parameters.ApplyToStrokeStyle(strokeStyle);
            }

            bool useBlackPointCompensation = UseBlackPointCompensation;
            if (parameters.UseBlackPtComp != null)
            {
                useBlackPointCompensation = parameters.UseBlackPtComp.Value != PdfBlackPointCompensation.Off;
            }

            PdfTransferFunction? transferFunction = TransferFunction;
            if (parameters.TransferFunction != null)
            {
                transferFunction = parameters.TransferFunction;
            }

            return new PaintState(
                alpha ?? Alpha,
                parameters.AlphaIsShape ?? AlphaIsShape,
                parameters.PdfRenderingIntent ?? RenderingIntent,
                useBlackPointCompensation,
                transferFunction,
                parameters.BlendMode ?? BlendMode,
                overprint ?? Overprint,
                parameters.OverprintMode ?? OverprintMode,
                strokeStyle);
        }

        /// <summary>
        /// Returns whether <paramref name="parameters"/> sets any paint-level value.
        /// </summary>
        public static bool Changes(PdfGraphicsStateParameters parameters, bool isStroke, PdfStrokeStyle? strokeStyle)
        {
            float? alpha = isStroke ? parameters.StrokeAlpha : parameters.FillAlpha;
            bool? overprint = isStroke ? parameters.OverprintStroke : parameters.OverprintFill;

            return alpha != null
                || parameters.AlphaIsShape != null
                || overprint != null
                || parameters.OverprintMode != null
                || parameters.BlendMode != null
                || parameters.PdfRenderingIntent != null
                || parameters.UseBlackPtComp != null
                || parameters.TransferFunction != null
                || (strokeStyle != null && !ReferenceEquals(parameters.ApplyToStrokeStyle(strokeStyle), strokeStyle));
        }

        public bool Equals(PaintState other)
        {
            return Alpha == other.Alpha
                && AlphaIsShape == other.AlphaIsShape
                && RenderingIntent == other.RenderingIntent
                && UseBlackPointCompensation == other.UseBlackPointCompensation
                && ReferenceEquals(TransferFunction, other.TransferFunction)
                && BlendMode == other.BlendMode
                && Overprint == other.Overprint
                && OverprintMode == other.OverprintMode
                && Equals(StrokeStyle, other.StrokeStyle);
        }

        public override bool Equals(object? obj) => obj is PaintState other && Equals(other);

        public override int GetHashCode()
        {
            HashCode hash = new();
            hash.Add(Alpha);
            hash.Add(AlphaIsShape);
            hash.Add(RenderingIntent);
            hash.Add(UseBlackPointCompensation);
            hash.Add(RuntimeHelpers.GetHashCode(TransferFunction));
            hash.Add(BlendMode);
            hash.Add(Overprint);
            hash.Add(OverprintMode);
            hash.Add(StrokeStyle);

            return hash.ToHashCode();
        }
    }
}
