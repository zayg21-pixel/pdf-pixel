using PdfPixel.Annotations;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Transparency;
using System;
using System.Numerics;

namespace PdfPixel.Annotations.Rendering;

/// <summary>
/// Single entry point for constructing annotation fallback-rendering paints, so every annotation's
/// paint construction is easy to find in one place. Annotations with genuinely specialized styling
/// (a fixed blend mode, a computed color) get their own dedicated method; plain stroke paints
/// share the generic methods below.
/// </summary>
internal static class PdfAnnotationPaintFactory
{
    private const float BevelLightOpacity = 0.7f;
    private const float BevelShadeOpacity = 0.25f;
    private const float PressedOpacity = 0.16f;

    // Amount of black above which a background counts as dark.
    private const float DarkInk = 0.5f;

    private static readonly Vector4 InkWeights = new(0.3f, 0.59f, 0.11f, 1f);

    /// <summary>
    /// Resolves an annotation color to a fill paint in the device color space its component count selects.
    /// </summary>
    /// <param name="color">The color from the annotation.</param>
    /// <returns>The fill paint of the color, or null when there is no color or its component count selects no color space.</returns>
    public static PdfPaint? ResolvePaint(PdfColor? color)
    {
        if (color == null || color.Value.GetDeviceColorSpace() == null)
        {
            return null;
        }

        return CreatePaint(color.Value);
    }

    /// <summary>
    /// Resolves an annotation color to a fill paint of the inverted color, one in DeviceCMYK to DeviceRGB.
    /// </summary>
    /// <param name="color">The color from the annotation.</param>
    /// <returns>The fill paint, or null when there is no color or its component count selects no color space.</returns>
    public static PdfPaint? ResolveInvertedPaint(PdfColor? color)
    {
        if (color == null)
        {
            return null;
        }

        ReadOnlySpan<float> components = color.Value.Components.Span;

        switch (components.Length)
        {
            case 1:
            {
                return CreatePaint(new PdfColor([1f - components[0]]));
            }
            case 3:
            {
                return CreatePaint(new PdfColor([1f - components[0], 1f - components[1], 1f - components[2]]));
            }
            case 4:
            {
                // DeviceRGB is the inverse of each ink and the black together (ISO 32000-2 10.4.2.5).
                float red = Math.Min(1f, components[0] + components[3]);
                float green = Math.Min(1f, components[1] + components[3]);
                float blue = Math.Min(1f, components[2] + components[3]);

                return CreatePaint(new PdfColor([red, green, blue]));
            }
            default:
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Creates the fill paint of a fixed color of the fallback rendering in DeviceGray, DeviceRGB or DeviceCMYK by its
    /// component count.
    /// </summary>
    /// <param name="color">A color of one, three or four components.</param>
    public static PdfPaint CreatePaint(in PdfColor color)
    {
        PdfColorSpaceConverter colorSpace = color.GetDeviceColorSpace()
            ?? throw new ArgumentException("An annotation color has one, three or four components.", nameof(color));

        return new PdfPaint(PdfPaintStyle.Fill).WithSolidColor(colorSpace, color);
    }

    /// <summary>
    /// Creates the paint a group is composited with, or null when content of <paramref name="opacity"/> and
    /// <paramref name="blendMode"/> needs no group.
    /// </summary>
    public static PdfPaint? CreateGroupPaint(float opacity, PdfBlendMode blendMode)
    {
        if (opacity >= 1f && blendMode.IsNormal())
        {
            return null;
        }

        return PdfPaintFactory.WithGray(new PdfPaint(PdfPaintStyle.Fill), PdfPaintFactory.WhiteGray)
            .WithAlpha(opacity)
            .WithBlendMode(blendMode);
    }

    /// <summary>
    /// Fill paint that inverts the colors beneath it.
    /// </summary>
    public static PdfPaint CreateInvertFillPaint()
        => PdfPaintFactory.WithGray(new PdfPaint(PdfPaintStyle.Fill), PdfPaintFactory.WhiteGray).WithBlendMode(PdfBlendMode.Difference);

    /// <summary>
    /// Stroke paint of <paramref name="strokeStyle"/> that inverts the colors beneath it.
    /// </summary>
    public static PdfPaint CreateInvertStrokePaint(PdfStrokeStyle strokeStyle)
        => PdfPaintFactory.WithGray(new PdfPaint(strokeStyle), PdfPaintFactory.WhiteGray).WithBlendMode(PdfBlendMode.Difference);

    /// <summary>
    /// Fill paint that lightens the colors beneath it, for the lit side of a beveled or inset border.
    /// </summary>
    public static PdfPaint CreateLightPaint()
        => PdfPaintFactory.WithGray(new PdfPaint(PdfPaintStyle.Fill), PdfPaintFactory.WhiteGray).WithAlpha(BevelLightOpacity);

    /// <summary>
    /// Fill paint that darkens the colors beneath it, for the shaded side of a beveled or inset border.
    /// </summary>
    public static PdfPaint CreateShadePaint()
        => PdfPaintFactory.WithGray(new PdfPaint(PdfPaintStyle.Fill), gray: 0f).WithAlpha(BevelShadeOpacity);

    /// <summary>
    /// Fill paint that tints a pressed field: lighter on a dark background, darker on any other.
    /// </summary>
    /// <param name="backgroundColor">The color of the background, or null when there is none or it is not known.</param>
    public static PdfPaint CreatePressedPaint(PdfColor? backgroundColor)
    {
        float gray = (IsDark(backgroundColor)) ? PdfPaintFactory.WhiteGray : 0f;

        return PdfPaintFactory.WithGray(new PdfPaint(PdfPaintStyle.Fill), gray).WithAlpha(PressedOpacity);
    }

    /// <summary>
    /// Plain stroke paint using default stroke styling (width 1, Butt cap, Miter join, no dash/border effect).
    /// </summary>
    public static PdfPaint CreateStrokePaint(PdfPaint paint) => CreateStrokePaint(paint, new PdfStrokeStyle());

    /// <summary>
    /// Plain stroke paint with a specific line width; otherwise default stroke styling
    /// (Butt cap, Miter join, no dash/border effect).
    /// </summary>
    public static PdfPaint CreateStrokePaint(PdfPaint paint, float lineWidth)
    {
        PdfStrokeStyle strokeStyle = new(lineWidth: lineWidth);
        return CreateStrokePaint(paint, strokeStyle);
    }

    /// <summary>
    /// Stroke paint from a fully resolved stroke style. Color is the only piece resolved at render time
    /// (it depends on the page's color space); width, cap, join, and dash are expected to already be
    /// set on <paramref name="strokeStyle"/>.
    /// </summary>
    public static PdfPaint CreateStrokePaint(PdfPaint paint, PdfStrokeStyle strokeStyle)
        => new PdfPaint(strokeStyle).WithSolidColor(paint.ColorSpace, paint.Color).WithAlpha(paint.Alpha).WithBlendMode(paint.BlendMode);

    /// <summary>
    /// Stroke paint from a fully resolved stroke style plus a parsed annotation border effect (BE entry).
    /// </summary>
    public static PdfPaint CreateStrokePaint(PdfPaint paint, PdfStrokeStyle strokeStyle, in PdfAnnotationBorderEffect borderEffect)
    {
        switch (borderEffect.Type)
        {
            case PdfAnnotationBorderEffectType.Cloudy when borderEffect.Intensity > 0f:
                return CreateStrokePaint(paint, strokeStyle.WithLineJoin(PdfStrokeJoin.Round));

            default:
                return CreateStrokePaint(paint, strokeStyle);
        }
    }

    /// <summary>
    /// Returns whether an annotation color is dark by its gray level (ISO 32000-2 10.4.2), false when its component count
    /// selects no color space.
    /// </summary>
    private static bool IsDark(PdfColor? color)
    {
        if (color == null)
        {
            return false;
        }

        ReadOnlySpan<float> components = color.Value.Components.Span;
        Vector4 inks;

        switch (components.Length)
        {
            case 1:
            {
                inks = new Vector4(new Vector3(1f - components[0]), 0f);
                break;
            }
            case 3:
            {
                inks = new Vector4(1f - components[0], 1f - components[1], 1f - components[2], 0f);
                break;
            }
            case 4:
            {
                inks = new Vector4(components[0], components[1], components[2], components[3]);
                break;
            }
            default:
            {
                return false;
            }
        }

        return Vector4.Dot(inks, InkWeights) > DarkInk;
    }
}
