using Microsoft.Maui.Controls;
using Microsoft.Maui.Devices;
using PdfPixel.Geometry;
using PdfPixel.Navigation;
using PdfPixel.PdfPanel.Actions;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Layout;
using PdfPixel.PdfPanel.Maui.Drawing;
using PdfPixel.PdfPanel.Mvvm;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Scrolling;
using System;
using System.Diagnostics.CodeAnalysis;

namespace PdfPixel.PdfPanel.Maui;

/// <summary>
/// Represents a view that displays a PDF document.
/// </summary>
[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable")]
public partial class MauiPdfPanel : GraphicsView
{
    private readonly MauiRasterTargetFactory _targetFactory;
    private readonly MauiPanelPages _pages;

    private PdfPanelContext? _context;
    private bool _isRedrawPending;
    private bool _updatingScale;
    private bool _updatingPages;
    private PdfDestination? _pendingDestination;

    /// <summary>
    /// Initializes a new <see cref="MauiPdfPanel"/>.
    /// </summary>
    public MauiPdfPanel()
    {
        _targetFactory = new MauiRasterTargetFactory(Invalidate);
        _pages = new MauiPanelPages(_targetFactory);
        _pages.Drawn += OnPagesDrawn;
        Drawable = _pages;
        PageLayout = new PdfPanelVerticalLayout();
        Configuration = new PdfPanelConfiguration();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        StartInteraction += OnTouchStarted;
        DragInteraction += OnTouchMoved;
        EndInteraction += OnTouchEnded;
        CancelInteraction += OnTouchCancelled;
    }

    /// <summary>
    /// Raised after the panel's update for an action the panel does not perform.
    /// </summary>
    public event EventHandler<PdfPanelActionEventArgs>? ActionRequested;

    /// <summary>
    /// Size of the panel surface in device pixels.
    /// </summary>
    internal PdfSize PanelSize { get; private set; }

    /// <summary>
    /// Scale from host coordinates to device pixels.
    /// </summary>
    internal float HostScale { get; private set; } = 1;

    /// <summary>
    /// Scale at which the pages are displayed at a zoom of 100% on the current display.
    /// </summary>
    private float ReferenceScale => PdfPanelContext.DefaultReferenceScale * HostScale;

    /// <summary>
    /// Scrolls to the page with the specified 1-based number.
    /// </summary>
    /// <param name="pageNumber">The 1-based page number.</param>
    public void ScrollToPage(int pageNumber)
    {
        _scroller?.Stop();
        _context?.ScrollToPage(pageNumber);
        RequestRedraw();
    }

    /// <summary>
    /// Increases the zoom level by <see cref="PdfPanelConfiguration.ZoomStep"/>.
    /// </summary>
    public void ZoomIn()
    {
        _context?.ZoomIn();
        RequestRedraw();
    }

    /// <summary>
    /// Decreases the zoom level by <see cref="PdfPanelConfiguration.ZoomStep"/>.
    /// </summary>
    public void ZoomOut()
    {
        _context?.ZoomOut();
        RequestRedraw();
    }

    /// <inheritdoc />
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);

        HostScale = (float)DeviceDisplay.Current.MainDisplayInfo.Density;
        PanelSize = new PdfSize((float)Math.Round(width * HostScale), (float)Math.Round(height * HostScale));

        RequestRedraw();
    }

    private void OnLoaded(object? sender, EventArgs e) => RequestRedraw();

    private void OnUnloaded(object? sender, EventArgs e) => DisposeContext();

    private void ResetContent()
    {
        ZoomScale = 1;
        CurrentPage = 1;

        DisposeContext();
    }

    /// <summary>
    /// Schedules one update and render of the panel on the dispatcher, merging the requests made until it runs.
    /// </summary>
    private void RequestRedraw()
    {
        if (_isRedrawPending || !IsLoaded)
        {
            return;
        }

        _isRedrawPending = true;
        Dispatcher.Dispatch(Redraw);
    }

    /// <summary>
    /// Updates and renders the panel, then has the view draw it.
    /// </summary>
    private void Redraw()
    {
        _isRedrawPending = false;

        if (CanRedraw())
        {
            TimeSpan time = _clock.Elapsed;
            _scroller?.Advance(in time);
            Update();
            _context?.Render();
        }

        _pages.Update(_context, HostScale, Configuration ?? PdfPanelConfiguration.Default);
        Invalidate();
    }

    private void Update()
    {
        SynchronizeContext();

        _updatingPages = true;
        int newPage = GetCurrentPage();

        if (newPage != CurrentPage)
        {
            CurrentPage = newPage;
        }

        _updatingPages = false;
    }

    private int GetCurrentPage()
    {
        if (_context != null)
        {
            return _context.GetCurrentPage();
        }

        return 0;
    }

    private void EnsureContext()
    {
        if (_context != null && _context.Document == Document)
        {
            return;
        }

        if (Document == null)
        {
            return;
        }

        DisposeContext();

        _context = new PdfPanelContext(Document, _targetFactory);
        _scroller = new PdfPanelScroller(_context);
        _context.ReferenceScale = ReferenceScale;
        _context.Scale = (float)ZoomScale * _context.ReferenceScale;
        _context.AutoScaleMode = AutoScaleMode;
        _context.TileRequests.TileChannelOrder = PdfPanelTileChannelOrder.Rgba;
        _context.Actions.ActionRequested += OnActionRequested;
        _context.Tiles.TilesChanged += OnTilesChanged;
        _context.Annotations.AnnotationsLoaded += OnAnnotationsLoaded;

        if (_pendingDestination != null)
        {
            _context.Actions.ScrollToDestination(_pendingDestination);
            _pendingDestination = null;
        }
    }

    private void DisposeContext()
    {
        if (_context == null)
        {
            return;
        }

        _context.Actions.ActionRequested -= OnActionRequested;
        _context.Tiles.TilesChanged -= OnTilesChanged;
        _context.Annotations.AnnotationsLoaded -= OnAnnotationsLoaded;
        _pages.Clear();
        _context.Dispose();
        _context = null;
        _scroller = null;
        Invalidate();
    }

    private void OnConfigurationChanged(object? sender, EventArgs e) => RequestRedraw();

    private void OnTilesChanged(object? sender, PdfPanelTilesChangedEventArgs e) => Invalidate();

    /// <summary>
    /// Renders the panel again, which draws the bubbles of the page whose annotations were loaded.
    /// </summary>
    private void OnAnnotationsLoaded(object? sender, PdfPanelAnnotationsLoadedEventArgs e) => RequestRedraw();

    /// <summary>
    /// Scrolls to <paramref name="destination"/> through the context of the current pages, or once that context is created.
    /// </summary>
    private void ScrollToDestination(PdfDestination destination)
    {
        if (_context == null || _context.Document != Document)
        {
            _pendingDestination = destination;
            RequestRedraw();
            return;
        }

        _scroller?.Stop();
        _context.Actions.ScrollToDestination(destination);
        RequestRedraw();
    }

    private void SynchronizeContext()
    {
        EnsureContext();

        if (_context == null)
        {
            return;
        }

        _context.PanelWidth = PanelSize.Width;
        _context.PanelHeight = PanelSize.Height;
        _context.ReferenceScale = ReferenceScale;
        _context.Layout = PageLayout;
        (Configuration ?? PdfPanelConfiguration.Default).ApplyConfiguration(_context);
        _context.Graphics.OnPageRendering = PanelInterface?.OnPageRendering;
        _context.OnPanelRendered = PanelInterface?.OnPanelRendered;

        _context.Synchronize();

        _updatingScale = true;
        ZoomScale = _context.Scale / _context.ReferenceScale;
        AutoScaleMode = _context.AutoScaleMode;
        _updatingScale = false;
    }

    private bool CanRedraw()
    {
        return Document != null
            && PanelSize.Width > 1
            && PanelSize.Height > 1
            && IsLoaded
            && IsVisible;
    }

    private void HandleInterfaceRequest(object? sender, PdfPanelInterfaceActionEventArgs e)
    {
        switch (e.Action)
        {
            case PdfPanelInterfaceAction.ZoomIn:
                {
                    ZoomIn();
                    break;
                }
            case PdfPanelInterfaceAction.ZoomOut:
                {
                    ZoomOut();
                    break;
                }
            case PdfPanelInterfaceAction.RequestRedraw:
            case PdfPanelInterfaceAction.RequestPresent:
                {
                    RequestRedraw();
                    break;
                }
            case PdfPanelInterfaceAction.ScrollToDestination when e.Destination != null:
                {
                    ScrollToDestination(e.Destination);
                    break;
                }
        }
    }

    private void OnActionRequested(object? sender, PdfPanelActionEventArgs e)
        => Dispatcher.Dispatch(() => ActionRequested?.Invoke(this, e));
}
