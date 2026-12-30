using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Geometry;
using PdfPixel.Rendering;
using PdfPixel.Transparency;
using System.Collections.Generic;

namespace PdfPixel.Annotations.Rendering;

/// <summary>
/// Provides utilities for rendering annotation appearance streams.
/// </summary>
internal static class PdfAnnotationAppearanceRenderer
{
    /// <summary>
    /// Renders the appearance stream for an annotation.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="annotation">The annotation to render.</param>
    /// <param name="page">The PDF page containing the annotation.</param>
    /// <param name="visualStateKind">The visual state to render.</param>
    /// <param name="renderer">The renderer context.</param>
    /// <param name="renderingParameters">Parameters for PDF page rendering.</param>
    /// <param name="observer">Observer for long-running operations.</param>
    /// <returns>True if the appearance stream was rendered successfully.</returns>
    public static bool RenderAppearanceStream(
        IPdfCommandProcessor processor,
        PdfAnnotation annotation,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfForm? appearanceForm = annotation.Appearance?.GetStream(visualStateKind);

        if (appearanceForm == null)
        {
            return false;
        }

        RenderFormIn(processor, appearanceForm, annotation.Rectangle, annotation.BlendMode, page, renderer, renderingParameters, observer);

        return true;
    }

    /// <summary>
    /// Draws <paramref name="form"/> unscaled, with the origin of its coordinate space at <paramref name="origin"/>.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="form">The form to draw.</param>
    /// <param name="origin">The point the origin of the form lands on.</param>
    /// <param name="page">The PDF page containing the annotation.</param>
    /// <param name="renderer">The renderer context.</param>
    /// <param name="renderingParameters">Parameters for PDF page rendering.</param>
    /// <param name="observer">Observer for long-running operations.</param>
    public static void RenderFormAt(
        IPdfCommandProcessor processor,
        PdfForm form,
        in PdfPoint origin,
        IPdfPageInternal page,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        processor.Process(SaveStateCommand.Instance);
        processor.Process(new ConcatMatrixCommand(PdfMatrix.CreateTranslation(origin.X, origin.Y)));

        PdfGraphicsState state = new(page.Resources, page.MediaBox, new HashSet<uint>(), observer, renderingParameters);
        renderer.DrawForm(processor, form, state);

        processor.Process(RestoreStateCommand.Instance);
    }

    /// <summary>
    /// Draws <paramref name="form"/> with its bounding box scaled to fill <paramref name="rectangle"/>.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="form">The form to draw.</param>
    /// <param name="rectangle">The rectangle the bounding box of the form lands on.</param>
    /// <param name="blendMode">The blend mode to draw with, or null for the default one.</param>
    /// <param name="page">The PDF page containing the annotation.</param>
    /// <param name="renderer">The renderer context.</param>
    /// <param name="renderingParameters">Parameters for PDF page rendering.</param>
    /// <param name="observer">Observer for long-running operations.</param>
    public static void RenderFormIn(
        IPdfCommandProcessor processor,
        PdfForm form,
        in PdfRectangle rectangle,
        PdfBlendMode? blendMode,
        IPdfPageInternal page,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfRectangle transformedBoundingBox = form.Matrix.MapRect(form.BoundingBox);
        PdfMatrix alignmentMatrix = ComputeAlignmentMatrix(transformedBoundingBox, rectangle);

        processor.Process(SaveStateCommand.Instance);
        processor.Process(new ConcatMatrixCommand(alignmentMatrix));

        PdfGraphicsState state = new(page.Resources, page.MediaBox, new HashSet<uint>(), observer, renderingParameters);

        if (blendMode != null)
        {
            state.FillPaint = state.FillPaint.WithBlendMode(blendMode.Value);
            state.StrokePaint = state.StrokePaint.WithBlendMode(blendMode.Value);
        }

        renderer.DrawForm(processor, form, state);

        processor.Process(RestoreStateCommand.Instance);
    }

    /// <summary>
    /// Computes matrix A that scales and translates the transformed appearance box
    /// to align with the annotation's rectangle.
    /// </summary>
    private static PdfMatrix ComputeAlignmentMatrix(in PdfRectangle transformedBoundingBox, in PdfRectangle annotationRect)
    {
        float scaleX = annotationRect.Width / transformedBoundingBox.Width;
        float scaleY = annotationRect.Height / transformedBoundingBox.Height;

        float translateX = annotationRect.Left - (transformedBoundingBox.Left * scaleX);
        float translateY = annotationRect.Top - (transformedBoundingBox.Top * scaleY);

        return PdfMatrix.CreateScaleTranslation(scaleX, scaleY, translateX, translateY);
    }
}
