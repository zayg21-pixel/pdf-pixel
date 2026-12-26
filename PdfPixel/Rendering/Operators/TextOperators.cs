using System;
using Microsoft.Extensions.Logging;
using PdfPixel.Commands;
using PdfPixel.Fonts;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Rendering.Text;
using PdfPixel.Text;

namespace PdfPixel.Rendering.Operators;

/// <summary>
/// Handles text-related PDF operators.
/// Converted to instance implementation for consistency with other operator processors.
/// </summary>
internal sealed class TextOperators : IOperatorProcessor
{
    private readonly PdfValueList<ShapedGlyph> _glyphBuffer = new();

    private readonly PdfRenderer _renderer;
    private readonly IPdfContentHost _host;
    private readonly PdfTextObjectBuffer _processor;
    private readonly PdfValueList<PdfContentStreamValue> _operandStack;
    private readonly ILogger<TextOperators> _logger;

    public TextOperators(PdfRenderer renderer, IPdfContentHost host, PdfTextObjectBuffer processor, PdfValueList<PdfContentStreamValue> operandStack)
    {
        _renderer = renderer;
        _host = host;
        _processor = processor;
        _operandStack = operandStack;
        _logger = host.Document.LoggerFactory.CreateLogger<TextOperators>();
    }

    public bool ProcessOperator(PdfOperator op, in PdfParseContext context, ref PdfGraphicsState graphicsState)
    {
        switch (op)
        {
            case PdfOperator.BeginText:
                {
                    ProcessBeginText(graphicsState);
                    break;
                }
            case PdfOperator.EndText:
                {
                    ProcessEndText(graphicsState);
                    break;
                }
            case PdfOperator.TextFont:
                {
                    ProcessSetFont(context, graphicsState);
                    break;
                }
            case PdfOperator.CharacterSpacing:
                {
                    ProcessSetCharacterSpacing(graphicsState);
                    break;
                }
            case PdfOperator.WordSpacing:
                {
                    ProcessSetWordSpacing(graphicsState);
                    break;
                }
            case PdfOperator.HorizontalScaling:
                {
                    ProcessSetHorizontalScaling(graphicsState);
                    break;
                }
            case PdfOperator.TextLeading:
                {
                    ProcessSetTextLeading(graphicsState);
                    break;
                }
            case PdfOperator.TextRise:
                {
                    ProcessSetTextRise(graphicsState);
                    break;
                }
            case PdfOperator.TextRenderingMode:
                {
                    ProcessSetTextRenderingMode(graphicsState);
                    break;
                }
            case PdfOperator.MoveTextPosition:
                {
                    ProcessMoveTextPosition(graphicsState);
                    break;
                }
            case PdfOperator.MoveTextPositionAndSetLeading:
                {
                    ProcessMoveTextPositionAndSetLeading(graphicsState);
                    break;
                }
            case PdfOperator.NextLine:
                {
                    ProcessNextLine(graphicsState);
                    break;
                }
            case PdfOperator.TextMatrix:
                {
                    ProcessSetTextMatrix(graphicsState);
                    break;
                }
            case PdfOperator.ShowText:
                {
                    ProcessShowText(context, graphicsState);
                    break;
                }
            case PdfOperator.ShowTextNextLine:
                {
                    ProcessShowTextNextLine(context, graphicsState);
                    break;
                }
            case PdfOperator.ShowTextWithPositioning:
                {
                    ProcessShowTextWithPositioning(context, graphicsState);
                    break;
                }
            case PdfOperator.SetSpacingAndShowText:
                {
                    ProcessSetSpacingAndShowText(context, graphicsState);
                    break;
                }
            default:
                {
                    return false;
                }
        }

        return true;
    }

    private void ProcessBeginText(PdfGraphicsState graphicsState)
    {
        graphicsState.TextMatrix = PdfMatrix.Identity;
        graphicsState.TextLineMatrix = PdfMatrix.Identity;

        _processor.BeginTextObject(graphicsState.Knockout, hasSoftMask: graphicsState.SoftMask != null);
    }

    private void ProcessEndText(PdfGraphicsState graphicsState)
    {
        graphicsState.TextMatrix = PdfMatrix.Identity;
        graphicsState.TextLineMatrix = PdfMatrix.Identity;

        _processor.EndTextObject();
    }

    private void ProcessSetFont(in PdfParseContext context, PdfGraphicsState graphicsState)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(2);
        if (operands.Length < 2)
        {
            return;
        }

        PdfString? fontName = operands[0].GetPdfValue(context).AsName();
        float? fontSize = operands[1].AsFloat();
        if (fontName == null || fontSize == null)
        {
            _logger.LogWarning("Skipping 'Tf' operator: expected a font name and a numeric size.");
            return;
        }

        graphicsState.TextState = graphicsState.TextState.WithFont(_host.Resources.GetFont(fontName.Value), fontSize.Value);
    }

    private void ProcessSetCharacterSpacing(PdfGraphicsState graphicsState)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(1);
        if (operands.Length == 0)
        {
            return;
        }

        float? characterSpacing = operands[0].AsFloat();
        if (characterSpacing == null)
        {
            _logger.LogWarning("Skipping 'Tc' operator: non-numeric character spacing operand.");
            return;
        }

        graphicsState.TextState = graphicsState.TextState.WithCharacterSpacing(characterSpacing.Value);
    }

    private void ProcessSetWordSpacing(PdfGraphicsState graphicsState)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(1);
        if (operands.Length == 0)
        {
            return;
        }

        float? wordSpacing = operands[0].AsFloat();
        if (wordSpacing == null)
        {
            _logger.LogWarning("Skipping 'Tw' operator: non-numeric word spacing operand.");
            return;
        }

        graphicsState.TextState = graphicsState.TextState.WithWordSpacing(wordSpacing.Value);
    }

    private void ProcessSetHorizontalScaling(PdfGraphicsState graphicsState)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(1);
        if (operands.Length == 0)
        {
            return;
        }

        float? horizontalScaling = operands[0].AsFloat();
        if (horizontalScaling == null)
        {
            _logger.LogWarning("Skipping 'Tz' operator: non-numeric horizontal scaling operand.");
            return;
        }

        graphicsState.TextState = graphicsState.TextState.WithHorizontalScaling(horizontalScaling.Value);
    }

    private void ProcessSetTextLeading(PdfGraphicsState graphicsState)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(1);
        if (operands.Length == 0)
        {
            return;
        }

        float? leading = operands[0].AsFloat();
        if (leading == null)
        {
            _logger.LogWarning("Skipping 'TL' operator: non-numeric leading operand.");
            return;
        }

        graphicsState.TextState = graphicsState.TextState.WithLeading(leading.Value);
    }

    private void ProcessSetTextRise(PdfGraphicsState graphicsState)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(1);
        if (operands.Length == 0)
        {
            return;
        }

        float? rise = operands[0].AsFloat();
        if (rise == null)
        {
            _logger.LogWarning("Skipping 'Ts' operator: non-numeric text rise operand.");
            return;
        }

        graphicsState.TextState = graphicsState.TextState.WithRise(rise.Value);
    }

    private void ProcessSetTextRenderingMode(PdfGraphicsState graphicsState)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(1);
        if (operands.Length == 0)
        {
            return;
        }

        int? mode = operands[0].AsInteger();
        if (mode == null)
        {
            _logger.LogWarning("Skipping 'Tr' operator: non-numeric rendering mode operand.");
            return;
        }

        if (mode >= 0 && mode <= 7)
        {
            graphicsState.TextState = graphicsState.TextState.WithRenderingMode((PdfTextRenderingMode)mode.Value);
        }
        else
        {
            graphicsState.TextState = graphicsState.TextState.WithRenderingMode(PdfTextRenderingMode.Fill);
        }
    }

    private void ProcessMoveTextPosition(PdfGraphicsState graphicsState)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(2);
        if (operands.Length < 2)
        {
            return;
        }

        float? tx = operands[0].AsFloat();
        float? ty = operands[1].AsFloat();

        if (tx == null || ty == null)
        {
            _logger.LogWarning("Skipping 'Td' operator: non-numeric translation operands.");
            return;
        }

        PdfMatrix translation = PdfMatrix.CreateTranslation(tx.Value, ty.Value);
        graphicsState.TextLineMatrix = translation.PostConcat(graphicsState.TextLineMatrix);
        graphicsState.TextMatrix = graphicsState.TextLineMatrix;
    }

    private void ProcessMoveTextPositionAndSetLeading(PdfGraphicsState graphicsState)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(2);
        if (operands.Length < 2)
        {
            return;
        }

        float? tx = operands[0].AsFloat();
        float? ty = operands[1].AsFloat();

        if (tx == null || ty == null)
        {
            _logger.LogWarning("Skipping 'TD' operator: non-numeric translation operands.");
            return;
        }

        graphicsState.TextState = graphicsState.TextState.WithLeading(-ty.Value);
        PdfMatrix translation = PdfMatrix.CreateTranslation(tx.Value, ty.Value);
        graphicsState.TextLineMatrix = translation.PostConcat(graphicsState.TextLineMatrix);
        graphicsState.TextMatrix = graphicsState.TextLineMatrix;
    }

    private void ProcessShowText(in PdfParseContext context, PdfGraphicsState graphicsState)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(1);
        if (operands.Length == 0)
        {
            return;
        }

        PdfValue? text = operands[0].GetPdfValue(context);
        if (text == null)
        {
            return;
        }

        ShapedGlyphBuilder.BuildFromString(text, graphicsState, _glyphBuffer);
        ProcessSequence(graphicsState, _glyphBuffer);
    }

    private void ProcessShowTextNextLine(in PdfParseContext context, PdfGraphicsState graphicsState)
    {
        ProcessNextLine(graphicsState);
        ProcessShowText(context, graphicsState);
    }

    private void ProcessShowTextWithPositioning(in PdfParseContext context, PdfGraphicsState graphicsState)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(1);
        if (operands.Length == 0)
        {
            return;
        }

        PdfValue? textArray = operands[0].GetPdfValue(context);
        if (textArray == null)
        {
            return;
        }

        ShapedGlyphBuilder.BuildFromArray(textArray, graphicsState, _glyphBuffer);
        ProcessSequence(graphicsState, _glyphBuffer);
    }

    private void ProcessNextLine(PdfGraphicsState graphicsState)
    {
        PdfMatrix translation = PdfMatrix.CreateTranslation(0, -graphicsState.TextState.Leading);
        graphicsState.TextLineMatrix = translation.PostConcat(graphicsState.TextLineMatrix);
        graphicsState.TextMatrix = graphicsState.TextLineMatrix;
    }

    private void ProcessSetTextMatrix(PdfGraphicsState graphicsState)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(6);
        if (operands.Length < 6)
        {
            return;
        }

        PdfMatrix matrix = operands.GetMatrix() ?? PdfMatrix.Identity;
        graphicsState.TextMatrix = matrix;
        graphicsState.TextLineMatrix = matrix;
    }

    private void ProcessSetSpacingAndShowText(in PdfParseContext context, PdfGraphicsState graphicsState)
    {
        ProcessNextLine(graphicsState);

        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.RemoveLast(3);
        if (operands.Length < 3)
        {
            return;
        }

        float? wordSpacing = operands[0].AsFloat();
        float? characterSpacing = operands[1].AsFloat();

        if (wordSpacing == null || characterSpacing == null)
        {
            _logger.LogWarning("Skipping '\"' operator: non-numeric word or character spacing operands.");
            return;
        }

        graphicsState.TextState = graphicsState.TextState.WithSpacing(wordSpacing.Value, characterSpacing.Value);

        PdfValue? text = operands[2].GetPdfValue(context);
        if (text == null)
        {
            return;
        }

        ShapedGlyphBuilder.BuildFromString(text, graphicsState, _glyphBuffer);
        ProcessSequence(graphicsState, _glyphBuffer);
    }

    private void ProcessSequence(PdfGraphicsState graphicsState, PdfValueList<ShapedGlyph> glyphs)
    {
        PdfFont? font = graphicsState.TextState.Font;
        if (font == null)
        {
            _logger.LogWarning("Skipping text show operator: no current font is set.");
            return;
        }

        PdfSize advancement = _renderer.DrawTextSequence(_processor, glyphs.Items, graphicsState, font);
        PdfMatrix advanceMatrix = PdfMatrix.CreateTranslation(advancement.Width, advancement.Height);
        graphicsState.TextMatrix = PdfMatrix.Concat(graphicsState.TextMatrix, advanceMatrix);
    }
}
