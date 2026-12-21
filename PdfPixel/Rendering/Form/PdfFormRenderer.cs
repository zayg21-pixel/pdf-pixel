using Microsoft.Extensions.Logging;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Parsing;
using PdfPixel.Resources;
using PdfPixel.Tagging;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Rendering.Form;

/// <summary>
/// Standard implementation of Form renderer for rendering PDF Form XObjects.
/// </summary>
internal class PdfFormRenderer
{
    // The paint a form without a transparency group is drawn with: its content paints with its own paints.
    private static readonly PdfPaint FormPaint = new(PdfPaintStyle.Fill);

    private readonly PdfRenderer _renderer;
    private readonly ILoggerFactory _loggerFactory;

    /// <summary>
    /// Initializes the renderer with the PDF renderer pipeline and logger factory.
    /// </summary>
    public PdfFormRenderer(PdfRenderer renderer, ILoggerFactory loggerFactory)
    {
        _renderer = renderer;
        _loggerFactory = loggerFactory;
    }

    /// <inheritdoc/>
    public void DrawForm(IPdfCommandProcessor processor, PdfForm formXObject, PdfGraphicsState graphicsState)
    {
        if (processor == null)
        {
            throw new ArgumentNullException(nameof(processor));
        }

        if (formXObject == null)
        {
            throw new ArgumentNullException(nameof(formXObject));
        }

        if (graphicsState == null)
        {
            throw new ArgumentNullException(nameof(graphicsState));
        }

        uint objectNumber = formXObject.Reference.ObjectNumber;

        if (graphicsState.RecursionGuard.Contains(objectNumber))
        {
            return;
        }

        graphicsState.RecursionGuard.Add(objectNumber);

        PdfStructureTree? structureTree = null;
        if (graphicsState.RenderingParameters.ExtractContent)
        {
            structureTree = formXObject.Document.StructureTree;
        }

        PdfContentStreamScope contentStreamScope = new(PdfContentStreamType.Form);
        PdfXObjectScope? xObjectScope = PdfXObjectScope.FromXObject(formXObject, structureTree);

        if (xObjectScope != null)
        {
            processor.Process(new BeginScopeCommand(xObjectScope));
        }

        if (graphicsState.RenderingParameters.ExtractContent)
        {
            processor.Process(new PdfContentCommand<PdfForm>(PdfContentKind.Form, formXObject.Matrix, formXObject.BoundingBox, formXObject));
        }

        processor.Process(new BeginScopeCommand(contentStreamScope));

        DrawFormContent(processor, formXObject, graphicsState);

        processor.Process(new EndScopeCommand());

        if (xObjectScope != null)
        {
            processor.Process(new EndScopeCommand());
        }

        graphicsState.RecursionGuard.Remove(objectNumber);
    }

    private void DrawFormContent(IPdfCommandProcessor processor, PdfForm formXObject, PdfGraphicsState graphicsState)
    {
        PdfTransparencyGroup? group = (graphicsState.RenderingParameters.RenderContent) ? formXObject.TransparencyGroup : null;

        PdfResourceNode formResources = formXObject.GetFormHost(graphicsState).Resources;

        if (group != null)
        {
            DrawGroup(processor, formXObject, graphicsState, group, formResources);
        }
        else
        {
            PdfGroup formGroup = new(isRoot: false, formXObject.Matrix, formResources, transparencyGroup: null, formXObject.GetTransformedBounds(), uncolored: false);
            PdfCommandRecorder recording = RecordContent(formXObject, graphicsState, startsGroup: false);

            processor.Process(new DrawGroupCommand(recording, formGroup, FormPaint, backdropPaint: null));
        }
    }

    private void DrawGroup(
        IPdfCommandProcessor processor,
        PdfForm formXObject,
        PdfGraphicsState graphicsState,
        PdfTransparencyGroup group,
        PdfResourceNode formResources)
    {
        PdfTransparencyGroupContext groupContext = new(group.ColorSpace, group.Isolated, group.Knockout);
        PdfGroup formGroup = new(isRoot: false, formXObject.Matrix, formResources, groupContext, formXObject.GetTransformedBounds(), uncolored: false);
        PdfCommandRecorder recording = RecordContent(formXObject, graphicsState, startsGroup: true);
        PdfPaint formPaint = PdfPaintFactory.CreateCompositionLayerPaint(graphicsState);

        processor.Process(new DrawGroupCommand(recording, formGroup, formPaint, backdropPaint: null));
    }

    private PdfCommandRecorder RecordContent(PdfForm formXObject, PdfGraphicsState graphicsState, bool startsGroup)
    {
        PdfCommandRecorder recorder = new();

        using PdfMemoryBlock contentBlock = formXObject.Stream.DecodeAsMemory((int)PdfMemoryCategory.ContentStreams, expectedLength: null, graphicsState.ExecutionObserver);
        ReadOnlySpan<byte> content = contentBlock.Span;
        if (!content.IsEmpty)
        {
            PdfContentHost formHost = formXObject.GetFormHost(graphicsState);

            // The form inherits the whole graphics state, resources it inherits included; its CTM starts at the form
            // matrix in the drawing stream's user space, which its group places (ISO 32000-2 8.10.1).
            PdfGraphicsState localGs = graphicsState.Clone();
            localGs.CTM = formXObject.Matrix;
            localGs.ClipBounds = localGs.CTM.MapRect(formXObject.BoundingBox);

            if (startsGroup)
            {
                localGs.FillPaint = localGs.FillPaint.WithAlpha(1f).WithBlendMode(PdfBlendMode.Normal);
                localGs.StrokePaint = localGs.StrokePaint.WithAlpha(1f).WithBlendMode(PdfBlendMode.Normal);
                localGs.SoftMask = null;
            }

            PdfPathBuilder clipBuilder = new();
            clipBuilder.AddRect(formXObject.BoundingBox);
            recorder.Process(new DrawPathCommand(clipBuilder.ToPath(), new PdfPaint(PdfPaintStyle.Clip)));

            PdfContentStreamRenderer renderer = new(_renderer, formHost);
            PdfParseContext parseContext = new(content, formHost.Document, new PdfContentStreamCursor());

            renderer.RenderContext(recorder, ref parseContext, localGs);
        }

        return recorder;
    }
}
