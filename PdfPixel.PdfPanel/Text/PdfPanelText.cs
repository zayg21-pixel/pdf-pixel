using PdfPixel.Color;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Input;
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

    internal static readonly PdfRgbaColor DefaultSelectionColor = new(50f / 255f, 100f / 255f, 220f / 255f, 80f / 255f);

    private readonly PdfPanelDocument _panelDocument;
    private readonly PdfPanelInput _input;
    private readonly bool[] _extractedPages;
    private int _extractedPageCount;
    private int? _anchorPageNumber;
    private int? _anchorCharIndex;
    private int? _currentCharIndex;
    private PdfPanelTextRange? _drawnSelection;
    private PdfRgbaColor _drawnSelectionColor;
    private float _drawnLineMergeThreshold;
    private bool _isPointerOverText;

    /// <summary>
    /// Initializes a new <see cref="PdfPanelText"/> with the given panel document, and subscribes it to the given input.
    /// </summary>
    internal PdfPanelText(PdfPanelDocument panelDocument, PdfPanelInput input)
    {
        _panelDocument = panelDocument ?? throw new ArgumentNullException(nameof(panelDocument));
        _input = input ?? throw new ArgumentNullException(nameof(input));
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
    /// Raised when the strips <see cref="GetSelectionStrips"/> returns for a page changed, or the color they are
    /// highlighted with.
    /// </summary>
    public event EventHandler<PdfPanelSelectionChangedEventArgs>? SelectionChanged;

    /// <summary>
    /// Whether the words of every page are extracted, not only of the pages that are rendered.
    /// </summary>
    public bool ExtractText { get; set; } = DefaultExtractText;

    /// <summary>
    /// Whether the words of every page have been extracted.
    /// </summary>
    public bool IsTextExtracted => _extractedPageCount == _extractedPages.Length;

    /// <summary>
    /// Distance from a character within which the pointer counts as being over it, in unscaled panel space.
    /// </summary>
    public float CharacterHitRadius { get; set; } = DefaultCharacterHitRadius;

    /// <summary>
    /// Vertical distance between two characters, as a fraction of character height, within which
    /// they highlight as one strip.
    /// </summary>
    public float LineMergeThreshold { get; set; } = DefaultLineMergeThreshold;

    /// <summary>
    /// Color the selected text is highlighted with.
    /// </summary>
    public PdfRgbaColor SelectionColor { get; set; } = DefaultSelectionColor;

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
    /// Returns the selected characters of the given page as one strip per line, in unscaled page space, empty when the
    /// selection is on another page or the page's characters have not been extracted yet.
    /// </summary>
    public IReadOnlyList<PdfRectangle> GetSelectionStrips(int pageNumber)
    {
        PdfPanelTextRange? selection = GetSelection();

        if (selection == null || selection.Value.PageNumber != pageNumber)
        {
            return Array.Empty<PdfRectangle>();
        }

        PdfPageText? text = GetPageText(pageNumber);

        if (text == null)
        {
            return Array.Empty<PdfRectangle>();
        }

        return PdfPanelHighlightBuilder.GetStrips(GetBoundingBoxes(text, selection.Value), LineMergeThreshold);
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

        PdfRectangle? bounds = null;

        foreach (PdfRectangle boundingBox in GetBoundingBoxes(text, range))
        {
            bounds = (bounds == null)
                ? boundingBox
                : PdfRectangle.Union(bounds.Value, boundingBox);
        }

        return bounds;
    }

    /// <summary>
    /// Clamps the selection to the characters of <see cref="SelectionPageNumber"/> and raises
    /// <see cref="SelectionChanged"/> when the selection or its appearance changed.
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
            && SelectionColor.Equals(_drawnSelectionColor)
            && LineMergeThreshold == _drawnLineMergeThreshold)
        {
            return;
        }

        RaiseSelectionChanged(selection);
    }

    /// <summary>
    /// Raises <see cref="PageTextExtracted"/> for the given page, and <see cref="TextExtracted"/> when it was the last page without words.
    /// Raises <see cref="SelectionChanged"/> when the selection is on that page.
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
        RaiseSelectionChanged(GetSelection());
    }

    /// <summary>
    /// Marks again the pages whose words are extracted and raises <see cref="SelectionChanged"/> for the selection.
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
        RaiseSelectionChanged(GetSelection());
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

    /// <summary>
    /// Remembers <paramref name="selection"/> as the one drawn and raises <see cref="SelectionChanged"/> for the page it
    /// left and the page it is on.
    /// </summary>
    private void RaiseSelectionChanged(PdfPanelTextRange? selection)
    {
        PdfPanelTextRange? previousSelection = _drawnSelection;

        _drawnSelection = selection;
        _drawnSelectionColor = SelectionColor;
        _drawnLineMergeThreshold = LineMergeThreshold;

        if (previousSelection != null && previousSelection.Value.PageNumber != selection?.PageNumber)
        {
            SelectionChanged?.Invoke(this, new PdfPanelSelectionChangedEventArgs(previousSelection.Value.PageNumber));
        }

        if (selection != null)
        {
            SelectionChanged?.Invoke(this, new PdfPanelSelectionChangedEventArgs(selection.Value.PageNumber));
        }
    }

    private void OnPointerMoved(object? sender, PdfPanelPointerEventArgs args)
    {
        if (args.IsHandled || !AllowSelection)
        {
            _isPointerOverText = false;
            return;
        }

        _isPointerOverText = HitTestCharacter(args.Position, CharacterHitRadius) != null;

        if (_isPointerOverText)
        {
            args.IsHandled = true;
            args.Cursor = PdfPanelCursor.IBeam;
        }
    }

    private void OnPointerClicked(object? sender, PdfPanelPointerEventArgs args)
    {
        ClearSelection();

        if (!args.IsHandled && AllowSelection && HitTestCharacter(args.Position, CharacterHitRadius) != null)
        {
            args.IsHandled = true;
        }
    }

    private void OnPointerExited(object? sender, EventArgs args) => _isPointerOverText = false;

    private void OnDragStarted(object? sender, PdfPanelDragEventArgs args)
    {
        ClearSelection();

        PdfPanelPagePoint? anchorPoint = args.StartPosition.PagePoint;

        if (!AllowSelection || anchorPoint == null)
        {
            return;
        }

        int? charIndex = HitTestCharacter(args.StartPosition, CharacterHitRadius);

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

        int? charIndex = HitTestCharacterNearest(text.BoundingBoxes, pagePoint.Value.Position);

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

    private int? HitTestCharacter(in PdfPanelPointerPosition position, float? maxDistance)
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

        return HitTestCharacterNearest(text.BoundingBoxes, pagePoint.Value.Position, maxDistance);
    }

    /// <summary>
    /// Returns the bounding boxes of the characters of <paramref name="text"/> in <paramref name="range"/>.
    /// </summary>
    internal static ReadOnlySpan<PdfRectangle> GetBoundingBoxes(PdfPageText text, in PdfPanelTextRange range)
    {
        PdfPanelTextRange clampedRange = ClampRange(text, range);

        return text.BoundingBoxes.Slice(clampedRange.StartIndex, clampedRange.Length);
    }

    /// <summary>
    /// Returns <paramref name="range"/> clamped to the characters of <paramref name="text"/>.
    /// </summary>
    private static PdfPanelTextRange ClampRange(PdfPageText text, in PdfPanelTextRange range)
    {
        int start = Math.Min(Math.Max(range.StartIndex, 0), text.CharacterCount);
        int end = Math.Min(Math.Max(range.StartIndex + range.Length, start), text.CharacterCount);

        return new PdfPanelTextRange(range.PageNumber, start, end - start);
    }

    /// <summary>
    /// Returns the index of the character whose box is nearest to <paramref name="point"/>, the one whose center is
    /// nearest among boxes at the same distance (such as boxes the point is inside), or <see langword="null"/> when the
    /// nearest box is farther than <paramref name="maxDistance"/>.
    /// </summary>
    private static int? HitTestCharacterNearest(in ReadOnlySpan<PdfRectangle> boundingBoxes, in PdfPoint point, float? maxDistance = null)
    {
        int closestIndex = 0;
        float closestDistance = float.MaxValue;
        float closestCenterDistance = float.MaxValue;

        for (int characterIndex = 0; characterIndex < boundingBoxes.Length; characterIndex++)
        {
            PdfRectangle characterBox = boundingBoxes[characterIndex];
            float distance = GetSquaredDistance(point, characterBox);
            float centerDistance = GetSquaredDistance(point, characterBox.MidX, characterBox.MidY);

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
    /// Returns the squared distance from <paramref name="point"/> to the nearest point of <paramref name="box"/>, zero
    /// inside it.
    /// </summary>
    private static float GetSquaredDistance(in PdfPoint point, in PdfRectangle box)
    {
        float dx = Math.Max(Math.Max(box.Left - point.X, point.X - box.Right), 0);
        float dy = Math.Max(Math.Max(box.Top - point.Y, point.Y - box.Bottom), 0);

        return (dx * dx) + (dy * dy);
    }

    private static float GetSquaredDistance(in PdfPoint point, float x, float y)
    {
        float dx = point.X - x;
        float dy = point.Y - y;

        return (dx * dx) + (dy * dy);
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
