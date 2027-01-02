using PdfPixel.Annotations;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Rendering;
using PdfPixel.Text.Layout;
using PdfPixel.Text.RichText;
using System;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// The font, size, color and justification the text of a form field is drawn in (/DA and /Q).
/// </summary>
public sealed class PdfFieldTextStyle
{
    private readonly IPdfDocumentInternal _document;
    private readonly PdfRenderer _renderer;
    private readonly PdfCommandRecorder _stateCommands = new();

    /// <summary>
    /// Initializes the style of the field of <paramref name="widget"/>.
    /// </summary>
    /// <param name="widget">The widget the text is drawn in.</param>
    /// <param name="renderingParameters">Parameters for PDF page rendering.</param>
    /// <param name="observer">Execution observer to notify on long-running operations, or <see langword="null"/> for none.</param>
    public PdfFieldTextStyle(PdfWidgetAnnotation widget, PdfRenderingParameters renderingParameters, IPdfExecutionObserver? observer = null)
    {
        if (widget == null)
        {
            throw new ArgumentNullException(nameof(widget));
        }

        if (renderingParameters == null)
        {
            throw new ArgumentNullException(nameof(renderingParameters));
        }

        _document = widget.Document;
        _renderer = new PdfRenderer(_document.LoggerFactory);
        Alignment = widget.Field?.TextAlignment ?? PdfTextAlignment.Left;
        State = PdfAppearanceRenderer.CreateState(
            _stateCommands,
            _document,
            PdfAppearanceRenderer.GetDefaultResources(_document),
            widget.UprightRectangle,
            _renderer,
            widget.Field?.DefaultAppearance,
            renderingParameters,
            observer);
    }

    /// <summary>
    /// Gets the justification of the text.
    /// </summary>
    public PdfTextAlignment Alignment { get; }

    /// <summary>
    /// Gets the paint the text is filled with.
    /// </summary>
    public PdfPaint TextPaint => State.FillPaint;

    /// <summary>
    /// The graphics state the default appearance sets.
    /// </summary>
    internal PdfGraphicsState State { get; }

    /// <summary>
    /// Emits the commands of the default appearance that affect everything drawn after them, such as a soft mask.
    /// </summary>
    internal void Apply(IPdfCommandProcessor processor)
    {
        foreach (IPdfCommand command in _stateCommands.Commands)
        {
            processor.Process(command);
        }
    }

    /// <summary>
    /// Returns options with the spacing, scaling and leading of the style.
    /// </summary>
    internal PdfTextLayoutOptions CreateLayoutOptions(PdfTextAlignment alignment) => PdfAppearanceRenderer.CreateLayoutOptions(State.TextState, alignment);

    /// <summary>
    /// Lays out <paramref name="text"/>, from 12 points when the size is 0 (auto size).
    /// </summary>
    internal PdfTextLayout CreateLayout(string text, PdfTextLayoutOptions options) => PdfAppearanceRenderer.CreateTextLayout(_document, State, text, options);

    /// <summary>
    /// Lays out <paramref name="richText"/>, with this style where it has none.
    /// </summary>
    internal PdfTextLayout CreateLayout(PdfRichText richText, PdfTextLayoutOptions options)
        => PdfAppearanceRenderer.CreateRichTextLayout(_document, State, richText, options);

    /// <summary>
    /// Draws <paramref name="layout"/> from <paramref name="origin"/>, its top-left corner, down.
    /// </summary>
    internal void DrawLayout(IPdfCommandProcessor processor, PdfTextLayout layout, in PdfPoint origin)
        => PdfAppearanceRenderer.DrawTextLayout(processor, _renderer, State, layout, origin);

    /// <summary>
    /// Returns the distance between baselines: the leading, or the line height of the font when there is none.
    /// </summary>
    internal float GetLineHeight()
    {
        PdfTextStyle textStyle = PdfAppearanceRenderer.CreateTextStyle(_document, State);

        return CreateLayoutOptions(Alignment).LineHeight ?? textStyle.Metrics.LineHeight * textStyle.FontSize;
    }
}
