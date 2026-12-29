using PdfPixel.Color.ColorSpace;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;

namespace PdfPixel.Snap.Color;

/// <summary>
/// The spot colorants a layer keeps after its process components (ISO 32000-2 11.7.3): those of a page, which can be
/// mixed into process components, or those of a surface, known by name only and never mixed.
/// </summary>
internal sealed class SnapSpotColorants : IEquatable<SnapSpotColorants>
{
    public const int MaximumCount = 60;

    private readonly PdfString[] _names;
    private readonly PdfNamedColorant[] _colorants;

    private SnapSpotColorants(PdfString[] names, PdfNamedColorant[] colorants)
    {
        _names = names;
        _colorants = colorants;
    }

    public static SnapSpotColorants Empty { get; } = new([], []);

    public int Count => _names.Length;

    public IReadOnlyList<PdfString> Names => _names;

    /// <summary>
    /// Gets the colorant of a page at <paramref name="index"/>.
    /// </summary>
    public PdfNamedColorant this[int index] => _colorants[index];

    /// <summary>
    /// Returns the spot colorants of a surface, known by <paramref name="names"/> only.
    /// </summary>
    public static SnapSpotColorants FromNames(IReadOnlyList<PdfString> names)
    {
        if (names.Count == 0)
        {
            return Empty;
        }
        else
        {
            return new SnapSpotColorants([.. names], []);
        }
    }

    /// <summary>
    /// Returns the spot colorants of <paramref name="colorants"/> a layer keeps: those a color space adds are kept only
    /// when all of them fit within <see cref="MaximumCount"/>.
    /// </summary>
    public static SnapSpotColorants FromColorants(IReadOnlyList<PdfNamedColorant> colorants)
    {
        List<PdfString> keptNames = [];
        List<PdfNamedColorant> keptColorants = [];
        List<PdfNamedColorant> spaceColorants = [];

        for (int index = 0; index < colorants.Count; index++)
        {
            PdfNamedColorant colorant = colorants[index];
            spaceColorants.Add(colorant);

            if (index == colorants.Count - 1 || !ReferenceEquals(colorants[index + 1].ColorSpace, colorant.ColorSpace))
            {
                if (keptColorants.Count + spaceColorants.Count <= MaximumCount)
                {
                    keptColorants.AddRange(spaceColorants);
                }

                spaceColorants.Clear();
            }
        }

        foreach (PdfNamedColorant colorant in keptColorants)
        {
            keptNames.Add(colorant.Name ?? PdfString.Empty);
        }

        if (keptColorants.Count == 0)
        {
            return Empty;
        }
        else
        {
            return new SnapSpotColorants([.. keptNames], [.. keptColorants]);
        }
    }

    /// <inheritdoc />
    public bool Equals(SnapSpotColorants? other)
    {
        bool equal = other != null
            && other._names.Length == _names.Length
            && other._colorants.Length == _colorants.Length;

        for (int index = 0; index < _names.Length && equal && other != null; index++)
        {
            equal = _names[index] == other._names[index];
        }

        for (int index = 0; index < _colorants.Length && equal && other != null; index++)
        {
            equal = ReferenceEquals(_colorants[index], other._colorants[index]);
        }

        return equal;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as SnapSpotColorants);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = default;

        foreach (PdfString name in _names)
        {
            hash.Add(name);
        }

        return hash.ToHashCode();
    }
}
