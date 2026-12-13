using PdfPixel.Color;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Pattern;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Rendering.Image;

/// <summary>
/// Standard PDF image renderer supporting normal images, image masks, and soft masks.
/// </summary>
internal class PdfImageRenderer
{
    /// <summary>
    /// Renders a PDF image using the provided command processor and graphics state.
    /// </summary>
    /// <param name="processor">The command processor to draw through.</param>
    /// <param name="pdfImage">The <see cref="PdfImage"/> to be rendered. Must not be <see langword="null"/> and must have positive
    /// dimensions.</param>
    /// <param name="state">The <see cref="PdfGraphicsState"/> that defines the rendering state for the image.</param>
    public void DrawImage(IPdfCommandProcessor processor, PdfImage pdfImage, PdfGraphicsState state)
    {
        if (processor == null)
        {
            throw new ArgumentNullException(nameof(processor));
        }

        if (pdfImage == null)
        {
            throw new ArgumentNullException(nameof(pdfImage));
        }

        if (state == null)
        {
            throw new ArgumentNullException(nameof(state));
        }

        if (pdfImage == null || pdfImage.Width <= 0 || pdfImage.Height <= 0)
        {
            return;
        }

        if (!state.RenderingParameters.ProcessImages)
        {
            return;
        }

        if (state.RenderingParameters.ExtractContent)
        {
            PdfRectangle unitSquare = new(0, 0, 1, 1);
            processor.Process(new PdfContentCommand<PdfImage>(PdfContentKind.Image, PdfMatrix.Identity, unitSquare, pdfImage));
        }

        if (!state.RenderingParameters.RenderContent)
        {
            return;
        }

        PdfPattern? pattern = (pdfImage.HasImageMask) ? state.FillPattern : null;
        PdfPaint? paint = PdfPaintFactory.ResolvePaint(CreateImagePaint(pdfImage, state), pattern, state);

        if (paint != null)
        {
            processor.Process(new DrawImageCommand(pdfImage, paint));
        }
    }

    /// <summary>
    /// Returns the paint <paramref name="image"/> is drawn with: the fill paint unchanged for a stencil mask, otherwise
    /// the fill paint with the image's rendering intent.
    /// </summary>
    private static PdfPaint CreateImagePaint(PdfImage image, PdfGraphicsState state)
    {
        PdfPaint fillPaint = state.FillPaint;

        if (image.HasImageMask)
        {
            return fillPaint;
        }

        PdfRenderingIntent renderingIntent = image.RenderingIntent ?? fillPaint.RenderingIntent;

        return fillPaint.WithRenderingIntent(renderingIntent);
    }
}
