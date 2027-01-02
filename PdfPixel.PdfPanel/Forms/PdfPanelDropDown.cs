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
    private PdfPanelFieldSpace? _space;
    private PdfRectangle _rectangle;
    private bool _needsOutline;
    private PdfMatrix _contentToPanel;
    private PdfRectangle _visibleRegion;
    private int? _pressedIndex;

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
    /// Opens the list with the options of <paramref name="field"/>, the combo box in <paramref name="space"/>, the one at
    /// <paramref name="selectedIndex"/> selected, and returns whether it did: it does not without options or while the page is
    /// not visible.
    /// </summary>
    public bool Open(PdfPanelFieldSpace space, PdfChoiceFormField field, PdfFieldTextStyle style, int? selectedIndex)
    {
        PdfPanelFramePage? page = space.FindFramePage();
        IReadOnlyList<PdfChoiceFormFieldOption> options = field.Options;

        if (page == null || options.Count == 0 || space.Widget.PageAnnotation.Content is not PdfWidgetAnnotation annotation)
        {
            return false;
        }

        _space = space;
        _contentToPanel = page.Value.ContentToPanel;
        _visibleRegion = page.Value.VisibleRegion;
        _needsOutline = annotation.AppearanceCharacteristics?.BorderColor == null
            || annotation.BorderStyle?.StyleType == PdfAnnotationBorderStyleType.Underline;

        PdfRectangle visibleArea = space.ToPageMatrix.Invert().MapRect(_visibleRegion);

        // The rows are measured and drawn with the fonts of the document.
        lock (_context.Document.DocumentLocker)
        {
            int rowCount = Place(annotation, style, visibleArea, Math.Min(options.Count, MaximumRowCount));
            IReadOnlyList<int> selectedIndices = Array.Empty<int>();
            int topIndex = 0;

            if (selectedIndex != null)
            {
                selectedIndices = new int[] { selectedIndex.Value };
                topIndex = Math.Max(0, Math.Min(selectedIndex.Value - (rowCount / 2), options.Count - rowCount));
            }

            PdfFieldBox box = new(annotation, _rectangle);
            ListBox = new PdfPanelListBox(space, box, style, options, allowsSeveralOptions: false, selectedIndices, topIndex);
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
            _space = null;
            IsChanged = true;
        }
    }

    /// <summary>
    /// Closes the list when its page was scrolled, zoomed or rotated, or another part of it is visible, and makes the option
    /// at <paramref name="pressedPoint"/> look pressed.
    /// </summary>
    public void Synchronize(PdfPoint? pressedPoint)
    {
        if (_space == null)
        {
            return;
        }

        PdfPanelFramePage? page = _space.FindFramePage();

        if (page == null || page.Value.ContentToPanel != _contentToPanel || page.Value.VisibleRegion != _visibleRegion)
        {
            Close();
        }

        int? pressedIndex = (pressedPoint != null) ? ListBox?.GetOptionAt(pressedPoint.Value) : null;
        IsChanged |= pressedIndex != _pressedIndex;
        _pressedIndex = pressedIndex;
    }

    /// <summary>
    /// Selects the next or previous option, and returns whether the list is open.
    /// </summary>
    public bool Move(int step)
    {
        if (ListBox == null)
        {
            return false;
        }

        ListBox.Move(step, extendsSelection: false);
        IsChanged = true;

        return true;
    }

    /// <summary>
    /// Returns whether the mouse wheel or a finger at <paramref name="point"/> scrolls the list.
    /// </summary>
    public bool CanScrollAt(in PdfPoint point) => ListBox?.CanScroll == true && Contains(point);

    /// <summary>
    /// Scrolls the list by <paramref name="distance"/>, and selects the option that is then at
    /// <paramref name="pointerPoint"/>, if the mouse is there.
    /// </summary>
    public void Scroll(float distance, PdfPoint? pointerPoint)
    {
        ListBox?.ScrollBy(distance);
        IsChanged = true;

        if (pointerPoint != null)
        {
            SelectAt(pointerPoint.Value);
        }
    }

    /// <summary>
    /// Returns whether <paramref name="point"/> is over the open list.
    /// </summary>
    public bool Contains(in PdfPoint point) => ListBox != null && _rectangle.Contains(point);

    /// <summary>
    /// Selects the option at <paramref name="point"/>, and returns whether there is one.
    /// </summary>
    public bool SelectAt(in PdfPoint point)
    {
        if (ListBox?.SelectAt(point) != true)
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
    public void Draw(IPdfCommandProcessor processor)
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

        ListBox.Draw(processor, _pressedIndex);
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

    /// <summary>
    /// Returns the point of the open list <paramref name="position"/> is over, or <see langword="null"/> when it is not.
    /// </summary>
    private PdfPoint? GetPointInList(in PdfPanelPointerPosition position)
    {
        PdfPoint? point = _space?.GetPoint(position);

        return (point != null && Contains(point.Value)) ? point : null;
    }

    private void OnPointerMoved(object? sender, PdfPanelPointerEventArgs args)
    {
        PdfPoint? point = GetPointInList(args.Position);

        if (point != null)
        {
            args.IsHandled = true;
            SelectAt(point.Value);
        }
    }

    private void OnPointerPressed(object? sender, PdfPanelPointerEventArgs args) => args.IsHandled |= GetPointInList(args.Position) != null;

    private void OnPointerReleased(object? sender, PdfPanelPointerEventArgs args) => args.IsHandled |= GetPointInList(args.Position) != null;

    private void OnPointerClicked(object? sender, PdfPanelPointerEventArgs args)
    {
        PdfPoint? point = GetPointInList(args.Position);

        if (point == null)
        {
            return;
        }

        args.IsHandled = true;

        if (ListBox?.GrabScrollBar(point.Value) == true)
        {
            IsChanged = true;
        }
        else if (SelectAt(point.Value))
        {
            OptionClicked?.Invoke(this, EventArgs.Empty);
        }
    }
}
