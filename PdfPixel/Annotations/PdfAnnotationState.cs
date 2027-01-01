using PdfPixel.Geometry;
using System;

namespace PdfPixel.Annotations;

/// <summary>
/// The state an annotation is drawn in: its visual state, the matrix it is drawn under, whether it is hidden and the
/// version of what it draws.
/// </summary>
public sealed class PdfAnnotationState : IEquatable<PdfAnnotationState>
{
    /// <summary>
    /// Initializes a state drawing the annotation in <paramref name="visualState"/> under <paramref name="matrix"/>.
    /// </summary>
    /// <param name="visualState">The visual state whose appearance is drawn.</param>
    /// <param name="matrix">The matrix the appearance is drawn under, in the space of the annotation's page.</param>
    /// <param name="isHidden">Whether the annotation is not drawn at all.</param>
    /// <param name="version">The version of what the annotation draws.</param>
    public PdfAnnotationState(PdfAnnotationVisualStateKind visualState, in PdfMatrix matrix, bool isHidden, int version)
    {
        VisualState = visualState;
        Matrix = matrix;
        IsHidden = isHidden;
        Version = version;
    }

    /// <summary>
    /// Gets the state an annotation is drawn in when none is given: normal, under the identity matrix, shown, in its
    /// first version.
    /// </summary>
    public static PdfAnnotationState Default { get; } = new(PdfAnnotationVisualStateKind.Normal, PdfMatrix.Identity, isHidden: false, version: 0);

    /// <summary>
    /// Gets the visual state whose appearance is drawn.
    /// </summary>
    public PdfAnnotationVisualStateKind VisualState { get; }

    /// <summary>
    /// Gets the matrix the appearance is drawn under, in the space of the annotation's page.
    /// </summary>
    public PdfMatrix Matrix { get; }

    /// <summary>
    /// Gets whether the annotation is not drawn at all.
    /// </summary>
    public bool IsHidden { get; }

    /// <summary>
    /// Gets the version of what the annotation draws, different after each change such as an edited field value.
    /// </summary>
    public int Version { get; }

    /// <inheritdoc/>
    public bool Equals(PdfAnnotationState? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return !ReferenceEquals(other, null)
            && VisualState == other.VisualState
            && Matrix == other.Matrix
            && IsHidden == other.IsHidden
            && Version == other.Version;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as PdfAnnotationState);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(VisualState, Matrix, IsHidden, Version);

    /// <summary>
    /// Determines whether two states draw an annotation the same way.
    /// </summary>
    public static bool operator ==(PdfAnnotationState? left, PdfAnnotationState? right)
    {
        if (ReferenceEquals(left, null))
        {
            return ReferenceEquals(right, null);
        }

        return left.Equals(right);
    }

    /// <summary>
    /// Determines whether two states draw an annotation differently.
    /// </summary>
    public static bool operator !=(PdfAnnotationState? left, PdfAnnotationState? right) => !(left == right);
}
