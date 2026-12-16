using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using System;

namespace PdfPixel.Commands;

/// <summary>
/// Draws recorded commands through a group, inside a save and restore.
/// </summary>
public sealed class DrawGroupCommand : PdfCommand, IPaintCommand, IPdfGroupContent
{
    private static readonly PdfPaint DefaultPaint = new(PdfPaintStyle.Fill);

    /// <summary>
    /// Initializes the command drawing <paramref name="recording"/> through <paramref name="group"/> with
    /// <paramref name="paint"/>.
    /// </summary>
    /// <param name="recording">The recorded commands.</param>
    /// <param name="group">The group the commands are drawn through.</param>
    /// <param name="paint">
    /// The paint the group is drawn with: a transparency group composites with its alpha, blend mode and color
    /// conversion; uncolored commands paint in its color.
    /// </param>
    /// <param name="backdropPaint">The paint the backdrop is filled with before the group, or <see langword="null"/>.</param>
    public DrawGroupCommand(PdfCommandRecorder recording, PdfGroup group, PdfPaint paint, PdfPaint? backdropPaint)
    {
        Recording = recording ?? throw new ArgumentNullException(nameof(recording));
        Group = group ?? throw new ArgumentNullException(nameof(group));
        Paint = paint ?? throw new ArgumentNullException(nameof(paint));
        BackdropPaint = backdropPaint;
        Bounds = PaintBounds.GetGroupBounds(recording, group);
    }

    /// <summary>
    /// Initializes the command drawing <paramref name="recording"/> as it is, through <see cref="PdfGroup.Plain"/>.
    /// </summary>
    /// <param name="recording">The recorded commands.</param>
    public DrawGroupCommand(PdfCommandRecorder recording)
        : this(recording, PdfGroup.Plain, DefaultPaint, backdropPaint: null)
    {
    }

    /// <inheritdoc />
    public PdfCommandRecorder Recording { get; }

    /// <inheritdoc />
    public PdfGroup Group { get; }

    /// <inheritdoc />
    public PdfPaint Paint { get; }

    /// <summary>
    /// Gets the paint the backdrop is filled with, within the clip, before the group is composited over it, or
    /// <see langword="null"/> when the group is composited over the target as it is.
    /// </summary>
    public PdfPaint? BackdropPaint { get; }

    /// <inheritdoc />
    public PdfRectangle? Bounds { get; }

    /// <inheritdoc />
    public override PdfCommandKind Kind => PdfCommandKind.DrawGroup;

    /// <inheritdoc />
    public override string ToString() => $"{nameof(DrawGroupCommand)} {Group} {PdfCommandFormatting.FormatPaint(Paint)}";
}
