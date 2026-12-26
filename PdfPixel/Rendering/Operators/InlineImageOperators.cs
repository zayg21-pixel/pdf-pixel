using PdfPixel.Commands;
using PdfPixel.Imaging;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Text;
using System;

namespace PdfPixel.Rendering.Operators;

/// <summary>
/// Handles the inline image operator EI, which reads the image from its two operands, the entries and the data the parser
/// reads between BI, ID and EI, with <see cref="PdfStreamImage.FromContentStream"/> and draws it.
/// </summary>
internal sealed class InlineImageOperators : IOperatorProcessor
{
    private readonly PdfRenderer _renderer;
    private readonly PdfValueList<PdfContentStreamValue> _operandStack;
    private readonly IPdfCommandProcessor _processor;
    private readonly IPdfContentHost _host;

    public InlineImageOperators(PdfRenderer renderer, PdfValueList<PdfContentStreamValue> operandStack, IPdfContentHost host, IPdfCommandProcessor processor)
    {
        _renderer = renderer;
        _operandStack = operandStack;
        _processor = processor;
        _host = host;
    }

    public bool ProcessOperator(PdfOperator op, in PdfParseContext context, ref PdfGraphicsState graphicsState)
    {
        switch (op)
        {
            case PdfOperator.EndInlineImage:
            {
                ProcessEndInlineImage(context, ref graphicsState);
                break;
            }
            default:
            {
                return false;
            }
        }

        return true;
    }

    private void ProcessEndInlineImage(in PdfParseContext context, ref PdfGraphicsState graphicsState)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = _operandStack.Items;

        if (operands.Length < 2
            || operands[operands.Length - 2].Kind != PdfContentStreamValueKind.InlineImageEntries
            || operands[operands.Length - 1].Kind != PdfContentStreamValueKind.InlineImageData
            || !graphicsState.RenderingParameters.ProcessImages
            || (!graphicsState.RenderingParameters.RenderContent && !graphicsState.RenderingParameters.ExtractContent))
        {
            return;
        }

        PdfStreamImage? inlineImage = PdfStreamImage.FromContentStream(context, operands[operands.Length - 2], operands[operands.Length - 1], _host.Resources);

        if (inlineImage != null)
        {
            _renderer.DrawImage(_processor, inlineImage, graphicsState);
        }
    }
}
