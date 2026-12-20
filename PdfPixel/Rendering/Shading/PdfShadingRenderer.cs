using System;
using Microsoft.Extensions.Logging;
using PdfPixel.Geometry;
using PdfPixel.Commands;
using PdfPixel.Shading;

namespace PdfPixel.Rendering.Shading;

/// <summary>
/// Draws shadings using parsed <see cref="PdfShading"/> model.
/// </summary>
internal class PdfShadingRenderer
{
    private readonly ILogger<PdfShadingRenderer> _logger;

    /// <summary>
    /// Initializes the renderer with the logger factory.
    /// </summary>
    public PdfShadingRenderer(ILoggerFactory loggerFactory) => _logger = loggerFactory.CreateLogger<PdfShadingRenderer>();

    /// <summary>
    /// Paints a shading wherever the clip allows (the sh operator, ISO 32000-2 8.7.4.2).
    /// </summary>
    public void DrawShading(IPdfCommandProcessor processor, PdfShading shading, PdfGraphicsState state)
    {
        if (processor == null)
        {
            throw new ArgumentNullException(nameof(processor));
        }

        if (shading == null)
        {
            throw new ArgumentNullException(nameof(shading));
        }

        if (state == null)
        {
            throw new ArgumentNullException(nameof(state));
        }

        if (!state.RenderingParameters.ProcessShadings)
        {
            return;
        }

        if (state.RenderingParameters.ExtractContent)
        {
            PdfRectangle shadingBounds = shading.BoundingBox ?? state.GetUserSpaceClipBounds();
            processor.Process(new PdfContentCommand<PdfShading>(PdfContentKind.Shading, PdfMatrix.Identity, shadingBounds, shading));
        }

        if (!state.RenderingParameters.RenderContent)
        {
            return;
        }

        PdfShadingSource source = shading.GetSource(state.ExecutionObserver);
        processor.Process(new DrawShadingCommand(source, state.FillPaint.WithColorSpace(source.ColorSpace)));
    }
}
