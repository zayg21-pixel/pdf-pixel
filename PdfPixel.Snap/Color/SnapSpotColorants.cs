using PdfPixel.Color.ColorSpace;
using System;
using System.Collections.Generic;

namespace PdfPixel.Snap.Color;

/// <summary>
/// The spot colorants a layer keeps after its process components (ISO 32000-2 11.7.3).
/// </summary>
internal sealed class SnapSpotColorants : IEquatable<SnapSpotColorants>
{
    public const int MaximumCount = 60;

    private readonly PdfNamedColorant[] _colorants;

    private SnapSpotColorants(PdfNamedColorant[] colorants) => _colorants = colorants;

    public static SnapSpotColorants Empty { get; } = new([]);

    public int Count => _colorants.Length;

    public IReadOnlyList<PdfNamedColorant> Colorants => _colorants;

    public PdfNamedColorant this[int index] => _colorants[index];

    /// <summary>
    /// Returns the spot colorants of <paramref name="colorants"/> a layer keeps: those a color space adds are kept only
    /// when all of them fit within <see cref="MaximumCount"/>.
    /// </summary>
    public static SnapSpotColorants FromColorants(IReadOnlyList<PdfNamedColorant> colorants)
    {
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

        if (keptColorants.Count == 0)
        {
            return Empty;
        }
        else
        {
            return new SnapSpotColorants([.. keptColorants]);
        }
    }

    /// <inheritdoc />
    public bool Equals(SnapSpotColorants? other)
    {
        bool equal = other != null && other._colorants.Length == _colorants.Length;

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

        foreach (PdfNamedColorant colorant in _colorants)
        {
            hash.Add(colorant.Name);
        }

        return hash.ToHashCode();
    }
}
