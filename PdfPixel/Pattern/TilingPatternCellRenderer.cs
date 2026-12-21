using PdfPixel.Memory;
using PdfPixel.Parsing;
using PdfPixel.Rendering;
using PdfPixel.Commands;
using PdfPixel.Objects;
using PdfPixel.Resources;
using PdfPixel.Tagging;

namespace PdfPixel.Pattern;

/// <summary>
/// Renders a single tiling pattern cell into a <see cref="PdfCommandRecorder"/> for deferred replay.
/// </summary>
internal sealed class TilingPatternCellRenderer
{
    /// <summary>
    /// Renders a single tiling pattern cell into a <see cref="PdfCommandRecorder"/>.
    /// </summary>
    /// <param name="pattern">Tiling pattern definition.</param>
    /// <param name="sourceState">State supplying the recursion guard, observer and rendering parameters.</param>
    /// <returns>A <see cref="PdfCommandRecorder"/> containing the recorded pattern cell, or null if the cell is empty.</returns>
    public static PdfCommandRecorder? RenderTilingCell(PdfTilingPattern pattern, PdfGraphicsState sourceState)
    {
        PdfReference patternReference = pattern.SourceReference;

        using PdfMemoryBlock streamBlock = pattern.SourceStream.DecodeAsMemory((int)PdfMemoryCategory.ContentStreams, expectedLength: null, sourceState.ExecutionObserver);
        System.ReadOnlySpan<byte> streamData = streamBlock.Span;

        if (streamData.IsEmpty)
        {
            return null;
        }

        if (sourceState.RecursionGuard.Contains(patternReference.ObjectNumber))
        {
            // Prevent infinite recursion.
            return null;
        }

        sourceState.RecursionGuard.Add(patternReference.ObjectNumber);

        PdfCommandRecorder recorder = new();
        PdfContentStreamScope contentStreamScope = new(PdfContentStreamType.Pattern);
        recorder.Process(new BeginScopeCommand(contentStreamScope));

        // Render pattern cell without tint or color filter
        IPdfDocumentInternal document = sourceState.Host.Document;
        PdfResourceNode cellResources = pattern.Resources ?? PdfResourceNode.CreateEmpty(document);
        PdfContentHost patternHost = new(document, cellResources, null);
        PdfGraphicsState cellState = new(patternHost, pattern.BoundingBox, sourceState);
        PdfRenderer cellRenderer = new(document.LoggerFactory);
        PdfContentStreamRenderer contentRenderer = new(cellRenderer, patternHost);
        PdfParseContext parseContext = new(streamData, document, new PdfContentStreamCursor());
        contentRenderer.RenderContext(recorder, ref parseContext, cellState);

        sourceState.RecursionGuard.Remove(patternReference.ObjectNumber);

        if (recorder.Commands.Count == 1)
        {
            return null;
        }

        recorder.Process(new EndScopeCommand());

        return recorder;
    }
}
