using Microsoft.Extensions.Logging;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Parsing;
using System;
using PdfPixel.Objects;
using PdfPixel.Pattern;

namespace PdfPixel.Rendering.Operators;

/// <summary>
/// Handles color space and color setting operators (stroking and non-stroking).
/// Converted to instance implementation conforming to <see cref="IOperatorProcessor"/>.
/// </summary>
internal sealed class ColorOperators : IOperatorProcessor
{
    private readonly PdfValueList<PdfContentStreamValue> _operandStack;
    private readonly IPdfContentHost _host;
    private readonly ILogger<ColorOperators> _logger;

    public ColorOperators(PdfValueList<PdfContentStreamValue> operandStack, IPdfContentHost host)
    {
        _operandStack = operandStack;
        _host = host;
        _logger = host.Document.LoggerFactory.CreateLogger<ColorOperators>();
    }

    public bool ProcessOperator(PdfOperator op, in PdfParseContext context, ref PdfGraphicsState graphicsState)
    {
        switch (op)
        {
            case PdfOperator.FillGray:
            case PdfOperator.FillRgb:
            case PdfOperator.FillCmyk:
            {
                ProcessDeviceFillColor(op, graphicsState);
                break;
            }
            case PdfOperator.StrokeGray:
            case PdfOperator.StrokeRgb:
            case PdfOperator.StrokeCmyk:
            {
                ProcessDeviceStrokeColor(op, graphicsState);
                break;
            }
            case PdfOperator.FillColorSpace:
            {
                ProcessSetFillColorSpace(context, graphicsState);
                break;
            }
            case PdfOperator.StrokeColorSpace:
            {
                ProcessSetStrokeColorSpace(context, graphicsState);
                break;
            }
            case PdfOperator.FillColor:
            {
                ProcessSetFillColor(graphicsState);
                break;
            }
            case PdfOperator.StrokeColor:
            {
                ProcessSetStrokeColor(graphicsState);
                break;
            }
            case PdfOperator.FillColorN:
            {
                ProcessSetFillColorN(context, graphicsState);
                break;
            }
            case PdfOperator.StrokeColorN:
            {
                ProcessSetStrokeColorN(context, graphicsState);
                break;
            }
            default:
            {
                return false;
            }
        }

        return true;
    }

    private void ProcessDeviceFillColor(PdfOperator op, PdfGraphicsState state)
    {
        int expected;
        PdfColorSpaceType space;
        switch (op)
        {
            case PdfOperator.FillGray:
            {
                expected = 1;
                space = PdfColorSpaceType.DeviceGray;
                break;
            }
            case PdfOperator.FillRgb:
            {
                expected = 3;
                space = PdfColorSpaceType.DeviceRGB;
                break;
            }
            case PdfOperator.FillCmyk:
            {
                expected = 4;
                space = PdfColorSpaceType.DeviceCMYK;
                break;
            }
            default:
            {
                return;
            }
        }

        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(expected);
        if (operands.Length < expected && expected > 1)
        {
            return;
        }

        PdfColorSpaceConverter converter = PdfColorSpaceResolver.ResolveDeviceConverter(space);

        var components = new float[converter.Components];
        for (int componentIndex = 0; componentIndex < components.Length && componentIndex < operands.Length; componentIndex++)
        {
            components[componentIndex] = operands[componentIndex].AsFloat() ?? 0f;
        }

        state.FillPaint = state.FillPaint.WithSolidColor(converter, new PdfColor(components));
    }

    private void ProcessDeviceStrokeColor(PdfOperator op, PdfGraphicsState state)
    {
        int expected;
        PdfColorSpaceType space;
        switch (op)
        {
            case PdfOperator.StrokeGray:
            {
                expected = 1;
                space = PdfColorSpaceType.DeviceGray;
                break;
            }
            case PdfOperator.StrokeRgb:
            {
                expected = 3;
                space = PdfColorSpaceType.DeviceRGB;
                break;
            }
            case PdfOperator.StrokeCmyk:
            {
                expected = 4;
                space = PdfColorSpaceType.DeviceCMYK;
                break;
            }
            default:
            {
                return;
            }
        }

        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(expected);
        if (operands.Length < expected && expected > 1)
        {
            return;
        }

        PdfColorSpaceConverter converter = PdfColorSpaceResolver.ResolveDeviceConverter(space);

        var components = new float[converter.Components];
        for (int componentIndex = 0; componentIndex < components.Length && componentIndex < operands.Length; componentIndex++)
        {
            components[componentIndex] = operands[componentIndex].AsFloat() ?? 0f;
        }

        state.StrokePaint = state.StrokePaint.WithSolidColor(converter, new PdfColor(components));
    }

    private void ProcessSetFillColor(PdfGraphicsState state)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(_operandStack.Count);
        if (operands.Length == 0)
        {
            return;
        }

        PdfPaint fillPaint = state.FillPaint;
        var components = new float[fillPaint.ColorSpace.Components];
        for (int componentIndex = 0; componentIndex < components.Length && componentIndex < operands.Length; componentIndex++)
        {
            components[componentIndex] = operands[componentIndex].AsFloat() ?? 0f;
        }

        state.FillPaint = fillPaint.WithSolidColor(fillPaint.ColorSpace, new PdfColor(components));
    }

    private void ProcessSetStrokeColor(PdfGraphicsState state)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(_operandStack.Count);
        if (operands.Length == 0)
        {
            return;
        }


        PdfPaint strokePaint = state.StrokePaint;
        var components = new float[strokePaint.ColorSpace.Components];
        for (int componentIndex = 0; componentIndex < components.Length && componentIndex < operands.Length; componentIndex++)
        {
            components[componentIndex] = operands[componentIndex].AsFloat() ?? 0f;
        }

        state.StrokePaint = strokePaint.WithSolidColor(strokePaint.ColorSpace, new PdfColor(components));
    }

    private void ProcessSetFillColorN(in PdfParseContext context, PdfGraphicsState state)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(_operandStack.Count);
        if (operands.Length == 0)
        {
            return;
        }

        PdfPaint fillPaint = state.FillPaint;
        PdfColorSpaceConverter converter = fillPaint.ColorSpace;
        if (converter is PdfPatternColorSpaceConverter)
        {
            PdfString? patternName = operands[operands.Length - 1].GetPdfValue(context).AsName();
            PdfPattern? resolvedPattern = (patternName == null) ? null : _host.Resources.GetPattern(patternName.Value, state);

            state.FillPaint = GetPatternPaint(fillPaint, converter, resolvedPattern, operands);
            return;
        }

        var numericComponents = new float[converter.Components];
        for (int componentIndex = 0; componentIndex < numericComponents.Length && componentIndex < operands.Length; componentIndex++)
        {
            numericComponents[componentIndex] = operands[componentIndex].AsFloat() ?? 0f;
        }

        state.FillPaint = fillPaint.WithSolidColor(converter, new PdfColor(numericComponents));
    }

    private void ProcessSetStrokeColorN(in PdfParseContext context, PdfGraphicsState state)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(_operandStack.Count);
        if (operands.Length == 0)
        {
            return;
        }

        PdfPaint strokePaint = state.StrokePaint;
        PdfColorSpaceConverter converter = strokePaint.ColorSpace;
        if (converter is PdfPatternColorSpaceConverter)
        {
            PdfString? patternName = operands[operands.Length - 1].GetPdfValue(context).AsName();
            PdfPattern? resolvedPattern = (patternName == null) ? null : _host.Resources.GetPattern(patternName.Value, state);

            state.StrokePaint = GetPatternPaint(strokePaint, converter, resolvedPattern, operands);
            return;
        }

        var numericComponents = new float[converter.Components];
        for (int componentIndex = 0; componentIndex < numericComponents.Length && componentIndex < operands.Length; componentIndex++)
        {
            numericComponents[componentIndex] = operands[componentIndex].AsFloat() ?? 0f;
        }

        state.StrokePaint = strokePaint.WithSolidColor(converter, new PdfColor(numericComponents));
    }

    private void ProcessSetFillColorSpace(in PdfParseContext context, PdfGraphicsState state)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(_operandStack.Count);
        if (operands.Length == 0)
        {
            return;
        }

        PdfValue? raw = operands[0].GetPdfValue(context);
        if (raw == null)
        {
            return;
        }

        PdfColorSpaceConverter converter = _host.Resources.ResolveColorSpace(raw, allowsPattern: true) ?? PdfDeviceRgbColorSpaceConverter.Instance;

        state.FillPaint = state.FillPaint.WithSolidColor(converter, new PdfColor(converter.GetInitialComponents()));
    }

    private void ProcessSetStrokeColorSpace(in PdfParseContext context, PdfGraphicsState state)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(_operandStack.Count);
        if (operands.Length == 0)
        {
            return;
        }

        PdfValue? raw = operands[0].GetPdfValue(context);
        if (raw == null)
        {
            return;
        }

        PdfColorSpaceConverter converter = _host.Resources.ResolveColorSpace(raw, allowsPattern: true) ?? PdfDeviceRgbColorSpaceConverter.Instance;

        state.StrokePaint = state.StrokePaint.WithSolidColor(converter, new PdfColor(converter.GetInitialComponents()));
    }

    /// <summary>
    /// Returns <paramref name="paint"/> painting with <paramref name="pattern"/>, selected with
    /// <paramref name="operands"/> in the Pattern color space <paramref name="converter"/>, or with no pattern when it
    /// could not be resolved or is an uncolored pattern the color space gives no underlying color space for its tint
    /// (ISO 32000-2 8.7.3.3).
    /// </summary>
    private PdfPaint GetPatternPaint(PdfPaint paint, PdfColorSpaceConverter converter, PdfPattern? pattern, in ReadOnlySpan<PdfContentStreamValue> operands)
    {
        PdfPattern? usablePattern = pattern;

        if (pattern is PdfTilingPattern { PaintType: PdfTilingPaintType.Uncolored }
            && converter is PdfPatternColorSpaceConverter { UnderlyingColorSpace: null })
        {
            _logger.LogWarning("An uncolored tiling pattern is selected in a Pattern color space without an underlying color space; it is ignored.");
            usablePattern = null;
        }

        PdfPaint patternPaint = paint.WithSolidColor(converter, GetPatternTint(usablePattern, operands));

        if (usablePattern != null)
        {
            patternPaint = patternPaint.WithPattern(usablePattern);
        }

        return patternPaint;
    }

    /// <summary>
    /// Returns the color a pattern selected with <paramref name="operands"/> paints in: the tint before the pattern name
    /// for an uncolored tiling pattern, no color otherwise.
    /// </summary>
    private PdfColor GetPatternTint(PdfPattern? pattern, in ReadOnlySpan<PdfContentStreamValue> operands)
    {
        if (pattern is PdfTilingPattern { PaintType: PdfTilingPaintType.Uncolored })
        {
            return ExtractTintComponents(operands);
        }
        else
        {
            return PdfColor.Empty;
        }
    }

    private PdfColor ExtractTintComponents(in ReadOnlySpan<PdfContentStreamValue> operands)
    {
        if (operands.Length <= 1)
        {
            return PdfColor.Empty;
        }

        int provided = operands.Length - 1; // last operand is pattern name
        var values = new float[provided];

        for (int componentIndex = 0; componentIndex < provided; componentIndex++)
        {
            values[componentIndex] = operands[componentIndex].AsFloat() ?? 0f;
        }

        return new PdfColor(values);
    }
}
