using Microsoft.Extensions.Logging;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Streams;
using PdfPixel.Text;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PdfPixel.Rendering;

/// <summary>
/// Handles PDF content stream parsing and rendering coordination
/// </summary>
internal sealed class PdfContentStreamRenderer
{
    private readonly IPdfContentHost _host;
    private readonly ILogger<PdfContentStreamRenderer> _logger;
    private readonly PdfRenderer _renderer;

    public PdfContentStreamRenderer(PdfRenderer renderer, IPdfContentHost host)
    {
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _logger = host.Document.LoggerFactory.CreateLogger<PdfContentStreamRenderer>();
    }

    /// <summary>
    /// Render multiple content streams sequentially as one continuous stream without memory allocation.
    /// This treats all content streams as logically one stream while preserving graphics state continuity.
    /// </summary>
    /// <param name="processor">The command processor to emit drawing commands to.</param>
    /// <param name="pageContentStreams">Stream sources named by the page's /Contents entry, in reading order.</param>
    /// <param name="clipBounds">Initial clip bounds of the graphics state.</param>
    /// <param name="renderingParameters">Parameters for PDF page rendering.</param>
    /// <param name="observer">Execution observer to notify on long-running operations.</param>
    public void RenderContent(
        IPdfCommandProcessor processor,
        IReadOnlyList<PdfObjectStream> pageContentStreams,
        in PdfRectangle clipBounds,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        using PdfMemoryBlock content = DecodePageContentStreams(pageContentStreams, observer);

        if (content.Length == 0)
        {
            return;
        }

        // Create unified context that treats all streams as one continuous stream
        PdfParseContext parseContext = new(content.Span, _host.Document);

        PdfGraphicsState state = new(_host.Resources, clipBounds, new HashSet<uint>(), observer, renderingParameters);

        RenderContext(processor, parseContext, state);
    }

    /// <summary>
    /// Decodes <paramref name="pageContentStreams"/> into one block of the document's memory pool, a zero byte between
    /// two streams.
    /// </summary>
    private PdfMemoryBlock DecodePageContentStreams(IReadOnlyList<PdfObjectStream> pageContentStreams, IPdfExecutionObserver observer)
    {
        // Room for the byte between two streams.
        long initialLength = pageContentStreams.Count;

        foreach (PdfObjectStream contentStream in pageContentStreams)
        {
            initialLength += contentStream.GetInitialLength(expectedLength: null);
        }

        using PdfMemoryBlockWriter writer = new(
            _host.Document.MemoryPool,
            (int)Math.Min(initialLength, int.MaxValue),
            (int)PdfMemoryCategory.ContentStreams);

        foreach (PdfObjectStream contentStream in pageContentStreams)
        {
            if (writer.Length > 0)
            {
                writer.WriteByte(0);
            }

            contentStream.DecodeInto(writer, observer);
        }

        return writer.Detach();
    }

    /// <summary>
    /// Renders a content stream using the given command processor with stack-based approach.
    /// Includes XObject recursion tracking to prevent infinite loops.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void RenderContext(IPdfCommandProcessor processor, in PdfParseContext parseContext, PdfGraphicsState graphicsState)
    {
        Stack<PdfGraphicsState> graphicsStack = [];
        PdfValueList<PdfContentStreamValue> operandStack = new();
        PdfPathBuilder currentPath = new();
        PdfTextObjectBuffer textObjects = new(processor);
        PdfOperatorProcessor operatorProcessor = new(_renderer, _host, textObjects, operandStack, graphicsStack, currentPath);
        PdfParser parser = new(parseContext, _host.Document, PdfParserMode.ContentStream);

        while (parser.TryReadContentStreamValue(out PdfContentStreamValue value))
        {
            if (value.Kind == PdfContentStreamValueKind.Operator)
            {
                ProcessOperator(operatorProcessor, value.GetOperator(), parseContext, ref graphicsState);
                operandStack.Clear();
            }
            else
            {
                operandStack.Add(value);
            }

            graphicsState.ExecutionObserver?.Notify();
        }

        textObjects.Finish();
    }

    private void ProcessOperator(PdfOperatorProcessor operatorProcessor, PdfOperator contentOperator, in PdfParseContext parseContext, ref PdfGraphicsState graphicsState)
    {
        try
        {
            operatorProcessor.ProcessOperator(contentOperator, parseContext, ref graphicsState);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
#pragma warning disable CA1031
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error \"{Message}\" processing PDF content stream operator {Operator}. Continuing to next.", ex.Message, PdfOperatorValue.FromOperator(contentOperator).ToString());
        }
#pragma warning restore CA1031
    }
}
