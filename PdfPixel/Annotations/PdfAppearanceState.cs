using PdfPixel.Objects;
using System;

namespace PdfPixel.Annotations;

/// <summary>
/// Appearance state of an annotation (AS), the name of one of the streams in its appearance dictionary.
/// </summary>
public readonly struct PdfAppearanceState : IEquatable<PdfAppearanceState>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfAppearanceState"/> struct.
    /// </summary>
    /// <param name="name">Name of the state.</param>
    public PdfAppearanceState(in PdfString name) => Name = name;

    /// <summary>
    /// Gets the off state of check boxes and radio buttons.
    /// </summary>
    public static PdfAppearanceState Off { get; } = new((PdfString)"Off"u8);

    /// <summary>
    /// Gets the name of the state.
    /// </summary>
    public PdfString Name { get; }

    /// <summary>
    /// Gets whether this is the <see cref="Off"/> state.
    /// </summary>
    public bool IsOff => Name == Off.Name;

    /// <summary>
    /// The state named <paramref name="name"/>, or <see langword="null"/> when it is absent.
    /// </summary>
    internal static PdfAppearanceState? FromName(PdfString? name)
    {
        if (name == null)
        {
            return null;
        }

        return new PdfAppearanceState(name.Value);
    }

    /// <inheritdoc />
    public override string ToString() => Name.ToString();

    /// <inheritdoc />
    public override int GetHashCode() => Name.GetHashCode();

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is PdfAppearanceState other && Equals(other);

    /// <inheritdoc />
    public bool Equals(PdfAppearanceState other) => Name == other.Name;

    /// <inheritdoc />
    public static bool operator ==(in PdfAppearanceState left, in PdfAppearanceState right) => left.Equals(right);

    /// <inheritdoc />
    public static bool operator !=(in PdfAppearanceState left, in PdfAppearanceState right) => !left.Equals(right);
}
