using PdfPixel.Canvas;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Mvvm;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Text;
using PdfPixel.Text;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Demo.Wpf.Handlers;

/// <summary>
/// Highlights every word of the pages a panel shows with a border.
/// </summary>
public sealed class TextHighlightHandler
{
    private static readonly PdfPaint BorderPaint = new PdfPaint(new PdfStrokeStyle(lineWidth: 0.5f))
        .WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, new PdfColor([0x46 / 255f, 0x95 / 255f, 0xEB / 255f]));

    private readonly PdfPanelInterface _panelInterface;
    private readonly PdfCanvasResources _canvasResources;

    // The panel draws a page again only when it gets another recording, so each text keeps its own.
    private readonly ConditionalWeakTable<PdfPageText, PdfCommandRecorder> _highlights = [];

    private PdfPanelText _text;
    private bool _isEnabled;

    /// <summary>
    /// Initializes a handler that draws the highlights through <paramref name="panelInterface"/>.
    /// </summary>
    public TextHighlightHandler(PdfPanelInterface panelInterface, PdfCanvasResources canvasResources)
    {
        _panelInterface = panelInterface ?? throw new ArgumentNullException(nameof(panelInterface));
        _canvasResources = canvasResources ?? throw new ArgumentNullException(nameof(canvasResources));
        _panelInterface.OnPageRendering = GetHighlights;
    }

    /// <summary>
    /// Whether the words are highlighted.
    /// </summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            _isEnabled = value;
            _panelInterface.RequestPresent();
        }
    }

    /// <summary>
    /// Sets the text of the document the panel shows, or null when it shows none.
    /// </summary>
    public void SetText(PdfPanelText text)
    {
        if (_text != null)
        {
            _text.PageTextExtracted -= OnPageTextExtracted;
        }

        _text = text;

        if (_text != null)
        {
            _text.PageTextExtracted += OnPageTextExtracted;
        }
    }

    private PdfCommandRecorder GetHighlights(PdfPanelFramePage page)
    {
        PdfPageText pageText = _text?.GetPageText(page.Page.PageNumber);

        if (!_isEnabled || pageText == null)
        {
            return null;
        }

        return _highlights.GetValue(pageText, CreateHighlights);
    }

    private PdfCommandRecorder CreateHighlights(PdfPageText pageText)
    {
        PdfPathBuilder builder = new();

        foreach (PdfWord word in pageText.Words)
        {
            if (word.Type == PdfWordType.Normal)
            {
                AddWord(builder, pageText, word);
            }
        }

        PdfCommandRecorder recorder = new();
        PdfCanvas canvas = new(recorder, _canvasResources);
        canvas.DrawPath(builder.ToPath(), BorderPaint);

        return recorder;
    }

    private static void AddWord(PdfPathBuilder builder, PdfPageText pageText, in PdfWord word)
    {
        ReadOnlySpan<PdfRectangle> characterBounds = pageText.GetWordBoundingBoxes(word);
        PdfRectangle wordBounds = characterBounds[0];

        foreach (PdfRectangle bounds in characterBounds)
        {
            wordBounds = PdfRectangle.Union(wordBounds, bounds);
        }

        PdfMatrix wordToPage = PdfMatrix.CreateRotation(pageText.GetAngle(word.StartIndex));
        PdfQuadrilateral corners = wordToPage.MapQuadrilateral(wordBounds);

        builder.MoveTo(corners.First);
        builder.LineTo(corners.Second);
        builder.LineTo(corners.Third);
        builder.LineTo(corners.Fourth);
        builder.Close();
    }

    private void OnPageTextExtracted(object sender, PageTextExtractedEventArgs args) => _panelInterface.RequestPresent();
}
