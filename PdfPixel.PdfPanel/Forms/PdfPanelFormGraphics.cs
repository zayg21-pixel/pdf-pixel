using PdfPixel.Annotations;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Rendering;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Draws the focused form field: the frame around its widget and the open editor.
/// </summary>
internal sealed class PdfPanelFormGraphics
{
    private const float FrameThickness = 1f;
    private const float FrameDistance = 2f;
    private const float FrameCornerRadius = 2f;
    private const float FrameDashLength = 3f;
    private const float FrameGapLength = 2f;
    private const float ScrollMargin = 10f;

    // Half of the line of the frame, and the pixels smoothing adds around it.
    private const float DrawnAreaMargin = 2f;

    private static readonly PdfColor FrameColor = new([26f / 255f, 115f / 255f, 232f / 255f]);

    private readonly PdfPanelContext _context;
    private readonly PdfPanelGraphics _graphics;
    private PdfAnnotationPopup? _drawnWidget;
    private PdfRectangle _drawnFrame;
    private float _drawnUnit;

    /// <summary>
    /// Initializes a new instance drawing into <paramref name="graphics"/>.
    /// </summary>
    public PdfPanelFormGraphics(PdfPanelContext context, PdfPanelGraphics graphics)
    {
        _context = context;
        _graphics = graphics;
    }

    /// <summary>
    /// Scrolls the frame around <paramref name="widget"/> into view.
    /// </summary>
    public void ScrollIntoView(PdfAnnotationPopup widget)
    {
        float unit = GetUnit();
        PdfPanelPage page = _context.Document.Pages[widget.PageAnnotation.Page.PageNumber - 1];

        _context.ScrollIntoView(page, GetFrame(widget, unit).Inflate(ScrollMargin * unit));
    }

    /// <summary>
    /// Draws the frame around <paramref name="widget"/>, the focused one, and its <paramref name="editor"/> if it has one.
    /// </summary>
    public void Update(PdfAnnotationPopup? widget, PdfPanelFieldEditor? editor)
    {
        PdfRectangle frame = PdfRectangle.Empty;

        float unit = GetUnit();

        if (widget != null)
        {
            frame = GetFrame(widget, unit);
        }

        // Together with the graphics, so that no tile is drawn with neither the annotation nor its editor.
        if (_drawnWidget != null)
        {
            _drawnWidget.PanelAnnotation.Kind = PdfPanelAnnotationKind.Dynamic;
        }

        if (widget != null && editor != null)
        {
            widget.PanelAnnotation.Kind = PdfPanelAnnotationKind.Editing;
        }

        if (widget == _drawnWidget
            && frame == _drawnFrame
            && unit == _drawnUnit
            && editor?.IsChanged != true)
        {
            return;
        }

        if (_drawnWidget != null)
        {
            _graphics.SetRecording(_drawnWidget.PageAnnotation.Page.PageNumber, PdfPanelGraphicsLayer.Forms, null);
        }

        if (widget != null)
        {
            _graphics.SetRecording(
                widget.PageAnnotation.Page.PageNumber,
                PdfPanelGraphicsLayer.Forms,
                CreateRecording(widget, editor, frame, unit),
                GetDrawnArea(widget, editor, frame, unit));
        }

        _drawnWidget = widget;
        _drawnFrame = frame;
        _drawnUnit = unit;

        if (editor != null)
        {
            editor.IsChanged = false;
        }
    }

    private PdfRectangle GetFrame(PdfAnnotationPopup widget, float unit)
    {
        PdfAnnotation annotation = widget.PageAnnotation.Content;
        PdfMatrix annotationToPage = widget.GetAnnotationToPageMatrix(_context.Scale, _context.ReferenceScale);

        return annotationToPage.MapRect(annotation.Rectangle).Inflate(FrameDistance * unit);
    }

    /// <summary>
    /// Returns the area of the page the frame and the editor are drawn in.
    /// </summary>
    private PdfRectangle GetDrawnArea(PdfAnnotationPopup widget, PdfPanelFieldEditor? editor, in PdfRectangle frame, float unit)
    {
        PdfRectangle area = frame;

        if (editor?.OuterBounds != null)
        {
            PdfMatrix uprightToPage = widget.GetUprightToPageMatrix(_context.Scale, _context.ReferenceScale);
            area = PdfRectangle.Union(area, uprightToPage.MapRect(editor.OuterBounds.Value));
        }

        return area.Inflate(DrawnAreaMargin * unit);
    }

    private PdfCommandRecorder CreateRecording(PdfAnnotationPopup widget, PdfPanelFieldEditor? editor, in PdfRectangle frame, float unit)
    {
        PdfCommandRecorder recorder = new();

        if (editor != null)
        {
            PdfMatrix uprightToPage = widget.GetUprightToPageMatrix(_context.Scale, _context.ReferenceScale);
            float editorUnit = unit / uprightToPage.GetAxisLengths().Height;

            recorder.Process(SaveStateCommand.Instance);
            recorder.Process(new ConcatMatrixCommand(uprightToPage));

            lock (_context.Document.DocumentLocker)
            {
                editor.Draw(recorder, editorUnit);
            }

            recorder.Process(RestoreStateCommand.Instance);
        }

        PdfPathBuilder border = new();
        border.AddRoundRect(frame, FrameCornerRadius * unit, FrameCornerRadius * unit);

        var dashPattern = new float[] { FrameDashLength * unit, FrameGapLength * unit };
        PdfStrokeStyle strokeStyle = new(FrameThickness * unit, dashPattern: dashPattern);
        PdfPaint paint = new PdfPaint(strokeStyle)
            .WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, FrameColor);

        recorder.Process(new DrawPathCommand(border.ToPath(), paint));

        return recorder;
    }

    /// <summary>
    /// Returns one point at a zoom of 100%, which keeps what is drawn the same on screen at every zoom.
    /// </summary>
    private float GetUnit() => _context.ReferenceScale / _context.Scale;
}
