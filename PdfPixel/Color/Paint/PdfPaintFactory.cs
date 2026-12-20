using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Transform;
using PdfPixel.Commands;
using PdfPixel.Pattern;
using PdfPixel.Rendering;
using PdfPixel.Transparency;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Color.Paint;

/// <summary>
/// Factory for creating <see cref="PdfPaint"/> instances for PDF rendering.
/// </summary>
internal static class PdfPaintFactory
{
    /// <summary>
    /// DeviceGray level of white.
    /// </summary>
    public const float WhiteGray = 1f;

    /// <summary>
    /// Layer paint for composition operations, all blending and composing operations are delegated to layer.
    /// Alpha and blend mode come from the current fill paint; the color itself is irrelevant (opaque white)
    /// since the layer only exists to carry compositing parameters.
    /// </summary>
    public static PdfPaint CreateCompositionLayerPaint(PdfGraphicsState state)
    {
        PdfPaint fillPaint = state.FillPaint;
        return WithGray(new PdfPaint(PdfPaintStyle.Fill), WhiteGray)
            .WithAlpha(fillPaint.Alpha)
            .WithBlendMode(fillPaint.BlendMode);
    }

    /// <summary>
    /// Returns the paint one operation paints with in <paramref name="state"/>: <paramref name="paint"/> when
    /// <paramref name="pattern"/> is <see langword="null"/>, otherwise <paramref name="paint"/> with the content
    /// <paramref name="pattern"/> paints, or <see langword="null"/> when the pattern paints nothing.
    /// </summary>
    /// <param name="paint">The paint of the operation.</param>
    /// <param name="pattern">The pattern the color selects, or <see langword="null"/>.</param>
    /// <param name="state">The graphics state the operation paints in.</param>
    public static PdfPaint? ResolvePaint(PdfPaint paint, PdfPattern? pattern, PdfGraphicsState state)
    {
        if (pattern == null)
        {
            return paint;
        }

        PdfPatternContent? content = PdfPatternContent.FromPattern(pattern, state);

        if (content == null)
        {
            return null;
        }
        else if (pattern is PdfShadingPattern shadingPattern && shadingPattern.ExtGState != null)
        {
            // The pattern's graphics state is in effect while its shading is painted (ISO 32000-2, Table 75).
            return paint.WithGraphicsState(shadingPattern.ExtGState).WithPatternContent(content);
        }
        else
        {
            return paint.WithPatternContent(content);
        }
    }

    /// <summary>
    /// Returns <paramref name="paint"/> with its color replaced by <paramref name="gray"/> in DeviceGray, with no device
    /// color mapping, clearing any pattern.
    /// </summary>
    /// <param name="paint">The paint to recolor.</param>
    /// <param name="gray">The gray level, 0 for black and 1 for white.</param>
    public static PdfPaint WithGray(PdfPaint paint, float gray)
        => paint.WithSolidColor(PdfDeviceGrayColorSpaceConverter.Instance, new PdfColor([gray]));

    /// <summary>
    /// Creates opaque background paint of <paramref name="color"/> in <paramref name="colorSpace"/>, converted with the
    /// color conversion of the fill paint of <paramref name="state"/>.
    /// Antialiasing is deferred to command Execute time via <see cref="Commands.Execution.PdfCommandExecutionContext"/>.
    /// </summary>
    /// <param name="state">Graphics state the background is drawn in.</param>
    /// <param name="colorSpace">Color space the background color is given in.</param>
    /// <param name="color">Background color.</param>
    public static PdfPaint CreateBackgroundPaint(PdfGraphicsState state, PdfColorSpaceConverter colorSpace, in PdfColor color)
    {
        PdfPaint fillPaint = state.FillPaint;

        return new PdfPaint(PdfPaintStyle.Fill)
            .WithColorConversion(fillPaint.RenderingIntent, fillPaint.UseBlackPointCompensation, fillPaint.TransferFunction)
            .WithSolidColor(colorSpace, color);
    }
}
