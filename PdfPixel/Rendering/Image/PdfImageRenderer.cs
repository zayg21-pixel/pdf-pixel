using PdfPixel.Color;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Pattern;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Rendering.Image;

/// <summary>
/// Standard PDF image renderer supporting normal images, image masks, and soft masks.
/// </summary>
internal sealed class PdfImageRenderer
{
    /// <summary>
    /// Renders a PDF image using the provided command processor and graphics state.
    /// </summary>
    /// <param name="processor">The command processor to draw through.</param>
    /// <param name="pdfImage">The image to be rendered. Must not be <see langword="null"/> and must have positive
    /// dimensions.</param>
    /// <param name="state">The <see cref="PdfGraphicsState"/> that defines the rendering state for the image.</param>
    public void DrawImage(IPdfCommandProcessor processor, IPdfImage pdfImage, PdfGraphicsState state)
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

        if (pdfImage == null || pdfImage.Decoder.Width <= 0 || pdfImage.Decoder.Height <= 0)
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
            processor.Process(new PdfContentCommand<IPdfImage>(PdfContentKind.Image, PdfMatrix.Identity, unitSquare, pdfImage));
        }

        if (!state.RenderingParameters.RenderContent)
        {
            return;
        }

        processor.Process(new DrawImageCommand(pdfImage, CreateImagePaint(pdfImage, state)));
    }

    /// <summary>
    /// Returns the paint <paramref name="image"/> is drawn with: the fill paint unchanged for a stencil mask, otherwise
    /// the fill paint without its pattern, which only a stencil mask paints with, and with the image's rendering intent.
    /// </summary>
    private static PdfPaint CreateImagePaint(IPdfImage image, PdfGraphicsState state)
    {
        PdfPaint fillPaint = state.FillPaint;

        if (image.MaskKind == PdfImageMaskKind.Stencil)
        {
            return fillPaint;
        }

        PdfPaint imagePaint = fillPaint.WithSolidColor(fillPaint.ColorSpace, fillPaint.Color);
        PdfRenderingIntent renderingIntent = image.RenderingIntent ?? imagePaint.RenderingIntent;

        return imagePaint.WithRenderingIntent(renderingIntent);
    }
}
