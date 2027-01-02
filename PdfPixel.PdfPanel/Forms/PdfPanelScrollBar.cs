using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using System;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// The vertical scroll bar at the right edge of an edited form field, which the user can drag. It has the same size on
/// screen at every zoom.
/// </summary>
internal sealed class PdfPanelScrollBar
{
    private const float Thickness = 4f;
    private const float Distance = 2f;
    private const float MinimumLength = 12f;
    private const float MaximumBoxFraction = 1f / 4f;

    private static readonly PdfPaint Paint = new PdfPaint(PdfPaintStyle.Fill)
        .WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, new PdfColor([135f / 255f, 135f / 255f, 135f / 255f]));

    private readonly PdfPanelFieldSpace _space;
    private readonly PdfRectangle _box;
    private bool _isShown;
    private float _grabDistance;

    /// <summary>
    /// Initializes the scroll bar of <paramref name="box"/>, the area that scrolls, in <paramref name="space"/>.
    /// </summary>
    public PdfPanelScrollBar(PdfPanelFieldSpace space, in PdfRectangle box)
    {
        _space = space;
        _box = box;
    }

    /// <summary>
    /// Draws the scroll bar.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="position">The scroll position, from 0 at the start to 1 at the end.</param>
    /// <param name="visibleFraction">The part of the content that is visible.</param>
    public void Draw(IPdfCommandProcessor processor, float position, float visibleFraction)
    {
        _isShown = true;
        PdfRectangle thumb = GetThumb(position, visibleFraction);

        if (!thumb.HasArea)
        {
            return;
        }

        PdfPathBuilder builder = new();
        builder.AddRoundRect(thumb, thumb.Width / 2f, thumb.Width / 2f);
        processor.Process(new DrawPathCommand(builder.ToPath(), Paint));
    }

    /// <summary>
    /// Returns whether <paramref name="point"/> is over the scroll bar, along the whole height of the box. Never before it
    /// was drawn, as the user cannot aim at it.
    /// </summary>
    public bool Contains(in PdfPoint point) => _isShown && _box.Contains(point) && point.X >= _box.Right - GetDistance() - GetThickness();

    /// <summary>
    /// Takes hold of the thumb at <paramref name="point"/>, over the scroll bar. Next to the thumb, its middle is taken, which
    /// <see cref="GetPosition"/> then moves to the point.
    /// </summary>
    /// <param name="point">The point.</param>
    /// <param name="position">The scroll position, from 0 at the start to 1 at the end.</param>
    /// <param name="visibleFraction">The part of the content that is visible.</param>
    public void Grab(in PdfPoint point, float position, float visibleFraction)
    {
        PdfRectangle thumb = GetThumb(position, visibleFraction);
        bool isOverThumb = point.Y >= thumb.Top && point.Y <= thumb.Bottom;

        _grabDistance = isOverThumb ? thumb.Bottom - point.Y : thumb.Height / 2f;
    }

    /// <summary>
    /// Returns the scroll position, from 0 to 1, with the thumb dragged to <paramref name="point"/>.
    /// </summary>
    /// <param name="point">The point.</param>
    /// <param name="visibleFraction">The part of the content that is visible.</param>
    public float GetPosition(in PdfPoint point, float visibleFraction)
    {
        float trackLength = GetTrackLength();
        float movableLength = trackLength - GetThumbLength(trackLength, visibleFraction);

        if (movableLength <= 0f)
        {
            return 0f;
        }

        // The y axis points up, so the bottom of a rectangle is its upper edge.
        float start = _box.Bottom - GetDistance() - point.Y - _grabDistance;

        return Math.Max(0f, Math.Min(start / movableLength, 1f));
    }

    private PdfRectangle GetThumb(float position, float visibleFraction)
    {
        float distance = GetDistance();
        float trackLength = GetTrackLength();
        float length = GetThumbLength(trackLength, visibleFraction);
        float start = _box.Bottom - distance - (position * (trackLength - length));

        return new PdfRectangle(_box.Right - distance - GetThickness(), start - length, _box.Right - distance, start);
    }

    private float GetThumbLength(float trackLength, float visibleFraction)
        => Math.Min(Math.Max(trackLength * visibleFraction, MinimumLength * _space.Unit), trackLength);

    private float GetTrackLength() => Math.Max(_box.Height - (GetDistance() * 2f), 0f);

    private float GetThickness() => Math.Min(Thickness * _space.Unit, _box.Width * MaximumBoxFraction);

    private float GetDistance() => Math.Min(Distance * _space.Unit, GetThickness());
}
