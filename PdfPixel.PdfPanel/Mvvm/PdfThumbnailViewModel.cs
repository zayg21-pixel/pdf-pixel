using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Thumbnails;
using System;
using System.ComponentModel;

namespace PdfPixel.PdfPanel.Mvvm;

/// <summary>
/// Bindable thumbnail of a page, requested while it is visible and drawn on a target of the view model's factory.
/// </summary>
public sealed class PdfThumbnailViewModel : INotifyPropertyChanged
{
    private readonly PdfPanelThumbnails _thumbnails;
    private readonly IPdfPanelRasterTargetFactory _targetFactory;
    private PdfPanelThumbnailRequest? _request;
    private int _reportedRotation;

    internal PdfThumbnailViewModel(PdfPanelThumbnails thumbnails, IPdfPanelRasterTargetFactory targetFactory, PdfPanelPage page)
    {
        _thumbnails = thumbnails;
        _targetFactory = targetFactory;
        Page = page;
        _reportedRotation = page.Rotation;
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// 1-based number of the page.
    /// </summary>
    public int PageNumber => Page.PageNumber;

    /// <summary>
    /// Page the thumbnail shows.
    /// </summary>
    public PdfPanelPage Page { get; }

    /// <summary>
    /// Clockwise rotation of the page in degrees.
    /// </summary>
    public int Rotation => Page.Rotation;

    /// <summary>
    /// Size of the thumbnail in pixels, or <see langword="null"/> when the page has none.
    /// </summary>
    public PdfSize? Size => _thumbnails.GetSize(PageNumber);

    /// <summary>
    /// Host's target the thumbnail was drawn on, at its top-left corner, or <see langword="null"/> when it is not
    /// visible or not ready.
    /// </summary>
    public IPdfPanelRasterTarget? Target => _request?.Target;

    /// <summary>
    /// Whether the thumbnail is shown by the view: the thumbnail is requested while it is, and its target returned
    /// when it no longer is.
    /// </summary>
    public bool IsVisible
    {
        get => _request != null;

        set
        {
            if (IsVisible == value)
            {
                return;
            }

            if (value)
            {
                _request = _thumbnails.Request(PageNumber, _targetFactory);
                _request.Ready += OnRequestReady;
            }
            else if (_request != null)
            {
                _request.Ready -= OnRequestReady;
                _request.Dispose();
                _request = null;
            }

            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsVisible)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Target)));
        }
    }

    /// <summary>
    /// Reports <see cref="Size"/> and <see cref="Target"/> of the thumbnail drawn.
    /// </summary>
    private void OnRequestReady(object? sender, EventArgs args)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Size)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Target)));
    }

    /// <summary>
    /// Reports <see cref="Rotation"/> when it changed since it was last reported.
    /// </summary>
    internal void Synchronize()
    {
        if (Rotation == _reportedRotation)
        {
            return;
        }

        _reportedRotation = Rotation;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Rotation)));
    }
}
