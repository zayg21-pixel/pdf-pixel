using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Rendering;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Annotations;

/// <summary>
/// Tracks the annotation under the pointer, reports clicks on it and draws the bubbles of the visible pages.
/// </summary>
public sealed class PdfPanelAnnotations
{
    private readonly PdfPanelContext _context;
    private readonly PdfPanelDocument _panelDocument;
    private readonly PdfPanelInput _input;
    private readonly PdfPanelGraphics _graphics;
    private readonly Dictionary<int, BubblesKey> _drawnBubbles = [];
    private bool _isOverActiveContent;

    /// <summary>
    /// Initializes a new <see cref="PdfPanelAnnotations"/> drawing its bubbles into <paramref name="graphics"/>, and
    /// subscribes it to the given input.
    /// </summary>
    internal PdfPanelAnnotations(PdfPanelContext context, PdfPanelDocument panelDocument, PdfPanelInput input, PdfPanelGraphics graphics)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _panelDocument = panelDocument ?? throw new ArgumentNullException(nameof(panelDocument));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _graphics = graphics ?? throw new ArgumentNullException(nameof(graphics));

        _input.PointerMoved += OnPointerMoved;
        _input.PointerPressed += OnPointerPressed;
        _input.PointerReleased += OnPointerReleased;
        _input.PointerClicked += OnPointerClicked;
        _input.PointerExited += OnPointerExited;
        _input.DragStarted += OnDragStarted;
        _context.Touch.DoubleTapped += OnDoubleTapped;
        _panelDocument.AnnotationsLoaded += OnAnnotationsLoaded;
    }

    /// <summary>
    /// Raised on the panel's synchronization context when a page's annotations were loaded: its first tiles show them
    /// with none under the pointer, and none of them responds to the pointer before
    /// <see cref="PdfPanelContext.Synchronize"/> and <see cref="PdfPanelContext.Render"/> are called.
    /// </summary>
    public event EventHandler<PdfPanelAnnotationsLoadedEventArgs>? AnnotationsLoaded;

    /// <summary>
    /// Annotation under the pointer, or <see langword="null"/> if there is none.
    /// </summary>
    public PdfAnnotationPopup? ActiveAnnotation { get; private set; }

    /// <summary>
    /// Annotation clicked during the last <see cref="PdfPanelContext.Synchronize"/>, or <see langword="null"/> if none was clicked.
    /// </summary>
    public PdfAnnotationPopup? ClickedAnnotation { get; private set; }

    /// <summary>
    /// Interaction state of <see cref="ActiveAnnotation"/>.
    /// </summary>
    public PdfPanelPointerState ActiveAnnotationState { get; private set; }

    /// <summary>
    /// Clears <see cref="ClickedAnnotation"/>.
    /// </summary>
    internal void ClearClicked() => ClickedAnnotation = null;

    /// <summary>
    /// Returns the states the static annotations of <paramref name="page"/> are drawn in, the dynamic ones hidden, or
    /// <see langword="null"/> while they are not loaded.
    /// </summary>
    internal static PdfAnnotationStates? CreateStaticStates(in PdfPanelFramePage page)
    {
        IReadOnlyList<PdfPanelAnnotation>? pageAnnotations = page.Page.CacheEntry.Annotations;

        if (pageAnnotations == null)
        {
            return null;
        }

        return pageAnnotations.CreateStaticStates(page.Frame.Scale, page.Frame.ReferenceScale, page.Rotation);
    }

    /// <summary>
    /// Returns the states the dynamic annotations of <paramref name="page"/> are drawn in at the given rotation, scale
    /// and scale of a zoom of 100%, with the active annotation in its pointer state and the static ones hidden, or
    /// <see langword="null"/> while they are not loaded or when the page has no dynamic annotation.
    /// </summary>
    internal PdfAnnotationStates? CreateDynamicStates(PdfPanelPage page, int rotation, float scale, float referenceScale)
    {
        IReadOnlyList<PdfPanelAnnotation>? pageAnnotations = page.CacheEntry.Annotations;

        if (pageAnnotations == null || !pageAnnotations.HasDynamicAnnotation())
        {
            return null;
        }

        return pageAnnotations.CreateDynamicStates(ActiveAnnotation?.PageAnnotation, _isOverActiveContent, ActiveAnnotationState, scale, referenceScale, rotation);
    }

    /// <summary>
    /// Records again the bubbles of every page of the panel's frame whose scale, rotation or active annotation changed,
    /// and removes the bubbles of the pages no longer in it.
    /// </summary>
    internal void Update()
    {
        PdfPanelFrame? frame = _context.Frame;

        if (frame == null)
        {
            return;
        }

        HashSet<int> requestedPageNumbers = [];

        foreach (PdfPanelFramePage page in frame.Pages)
        {
            int visiblePageNumber = page.Page.PageNumber;
            requestedPageNumbers.Add(visiblePageNumber);

            PdfAnnotationPopup? activeAnnotation = GetActiveAnnotation(visiblePageNumber);
            var activeAnnotationState = PdfPanelPointerState.None;

            if (activeAnnotation != null)
            {
                activeAnnotationState = ActiveAnnotationState;
            }

            BubblesKey key = new(
                frame.Scale,
                frame.ReferenceScale,
                page.Rotation,
                page.Page.CacheEntry.Annotations,
                activeAnnotation,
                activeAnnotationState,
                activeAnnotation != null && _isOverActiveContent);

            if (_drawnBubbles.TryGetValue(visiblePageNumber, out BubblesKey drawnKey) && drawnKey.Equals(key))
            {
                continue;
            }

            _graphics.SetRecording(visiblePageNumber, PdfPanelGraphicsLayer.Bubbles, CreateBubblesRecording(page));
            _drawnBubbles[visiblePageNumber] = key;
        }

        List<int> removedPageNumbers = [];

        foreach (int pageNumber in _drawnBubbles.Keys)
        {
            if (!requestedPageNumbers.Contains(pageNumber))
            {
                removedPageNumbers.Add(pageNumber);
            }
        }

        foreach (int pageNumber in removedPageNumbers)
        {
            _graphics.SetRecording(pageNumber, PdfPanelGraphicsLayer.Bubbles, null);
            _drawnBubbles.Remove(pageNumber);
        }
    }

    /// <summary>
    /// Returns the active annotation when it lies on the given page, otherwise <see langword="null"/>.
    /// </summary>
    private PdfAnnotationPopup? GetActiveAnnotation(int pageNumber)
    {
        if (ActiveAnnotation?.PageAnnotation.Page.PageNumber == pageNumber)
        {
            return ActiveAnnotation;
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Records the bubbles of the visible annotations of <paramref name="page"/> that display one, screen-fixed at its
    /// scale and rotation; <see langword="null"/> when the page has none or its annotations are not loaded.
    /// </summary>
    private PdfCommandRecorder? CreateBubblesRecording(in PdfPanelFramePage page)
    {
        IReadOnlyList<PdfPanelAnnotation>? pageAnnotations = page.Page.CacheEntry.Annotations;

        if (pageAnnotations == null)
        {
            return null;
        }

        IPdfPage pdfPage = page.Page.PdfPage;
        float scale = page.Frame.Scale;
        float referenceScale = page.Frame.ReferenceScale;
        PdfCommandRecorder? recorder = null;

        foreach (PdfPanelAnnotation panelAnnotation in pageAnnotations)
        {
            PdfAnnotation annotation = panelAnnotation.PageAnnotation.Content;
            bool isActive = panelAnnotation.PageAnnotation == ActiveAnnotation?.PageAnnotation;

            if (!annotation.ShouldDisplayBubble() || !annotation.IsVisible(isActive && _isOverActiveContent))
            {
                continue;
            }

            if (recorder == null)
            {
                recorder = new PdfCommandRecorder();
                recorder.Process(new ConcatMatrixCommand(page.Page.PdfToPageMatrix));
            }

            var visualState = PdfAnnotationVisualStateKind.Normal;

            if (isActive)
            {
                visualState = PdfAnnotationExtensions.GetVisualState(ActiveAnnotationState);
            }

            PdfPoint anchor = annotation.ContentStart;

            recorder.Process(SaveStateCommand.Instance);
            recorder.Process(new ConcatMatrixCommand(annotation.GetDisplayMatrix(scale, referenceScale, page.Rotation)));
            recorder.Process(new ConcatMatrixCommand(annotation.GetBubbleMatrix(anchor, scale, referenceScale, page.Rotation, pdfPage.CropBox)));
            PdfAnnotationExtensions.RenderBubble(recorder, anchor, visualState);
            recorder.Process(RestoreStateCommand.Instance);
        }

        return recorder;
    }

    private void OnPointerMoved(object? sender, PdfPanelPointerEventArgs args) => UpdateActiveAnnotation(args);

    private void OnPointerPressed(object? sender, PdfPanelPointerEventArgs args) => UpdateActiveAnnotation(args);

    private void OnPointerReleased(object? sender, PdfPanelPointerEventArgs args) => UpdateActiveAnnotation(args);

    private void OnPointerClicked(object? sender, PdfPanelPointerEventArgs args)
    {
        if (args.IsHandled)
        {
            return;
        }

        PdfAnnotationPopup? annotation = HitTest(args.Position);

        if (annotation == null || !annotation.PageAnnotation.Content.IsVisible(isActive: true))
        {
            return;
        }

        args.IsHandled = true;
        ClickedAnnotation = annotation;
    }

    private void OnDragStarted(object? sender, PdfPanelDragEventArgs args) => Clear();

    private void OnPointerExited(object? sender, EventArgs args) => Clear();

    private void OnDoubleTapped(object? sender, PdfPanelTouchEventArgs args)
    {
        if (HitTest(args.Position) != null)
        {
            args.IsHandled = true;
        }
    }

    private void OnAnnotationsLoaded(object? sender, PdfPanelAnnotationsLoadedEventArgs args) => AnnotationsLoaded?.Invoke(this, args);

    private void UpdateActiveAnnotation(PdfPanelPointerEventArgs args)
    {
        if (args.IsHandled)
        {
            Clear();
            return;
        }

        PdfAnnotationPopup? annotation = HitTest(args.Position);

        ActiveAnnotation = annotation;
        ActiveAnnotationState = GetPointerState(annotation);
        _isOverActiveContent = false;

        if (annotation == null)
        {
            return;
        }

        _isOverActiveContent = IsOverContent(annotation, args);
        args.IsHandled = true;
        args.Cursor = annotation.PageAnnotation.Content.GetCursor();
    }

    private PdfPanelPointerState GetPointerState(PdfAnnotationPopup? annotation)
    {
        if (annotation == null)
        {
            return PdfPanelPointerState.None;
        }

        return (_input.ButtonState == PdfPanelButtonState.Pressed)
            ? PdfPanelPointerState.Pressed
            : PdfPanelPointerState.Hovered;
    }

    private PdfAnnotationPopup? HitTest(in PdfPanelPointerPosition position)
    {
        PdfPanelPagePoint? pagePoint = position.PagePoint;

        if (pagePoint == null)
        {
            return null;
        }

        return _panelDocument.GetAnnotationPopupAt(pagePoint.Value.PageNumber, pagePoint.Value.Position, _context.Scale, _context.ReferenceScale);
    }

    /// <summary>
    /// Returns whether the pointer of <paramref name="args"/> is over <paramref name="annotation"/> itself rather than its
    /// bubble.
    /// </summary>
    private bool IsOverContent(PdfAnnotationPopup annotation, PdfPanelPointerEventArgs args)
    {
        PdfPanelPagePoint? pagePoint = args.Position.PagePoint;

        if (pagePoint == null)
        {
            return false;
        }

        PdfPoint pdfPoint = _panelDocument.Pages[pagePoint.Value.PageNumber - 1].PdfToPageMatrix.Invert().MapPoint(pagePoint.Value.Position);

        return annotation.IsOverContent(pdfPoint, _context.Scale, _context.ReferenceScale);
    }

    private void Clear()
    {
        ActiveAnnotation = null;
        ActiveAnnotationState = PdfPanelPointerState.None;
        _isOverActiveContent = false;
    }

    /// <summary>
    /// Unsubscribes from the input.
    /// </summary>
    internal void Dispose()
    {
        _input.PointerMoved -= OnPointerMoved;
        _input.PointerPressed -= OnPointerPressed;
        _input.PointerReleased -= OnPointerReleased;
        _input.PointerClicked -= OnPointerClicked;
        _input.PointerExited -= OnPointerExited;
        _input.DragStarted -= OnDragStarted;
        _context.Touch.DoubleTapped -= OnDoubleTapped;
        _panelDocument.AnnotationsLoaded -= OnAnnotationsLoaded;
    }

    /// <summary>
    /// What the bubbles of a page were recorded for: the scale, the scale of a zoom of 100%, the page rotation, the
    /// page's loaded annotations and the active annotation on the page with its pointer state and whether the pointer is
    /// over its content.
    /// </summary>
    private readonly struct BubblesKey : IEquatable<BubblesKey>
    {
        private readonly float _scale;
        private readonly float _referenceScale;
        private readonly int _rotation;
        private readonly IReadOnlyList<PdfPanelAnnotation>? _annotations;
        private readonly PdfAnnotationPopup? _activeAnnotation;
        private readonly PdfPanelPointerState _activeAnnotationState;
        private readonly bool _isOverActiveContent;

        public BubblesKey(
            float scale,
            float referenceScale,
            int rotation,
            IReadOnlyList<PdfPanelAnnotation>? annotations,
            PdfAnnotationPopup? activeAnnotation,
            PdfPanelPointerState activeAnnotationState,
            bool isOverActiveContent)
        {
            _scale = scale;
            _referenceScale = referenceScale;
            _rotation = rotation;
            _annotations = annotations;
            _activeAnnotation = activeAnnotation;
            _activeAnnotationState = activeAnnotationState;
            _isOverActiveContent = isOverActiveContent;
        }

        public bool Equals(BubblesKey other)
        {
            return _scale == other._scale
                && _referenceScale == other._referenceScale
                && _rotation == other._rotation
                && ReferenceEquals(_annotations, other._annotations)
                && ReferenceEquals(_activeAnnotation, other._activeAnnotation)
                && _activeAnnotationState == other._activeAnnotationState
                && _isOverActiveContent == other._isOverActiveContent;
        }

        public override bool Equals(object? obj) => obj is BubblesKey other && Equals(other);

        public override int GetHashCode()
            => HashCode.Combine(_scale, _referenceScale, _rotation, _annotations, _activeAnnotation, _activeAnnotationState, _isOverActiveContent);
    }
}
