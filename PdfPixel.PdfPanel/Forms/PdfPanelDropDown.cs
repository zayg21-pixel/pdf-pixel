using PdfPixel.Annotations;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Rendering;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// The list of options that opens next to a combo box, below it or above it, within the visible part of the page. It
/// covers the annotations under it: while it is open, it takes the pointer over it.
/// </summary>
internal sealed class PdfPanelDropDown
{
    private const int MaximumRowCount = 8;
    private const float Distance = 4f;
    private const float OutlineThickness = 1f;
    private const float OutlineCornerRadius = 1f;

    private static readonly PdfPaint BackgroundPaint = new PdfPaint(PdfPaintStyle.Fill)
        .WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, new PdfColor([1f, 1f, 1f]));

    private static readonly PdfPaint OutlinePaint = new PdfPaint(new PdfStrokeStyle(OutlineThickness))
        .WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, new PdfColor([135f / 255f, 135f / 255f, 135f / 255f]));

    private readonly PdfPanelContext _context;
    private readonly PdfPanelInput _input;
    private PdfAnnotationPopup? _widget;
    private PdfRectangle _rectangle;
    private bool _needsOutline;
    private PdfMatrix _contentToPanel;
    private PdfRectangle _visibleRegion;

    /// <summary>
    /// Initializes a closed <see cref="PdfPanelDropDown"/> and subscribes it to <paramref name="input"/>, before everything
    /// it can cover.
    /// </summary>
    public PdfPanelDropDown(PdfPanelContext context, PdfPanelInput input)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _input = input ?? throw new ArgumentNullException(nameof(input));

        _input.PointerMoved += OnPointerMoved;
        _input.PointerPressed += OnPointerPressed;
        _input.PointerReleased += OnPointerReleased;
        _input.PointerClicked += OnPointerClicked;
    }

    /// <summary>
    /// Raised when an option is clicked, which is then the one selected in <see cref="ListBox"/>.
    /// </summary>
    public event EventHandler? OptionClicked;

    /// <summary>
    /// List of the options, or <see langword="null"/> while it is closed.
    /// </summary>
    public PdfPanelListBox? ListBox { get; private set; }

    /// <summary>
    /// Rectangle of the open list, in the space its combo box is drawn upright in, or <see langword="null"/> while it is
    /// closed.
    /// </summary>
    public PdfRectangle? Bounds
    {
        get
        {
            if (ListBox == null)
            {
                return null;
            }

            return _rectangle;
        }
    }

    /// <summary>
    /// Whether the list changed since it was last drawn.
    /// </summary>
    public bool IsChanged { get; set; }

    /// <summary>
    /// Opens the list with the options of <paramref name="comboBox"/>, the editor of <paramref name="widget"/>, and returns
    /// whether it did: it does not without options or while the page is not visible.
    /// </summary>
    public bool Open(PdfAnnotationPopup widget, PdfPanelComboBox comboBox)
    {
        PdfPanelFramePage? page = FindFramePage(widget);
        IReadOnlyList<PdfChoiceFormFieldOption> options = comboBox.Field.Options;

        if (page == null || options.Count == 0 || widget.PageAnnotation.Content is not PdfWidgetAnnotation annotation)
        {
            return false;
        }

        _widget = widget;
        _contentToPanel = page.Value.ContentToPanel;
        _visibleRegion = page.Value.VisibleRegion;
        _needsOutline = annotation.AppearanceCharacteristics?.BorderColor == null
            || annotation.BorderStyle?.StyleType == PdfAnnotationBorderStyleType.Underline;

        PdfMatrix uprightToPage = widget.GetUprightToPageMatrix(_context.Scale, _context.ReferenceScale);
        PdfRectangle visibleArea = uprightToPage.Invert().MapRect(_visibleRegion);

        // The rows are measured and drawn with the fonts of the document.
        lock (_context.Document.DocumentLocker)
        {
            int rowCount = Place(annotation, comboBox.Style, visibleArea, Math.Min(options.Count, MaximumRowCount));
            IReadOnlyList<int> selectedIndices = Array.Empty<int>();
            int topIndex = 0;

            if (comboBox.Field.SelectedIndices.Count > 0)
            {
                int selectedIndex = comboBox.Field.SelectedIndices[0];
                selectedIndices = new int[] { selectedIndex };
                topIndex = Math.Max(0, Math.Min(selectedIndex - (rowCount / 2), options.Count - rowCount));
            }

            PdfFieldBox box = new(annotation, _rectangle);
            ListBox = new PdfPanelListBox(box, comboBox.Style, options, allowsSeveralOptions: false, selectedIndices, topIndex);
        }

        IsChanged = true;

        return true;
    }

    /// <summary>
    /// Closes the list.
    /// </summary>
    public void Close()
    {
        if (ListBox != null)
        {
            ListBox = null;
            _widget = null;
            IsChanged = true;
        }
    }

    /// <summary>
    /// Closes the list when its page was scrolled, zoomed or rotated, or another part of it is visible.
    /// </summary>
    public void Synchronize()
    {
        if (_widget == null)
        {
            return;
        }

        PdfPanelFramePage? page = FindFramePage(_widget);

        if (page == null || page.Value.ContentToPanel != _contentToPanel || page.Value.VisibleRegion != _visibleRegion)
        {
            Close();
        }
    }

    /// <summary>
    /// Returns whether <paramref name="position"/> is over the open list.
    /// </summary>
    public bool Contains(in PdfPanelPointerPosition position)
    {
        PdfPoint? point = GetPoint(position);

        return point != null && _rectangle.Contains(point.Value);
    }

    /// <summary>
    /// Selects the option under <paramref name="position"/>, and returns whether there is one.
    /// </summary>
    public bool SelectAt(in PdfPanelPointerPosition position)
    {
        PdfPoint? point = GetPoint(position);

        if (point == null || ListBox?.SelectAt(point.Value) != true)
        {
            return false;
        }

        IsChanged = true;

        return true;
    }

    /// <summary>
    /// Draws the list, if it is open.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="pressedIndex">The index of the option that looks pressed, or <see langword="null"/> for none.</param>
    /// <param name="unit">One point at a zoom of 100%.</param>
    public void Draw(IPdfCommandProcessor processor, int? pressedIndex, float unit)
    {
        if (ListBox == null)
        {
            return;
        }

        // A field without colors shows the page through its box, which the list must not.
        PdfPathBuilder outline = new();
        outline.AddRoundRect(_rectangle.Inflate(-OutlineThickness / 2f), OutlineCornerRadius, OutlineCornerRadius);
        PdfPath outlinePath = outline.ToPath();
        processor.Process(new DrawPathCommand(outlinePath, BackgroundPaint));

        if (_needsOutline)
        {
            processor.Process(new DrawPathCommand(outlinePath, OutlinePaint));
        }

        ListBox.Draw(processor, pressedIndex, unit);
    }

    /// <summary>
    /// Unsubscribes from the input.
    /// </summary>
    public void Dispose()
    {
        _input.PointerMoved -= OnPointerMoved;
        _input.PointerPressed -= OnPointerPressed;
        _input.PointerReleased -= OnPointerReleased;
        _input.PointerClicked -= OnPointerClicked;
    }

    /// <summary>
    /// Places the list below the widget when <paramref name="rowCount"/> rows fit there in
    /// <paramref name="visibleArea"/>, otherwise on the side with more room, and returns how many rows it has.
    /// </summary>
    private int Place(PdfWidgetAnnotation annotation, PdfFieldTextStyle style, in PdfRectangle visibleArea, int rowCount)
    {
        // The y axis points up, so the bottom of a rectangle is its upper edge.
        PdfRectangle field = annotation.UprightRectangle;
        float roomBelow = field.Top - Distance - visibleArea.Top;
        float roomAbove = visibleArea.Bottom - field.Bottom - Distance;
        float padding = annotation.ContentPadding * 2f;
        float height = PdfFieldOptionRows.GetAreaHeight(style, rowCount) + padding;
        bool isBelow = height <= roomBelow || roomBelow >= roomAbove;
        float room = isBelow ? roomBelow : roomAbove;

        while (rowCount > 1 && height > room)
        {
            rowCount--;
            height = PdfFieldOptionRows.GetAreaHeight(style, rowCount) + padding;
        }

        float top = isBelow ? field.Top - Distance - height : field.Bottom + Distance;
        _rectangle = new PdfRectangle(field.Left, top, field.Right, top + height);

        return rowCount;
    }

    private PdfPanelFramePage? FindFramePage(PdfAnnotationPopup widget)
    {
        PdfPanelFrame frame = new(_context);

        foreach (PdfPanelFramePage page in frame.Pages)
        {
            if (page.Page.PageNumber == widget.PageAnnotation.Page.PageNumber)
            {
                return page;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns <paramref name="position"/> in the space of the list, or <see langword="null"/> when the list is closed or on
    /// another page.
    /// </summary>
    private PdfPoint? GetPoint(in PdfPanelPointerPosition position)
    {
        PdfPanelPagePoint? pagePoint = position.PagePoint;

        if (_widget == null || pagePoint == null || pagePoint.Value.PageNumber != _widget.PageAnnotation.Page.PageNumber)
        {
            return null;
        }

        return _widget.GetUprightToPageMatrix(_context.Scale, _context.ReferenceScale).Invert().MapPoint(pagePoint.Value.Position);
    }

    private void OnPointerMoved(object? sender, PdfPanelPointerEventArgs args)
    {
        if (Contains(args.Position))
        {
            args.IsHandled = true;
            SelectAt(args.Position);
        }
    }

    private void OnPointerPressed(object? sender, PdfPanelPointerEventArgs args) => args.IsHandled |= Contains(args.Position);

    private void OnPointerReleased(object? sender, PdfPanelPointerEventArgs args) => args.IsHandled |= Contains(args.Position);

    private void OnPointerClicked(object? sender, PdfPanelPointerEventArgs args)
    {
        if (!Contains(args.Position))
        {
            return;
        }

        args.IsHandled = true;

        if (SelectAt(args.Position))
        {
            OptionClicked?.Invoke(this, EventArgs.Empty);
        }
    }
}
