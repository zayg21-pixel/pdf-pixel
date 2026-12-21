using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Snap.Clipping;
using PdfPixel.Snap.Transparency;
using System;

namespace PdfPixel.Snap;

/// <summary>
/// The drawing state of a surface that a save keeps for its restore.
/// </summary>
internal sealed class SnapGraphicsState : IDisposable
{
    private bool _ownsClip;
    private bool _ownsSoftMask;

    /// <summary>
    /// Initializes the state of drawing into <paramref name="target"/> under the identity matrix, with no clip, tint or
    /// soft mask, in a root host whose device colors are interpreted in the color spaces
    /// <paramref name="deviceColorMapping"/> gives them, within <paramref name="visibleRegion"/>.
    /// </summary>
    public SnapGraphicsState(SnapLayer target, PdfDeviceColorMapping deviceColorMapping, PdfRectangle? visibleRegion)
        : this(target, new SnapHost(saveCount: 0, deviceColorMapping), visibleRegion)
    {
    }

    private SnapGraphicsState(SnapLayer target, SnapHost host, PdfRectangle? visibleRegion)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Host = host;
        VisibleRegion = visibleRegion;
    }

    public PdfMatrix DeviceMatrix { get; set; } = PdfMatrix.Identity;

    public SnapClip? Clip { get; private set; }

    public SnapLayer Target { get; set; }

    public SnapSoftMask? SoftMask { get; private set; }

    /// <summary>
    /// Gets or sets the part of the page visible in device space, or <see langword="null"/> for the full page.
    /// </summary>
    public PdfRectangle? VisibleRegion { get; set; }

    /// <summary>
    /// Gets or sets the content host drawn now, shared by the states of its content.
    /// </summary>
    public SnapHost Host { get; set; }

    /// <summary>
    /// Returns the state a local drawing into <paramref name="target"/> starts in, its content starting at
    /// <paramref name="saveCount"/> saves: under <paramref name="deviceMatrix"/> and <paramref name="visibleRegion"/>,
    /// with no clip, tint, group paint or soft mask, as a host of its own with the pattern base and device color mapping
    /// of this state's host, within Type 3 glyph content when that host is.
    /// </summary>
    public SnapGraphicsState CreateLocal(SnapLayer target, in PdfMatrix deviceMatrix, PdfRectangle? visibleRegion, int saveCount)
    {
        SnapHost host = new(saveCount, Host.DeviceColorMapping)
        {
            PatternBase = Host.PatternBase,
            IsType3GlyphContent = Host.IsType3GlyphContent
        };
        SnapGraphicsState state = new(target, host, visibleRegion) { DeviceMatrix = deviceMatrix };

        return state;
    }

    /// <summary>
    /// Sets <paramref name="clip"/>, owned by this state, disposing the clip this state owned.
    /// </summary>
    public void SetClip(SnapClip? clip)
    {
        DisposeOwnedClip();
        Clip = clip;
        _ownsClip = clip != null;
    }

    /// <summary>
    /// Sets <paramref name="softMask"/>, owned by this state, disposing the soft mask this state owned.
    /// </summary>
    public void SetSoftMask(SnapSoftMask? softMask)
    {
        DisposeOwnedSoftMask();
        SoftMask = softMask;
        _ownsSoftMask = softMask != null;
    }

    /// <summary>
    /// Creates the state that continues after a save, one save deeper, in the same host, sharing the clip and the soft
    /// mask without owning them.
    /// </summary>
    public SnapGraphicsState Clone()
    {
        SnapGraphicsState copy = new(Target, Host, VisibleRegion)
        {
            DeviceMatrix = DeviceMatrix,
            Clip = Clip,
            SoftMask = SoftMask
        };

        return copy;
    }

    private void DisposeOwnedClip()
    {
        if (_ownsClip && Clip != null)
        {
            Clip.Dispose();
        }

        _ownsClip = false;
    }

    private void DisposeOwnedSoftMask()
    {
        if (_ownsSoftMask && SoftMask != null)
        {
            SoftMask.Dispose();
        }

        _ownsSoftMask = false;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        DisposeOwnedClip();
        DisposeOwnedSoftMask();
    }
}
