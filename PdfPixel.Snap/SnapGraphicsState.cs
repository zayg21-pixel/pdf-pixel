using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Snap.Clipping;
using PdfPixel.Snap.Transparency;
using System;
using System.Collections.Generic;

namespace PdfPixel.Snap;

/// <summary>
/// The drawing state of a surface that a save keeps for its restore.
/// </summary>
internal sealed class SnapGraphicsState : IDisposable
{
    private bool _ownsClip;
    private bool _ownsSoftMask;

    public SnapGraphicsState(
        SnapLayer target,
        PdfDeviceColorMapping deviceColorMapping,
        PdfDeviceColorMapping contentColorMapping,
        bool separatesColorants,
        PdfRectangle? visibleRegion)
        : this(target, new SnapHost(saveCount: 0, PdfDeviceColorMapping.None, deviceColorMapping), contentColorMapping, separatesColorants, visibleRegion)
    {
    }

    private SnapGraphicsState(
        SnapLayer target,
        SnapHost host,
        PdfDeviceColorMapping contentColorMapping,
        bool separatesColorants,
        PdfRectangle? visibleRegion)
    {
        Target = target;
        Host = host;
        ContentColorMapping = contentColorMapping;
        SeparatesColorants = separatesColorants;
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
    /// Gets or sets what the device colors a host's default color spaces leave mean: the CIE-based color space of the
    /// nearest group with as many colorants (ISO 32000-2 11.7.2), then the output intent, then the device mapping of the
    /// surface.
    /// </summary>
    public PdfDeviceColorMapping ContentColorMapping { get; set; }

    /// <summary>
    /// Gets or sets whether colorants are separated: the page keeps its spot colorants, and overprint is applied.
    /// </summary>
    public bool SeparatesColorants { get; set; }

    /// <summary>
    /// Gets or sets the names of the colorants shown of a page mixed into the target, or <see langword="null"/> for all.
    /// </summary>
    public IReadOnlyList<PdfString>? VisibleColorants { get; set; }

    /// <summary>
    /// Returns the state a local drawing into <paramref name="target"/> starts in, its content starting at
    /// <paramref name="saveCount"/> saves: under <paramref name="deviceMatrix"/> and <paramref name="visibleRegion"/>,
    /// with no clip, tint, group paint or soft mask, as a host of its own with the pattern base and default color spaces
    /// of this state's host, its other device colors interpreted in <paramref name="contentColorMapping"/>, within Type 3
    /// glyph content when that host is.
    /// </summary>
    public SnapGraphicsState CreateLocal(
        SnapLayer target,
        in PdfMatrix deviceMatrix,
        PdfDeviceColorMapping contentColorMapping,
        PdfRectangle? visibleRegion,
        int saveCount)
    {
        SnapHost host = new(saveCount, Host.DefaultColorSpaces, PdfDeviceColorMapping.Resolve(Host.DefaultColorSpaces, contentColorMapping))
        {
            PatternBase = Host.PatternBase,
            IsType3GlyphContent = Host.IsType3GlyphContent
        };
        SnapGraphicsState state = new(target, host, contentColorMapping, SeparatesColorants, visibleRegion) { DeviceMatrix = deviceMatrix };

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
        SnapGraphicsState copy = new(Target, Host, ContentColorMapping, SeparatesColorants, VisibleRegion)
        {
            DeviceMatrix = DeviceMatrix,
            Clip = Clip,
            SoftMask = SoftMask,
            VisibleColorants = VisibleColorants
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
