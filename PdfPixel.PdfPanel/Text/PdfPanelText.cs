using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Caret;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.Text;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Text;

/// <summary>
/// Text of the panel: text extraction and text selection.
/// </summary>
public sealed class PdfPanelText
{
    internal const bool DefaultExtractText = false;
    internal const bool DefaultAllowSelection = true;
    internal const float DefaultCharacterHitRadius = 10f;
    internal const float DefaultLineMergeThreshold = 0.5f;

    internal static readonly PdfPaint DefaultSelectionPaint = new PdfPaint(PdfPaintStyle.Fill)
        .WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, new PdfColor([50f / 255f, 100f / 255f, 220f / 255f]))
        .WithAlpha(80f / 255f);

    private static readonly PdfPaint CaretPaint = new PdfPaint(PdfPaintStyle.Fill)
        .WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, new PdfColor([0f, 0f, 0f]));

    private readonly PdfPanelContext _context;
    private readonly PdfPanelDocument _panelDocument;
    private readonly PdfPanelInput _input;
    private readonly PdfPanelCaret _caret;
    private readonly PdfPanelGraphics _graphics;
    private readonly bool[] _extractedPages;
    private int _extractedPageCount;
    private int? _anchorPageNumber;
    private int? _anchorCharIndex;
    private int? _currentCharIndex;
    private PdfPanelTextRange? _drawnSelection;
    private PdfPaint? _drawnSelectionPaint;
    private float _drawnLineMergeThreshold;
    private bool _isPointerOverText;

    /// <summary>
    /// Initializes a new <see cref="PdfPanelText"/> with the given panel document, caret and graphics, and subscribes it
    /// to the given input.
    /// </summary>
    internal PdfPanelText(
        PdfPanelContext context,
        PdfPanelDocument panelDocument,
        PdfPanelInput input,
        PdfPanelCaret caret,
        PdfPanelGraphics graphics)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _panelDocument = panelDocument ?? throw new ArgumentNullException(nameof(panelDocument));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _caret = caret ?? throw new ArgumentNullException(nameof(caret));
        _graphics = graphics ?? throw new ArgumentNullException(nameof(graphics));
        _extractedPages = new bool[panelDocument.Pages.Count];

        for (int pageNumber = 1; pageNumber <= _extractedPages.Length; pageNumber++)
        {
            MarkExtracted(pageNumber);
        }

        _input.PointerMoved += OnPointerMoved;
        _input.PointerClicked += OnPointerClicked;
        _input.PointerExited += OnPointerExited;
        _input.DragStarted += OnDragStarted;
        _input.DragMoved += OnDragMoved;
        _input.DragEnded += OnDragEnded;
    }

    /// <summary>
    /// Raised when the words of a page have been extracted.
    /// </summary>
    public event EventHandler<PageTextExtractedEventArgs>? PageTextExtracted;

    /// <summary>
    /// Raised when <see cref="IsTextExtracted"/> becomes <see langword="true"/>.
    /// </summary>
    public event EventHandler? TextExtracted;

    /// <summary>
    /// Whether the words of every page are extracted, not only of the pages that are rendered.
    /// </summary>
    public bool ExtractText { get; set; } = DefaultExtractText;

    /// <summary>
    /// Whether the words of every page have been extracted.
    /// </summary>
    public bool IsTextExtracted => _extractedPageCount == _extractedPages.Length;

    /// <summary>
    /// Distance from a character within which the pointer counts as being over it, in points at a zoom of 100%: the
    /// same distance on screen at every zoom.
    /// </summary>
    public float CharacterHitRadius { get; set; } = DefaultCharacterHitRadius;

    /// <summary>
    /// Vertical distance between two characters, as a fraction of character height, within which
    /// they highlight as one strip.
    /// </summary>
    public float LineMergeThreshold { get; set; } = DefaultLineMergeThreshold;

    /// <summary>
    /// Paint the selected text is highlighted with.
    /// </summary>
    public PdfPaint SelectionPaint { get; set; } = DefaultSelectionPaint;

    /// <summary>
    /// Whether text can be selected with the pointer.
    /// </summary>
    public bool AllowSelection { get; set; } = DefaultAllowSelection;

    /// <summary>
    /// 1-based number of the page the selection is on, or <see langword="null"/> when nothing is selected.
    /// </summary>
    public int? SelectionPageNumber { get; set; }

    /// <summary>
    /// Index of the first selected character on <see cref="SelectionPageNumber"/>.
    /// </summary>
    public int SelectionStart { get; set; }

    /// <summary>
    /// Number of selected characters on <see cref="SelectionPageNumber"/>.
    /// </summary>
    public int SelectionLength { get; set; }

    /// <summary>
    /// Whether the pointer is currently over a text character.
    /// </summary>
    public bool IsPointerOverText => _isPointerOverText;

    /// <summary>
    /// The text content of the current selection, or empty if nothing is selected.
    /// </summary>
    public string SelectedText
    {
        get
        {
            PdfPanelTextRange? selection = GetSelection();

            return (selection == null) ? string.Empty : GetText(selection.Value);
        }
    }

    /// <summary>
    /// Returns the text of the characters in <paramref name="range"/>, or empty if the page's characters have not been extracted yet.
    /// </summary>
    public string GetText(in PdfPanelTextRange range)
    {
        PdfPageText? text = GetPageText(range.PageNumber);

        if (text == null)
        {
            return string.Empty;
        }

        PdfPanelTextRange clampedRange = ClampRange(text, range);

        return text.GetCharacterText(clampedRange.StartIndex, clampedRange.Length).ToString();
    }

    /// <summary>
    /// Returns the text of the given page, or <see langword="null"/> if it has not been extracted yet or has no words.
    /// </summary>
    public PdfPageText? GetPageText(int pageNumber)
    {
        PdfPageText? text = _panelDocument.GetPageText(pageNumber);

        if (text == null || text.Words.Length == 0)
        {
            return null;
        }

        return text;
    }

    /// <summary>
    /// Returns the area the characters in <paramref name="range"/> cover, in unscaled page space,
    /// or <see langword="null"/> if the page's characters have not been extracted yet.
    /// </summary>
    internal PdfRectangle? GetBounds(in PdfPanelTextRange range)
    {
        PdfPageText? text = GetPageText(range.PageNumber);

        if (text == null)
        {
            return null;
        }

        PdfPanelTextRange clampedRange = ClampRange(text, range);
        PdfRectangle? bounds = null;

        for (int characterIndex = clampedRange.StartIndex; characterIndex < clampedRange.StartIndex + clampedRange.Length; characterIndex++)
        {
            PdfRectangle boundingBox = text.GetPageBoundingBox(characterIndex);

            bounds = (bounds == null)
                ? boundingBox
                : PdfRectangle.Union(bounds.Value, boundingBox);
        }

        return bounds;
    }

    /// <summary>
    /// Clamps the selection to the characters of <see cref="SelectionPageNumber"/> and updates the selection graphics
    /// when the selection or its appearance changed.
    /// </summary>
    internal void Synchronize()
    {
        if (!AllowSelection)
        {
            ClearSelection();
        }

        ClampSelection();

        PdfPanelTextRange? selection = GetSelection();

        if (selection == _drawnSelection
            && ReferenceEquals(SelectionPaint, _drawnSelectionPaint)
            && LineMergeThreshold == _drawnLineMergeThreshold)
        {
            return;
        }

        UpdateGraphics(selection);
    }

    /// <summary>
    /// Raises <see cref="PageTextExtracted"/> for the given page, and <see cref="TextExtracted"/> when it was the last page without words.
    /// Updates the selection graphics when the selection is on that page.
    /// </summary>
    internal void OnPageTextExtracted(int pageNumber)
    {
        bool wasTextExtracted = IsTextExtracted;

        MarkExtracted(pageNumber);
        PageTextExtracted?.Invoke(this, new PageTextExtractedEventArgs(pageNumber));

        if (!wasTextExtracted && IsTextExtracted)
        {
            TextExtracted?.Invoke(this, EventArgs.Empty);
        }

        if (SelectionPageNumber != pageNumber)
        {
            return;
        }

        ClampSelection();
        UpdateGraphics(GetSelection());
    }

    /// <summary>
    /// Marks again the pages whose words are extracted and updates the selection graphics.
    /// </summary>
    internal void OnExtractedContentCleared()
    {
        Array.Clear(_extractedPages, 0, _extractedPages.Length);
        _extractedPageCount = 0;

        for (int pageNumber = 1; pageNumber <= _extractedPages.Length; pageNumber++)
        {
            MarkExtracted(pageNumber);
        }

        ClampSelection();
        UpdateGraphics(GetSelection());
    }

    private void MarkExtracted(int pageNumber)
    {
        if (_extractedPages[pageNumber - 1] || _panelDocument.GetPageText(pageNumber) == null)
        {
            return;
        }

        _extractedPages[pageNumber - 1] = true;
        _extractedPageCount++;
    }

    private PdfPanelTextRange? GetSelection()
    {
        if (SelectionPageNumber == null || SelectionLength <= 0)
        {
            return null;
        }

        return new PdfPanelTextRange(SelectionPageNumber.Value, SelectionStart, SelectionLength);
    }

    private void ClampSelection()
    {
        if (SelectionPageNumber == null)
        {
            return;
        }

        PdfPageText? text = GetPageText(SelectionPageNumber.Value);

        if (text == null)
        {
            return;
        }

        int characterCount = text.CharacterCount;

        SelectionStart = Math.Max(Math.Min(SelectionStart, characterCount), 0);
        SelectionLength = Math.Max(Math.Min(SelectionLength, characterCount - SelectionStart), 0);
    }

    private void UpdateGraphics(PdfPanelTextRange? selection)
    {
        if (_drawnSelection != null && _drawnSelection.Value.PageNumber != selection?.PageNumber)
        {
            _graphics.SetRecording(_drawnSelection.Value.PageNumber, PdfPanelGraphicsLayer.Selection, null);
        }

        if (selection != null)
        {
            _graphics.SetRecording(selection.Value.PageNumber, PdfPanelGraphicsLayer.Selection, CreateSelectionRecording(selection.Value));
        }

        _drawnSelection = selection;
        _drawnSelectionPaint = SelectionPaint;
        _drawnLineMergeThreshold = LineMergeThreshold;
    }

    private PdfCommandRecorder? CreateSelectionRecording(in PdfPanelTextRange selection)
    {
        PdfPageText? text = GetPageText(selection.PageNumber);

        if (text == null)
        {
            return null;
        }

        PdfCommandRecorder recorder = new();
        PdfPanelHighlightBuilder.DrawHighlight(recorder, text, ClampRange(text, selection), SelectionPaint, LineMergeThreshold);

        return recorder;
    }

    private void OnPointerMoved(object? sender, PdfPanelPointerEventArgs args)
    {
        if (args.IsHandled || !AllowSelection)
        {
            _isPointerOverText = false;
            return;
        }

        _isPointerOverText = HitTestCharacter(args.Position) != null;

        if (_isPointerOverText)
        {
            args.IsHandled = true;
            args.Cursor = PdfPanelCursor.IBeam;
        }
    }

    private void OnPointerClicked(object? sender, PdfPanelPointerEventArgs args)
    {
        ClearSelection();

        if (args.IsHandled)
        {
            return;
        }

        _caret.Hide();

        if (!AllowSelection)
        {
            return;
        }

        int? characterIndex = HitTestCharacter(args.Position);

        if (characterIndex != null)
        {
            args.IsHandled = true;
            ShowCaret(args.Position, characterIndex.Value);
        }
    }

    /// <summary>
    /// Shows the caret at the side of the character that is nearer to <paramref name="position"/>.
    /// </summary>
    private void ShowCaret(in PdfPanelPointerPosition position, int characterIndex)
    {
        PdfPanelPagePoint? pagePoint = position.PagePoint;

        if (pagePoint == null)
        {
            return;
        }

        PdfPageText? text = GetPageText(pagePoint.Value.PageNumber);

        if (text == null)
        {
            return;
        }

        // The boxes are upright, as if the text was turned back by its angle.
        float angle = text.GetAngle(characterIndex);
        PdfRectangle box = text.BoundingBoxes[characterIndex];
        PdfPoint uprightPoint = PdfMatrix.CreateRotation(-angle).MapPoint(pagePoint.Value.Position);
        float x = (uprightPoint.X < box.MidX) ? box.Left : box.Right;
        PdfMatrix uprightToPage = PdfMatrix.CreateRotation(angle);

        _caret.Show(
            pagePoint.Value.PageNumber,
            uprightToPage.MapPoint(new PdfPoint(x, box.Top)),
            uprightToPage.MapPoint(new PdfPoint(x, box.Bottom)),
            CaretPaint);
    }

    private void OnPointerExited(object? sender, EventArgs args) => _isPointerOverText = false;

    private void OnDragStarted(object? sender, PdfPanelDragEventArgs args)
    {
        ClearSelection();

        if (args.IsHandled)
        {
            return;
        }

        _caret.Hide();

        PdfPanelPagePoint? anchorPoint = args.StartPosition.PagePoint;

        if (!AllowSelection || anchorPoint == null)
        {
            return;
        }

        int? charIndex = HitTestCharacter(args.StartPosition);

        if (charIndex == null)
        {
            return;
        }

        _anchorPageNumber = anchorPoint.Value.PageNumber;
        _anchorCharIndex = charIndex.Value;

        ExtendSelection(args.Position);
    }

    private void OnDragMoved(object? sender, PdfPanelDragEventArgs args) => ExtendSelection(args.Position);

    private void OnDragEnded(object? sender, PdfPanelDragEventArgs args)
    {
        ExtendSelection(args.Position);

        if (SelectionPageNumber == null)
        {
            _anchorPageNumber = null;
        }

        _anchorCharIndex = null;
        _currentCharIndex = null;
    }

    private void ExtendSelection(in PdfPanelPointerPosition position)
    {
        PdfPanelPagePoint? pagePoint = position.PagePoint;

        if (_anchorPageNumber == null || _anchorCharIndex == null || pagePoint == null)
        {
            return;
        }

        if (pagePoint.Value.PageNumber != _anchorPageNumber.Value)
        {
            return;
        }

        PdfPageText? text = GetPageText(pagePoint.Value.PageNumber);

        if (text == null)
        {
            return;
        }

        int? charIndex = HitTestCharacterNearest(text, pagePoint.Value.Position);

        if (charIndex == null || charIndex == _currentCharIndex)
        {
            return;
        }

        _currentCharIndex = charIndex;

        int start =Math.Max(Math.Min(_anchorCharIndex.Value, charIndex.Value), 0);
        int end = Math.Min(Math.Max(_anchorCharIndex.Value, charIndex.Value), text.CharacterCount - 1);

        SelectionPageNumber = _anchorPageNumber.Value;
        SelectionStart = start;
        SelectionLength = end - start + 1;
    }

    private void ClearSelection()
    {
        _anchorPageNumber = null;
        _anchorCharIndex = null;
        _currentCharIndex = null;

        SelectionPageNumber = null;
        SelectionStart = 0;
        SelectionLength = 0;
    }

    /// <summary>
    /// Returns the index of the character nearest to <paramref name="position"/>, or <see langword="null"/> when none is
    /// within <see cref="CharacterHitRadius"/>.
    /// </summary>
    private int? HitTestCharacter(in PdfPanelPointerPosition position)
    {
        PdfPanelPagePoint? pagePoint = position.PagePoint;

        if (pagePoint == null)
        {
            return null;
        }

        PdfPageText? text = GetPageText(pagePoint.Value.PageNumber);

        if (text == null)
        {
            return null;
        }

        float maxDistance = CharacterHitRadius * _context.ReferenceScale / _context.Scale;

        return HitTestCharacterNearest(text, pagePoint.Value.Position, maxDistance);
    }

    /// <summary>
    /// Returns <paramref name="range"/> clamped to the characters of <paramref name="text"/>.
    /// </summary>
    internal static PdfPanelTextRange ClampRange(PdfPageText text, in PdfPanelTextRange range)
    {
        int start = Math.Min(Math.Max(range.StartIndex, 0), text.CharacterCount);
        int end = Math.Min(Math.Max(range.StartIndex + range.Length, start), text.CharacterCount);

        return new PdfPanelTextRange(range.PageNumber, start, end - start);
    }

    /// <summary>
    /// Returns the index of the character of <paramref name="text"/> whose box is nearest to <paramref name="point"/>,
    /// measured in the box's upright frame, the one whose center is nearest among boxes at the same distance (such as
    /// boxes the point is inside), or <see langword="null"/> when the nearest box is farther than
    /// <paramref name="maxDistance"/>.
    /// </summary>
    private static int? HitTestCharacterNearest(PdfPageText text, in PdfPoint point, float? maxDistance = null)
    {
        ReadOnlySpan<PdfRectangle> boundingBoxes = text.BoundingBoxes;
        int closestIndex = 0;
        float closestDistance = float.MaxValue;
        float closestCenterDistance = float.MaxValue;
        float uprightAngle = 0;
        PdfPoint uprightPoint = point;

        for (int characterIndex = 0; characterIndex < boundingBoxes.Length; characterIndex++)
        {
            float angle = text.GetAngle(characterIndex);

            if (angle != uprightAngle)
            {
                uprightAngle = angle;
                uprightPoint = PdfMatrix.CreateRotation(-angle).MapPoint(point);
            }

            PdfRectangle characterBox = boundingBoxes[characterIndex];
            float distance = characterBox.DistanceSquared(uprightPoint);
            float centerDistance = PdfPoint.DistanceSquared(uprightPoint, new PdfPoint(characterBox.MidX, characterBox.MidY));

            if (distance < closestDistance
                || (distance == closestDistance && centerDistance < closestCenterDistance))
            {
                closestDistance = distance;
                closestCenterDistance = centerDistance;
                closestIndex = characterIndex;
            }
        }

        if (maxDistance != null && closestDistance > maxDistance.Value * maxDistance.Value)
        {
            return null;
        }

        return closestIndex;
    }

    /// <summary>
    /// Unsubscribes from the input.
    /// </summary>
    internal void Dispose()
    {
        _input.PointerMoved -= OnPointerMoved;
        _input.PointerClicked -= OnPointerClicked;
        _input.PointerExited -= OnPointerExited;
        _input.DragStarted -= OnDragStarted;
        _input.DragMoved -= OnDragMoved;
        _input.DragEnded -= OnDragEnded;
    }
}
