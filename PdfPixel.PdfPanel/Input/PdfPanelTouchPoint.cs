using PdfPixel.Geometry;
using System;

namespace PdfPixel.PdfPanel.Input;

/// <summary>
/// A finger touching the panel.
/// </summary>
public readonly struct PdfPanelTouchPoint : IEquatable<PdfPanelTouchPoint>
{
    /// <summary>
    /// Initializes a new <see cref="PdfPanelTouchPoint"/> from the identifier of the finger and its position.
    /// </summary>
    public PdfPanelTouchPoint(long id, in PdfPoint position)
    {
        Id = id;
        Position = position;
    }

    /// <summary>
    /// Identifier the finger keeps from touching the panel until it is lifted.
    /// </summary>
    public long Id { get; }

    /// <summary>
    /// Position in panel coordinates.
    /// </summary>
    public PdfPoint Position { get; }

    /// <inheritdoc/>
    public bool Equals(PdfPanelTouchPoint other) => Id == other.Id && Position == other.Position;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PdfPanelTouchPoint other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Id, Position);

    /// <summary>
    /// Determines whether two touch points have the same identifier and position.
    /// </summary>
    public static bool operator ==(in PdfPanelTouchPoint left, in PdfPanelTouchPoint right) => left.Equals(right);

    /// <summary>
    /// Determines whether two touch points have a different identifier or position.
    /// </summary>
    public static bool operator !=(in PdfPanelTouchPoint left, in PdfPanelTouchPoint right) => !left.Equals(right);
}
