using PdfPixel.Color.ColorSpace;
using PdfPixel.Commands;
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
    private readonly PdfDeviceColorMapping[] _deviceColorMappings;

    private SnapSpotColorants(PdfNamedColorant[] colorants, PdfDeviceColorMapping[] deviceColorMappings)
    {
        _colorants = colorants;
        _deviceColorMappings = deviceColorMappings;
    }

    public static SnapSpotColorants Empty { get; } = new([], []);

    public int Count => _colorants.Length;

    public IReadOnlyList<PdfNamedColorant> Colorants => _colorants;

    public PdfNamedColorant this[int index] => _colorants[index];

    /// <summary>
    /// Returns the spot colorants of the color spaces the resources of <paramref name="source"/> declare, one per colorant name, as
    /// the first space naming it shows it, while all of a space's new colorants fit within <see cref="MaximumCount"/>.
    /// </summary>
    public static SnapSpotColorants FromSource(PdfGroupSource source)
    {
        List<PdfNamedColorant> colorants = [];
        List<PdfDeviceColorMapping> deviceColorMappings = [];

        foreach (PdfSpotColorSpace spotColorSpace in source.SpotColorSpaces)
        {
            List<PdfNamedColorant> newColorants = [];

            foreach (PdfNamedColorant colorant in spotColorSpace.ColorSpace.Colorants)
            {
                if (colorant.IsSpot && !ContainsName(colorants, colorant) && !ContainsName(newColorants, colorant))
                {
                    newColorants.Add(colorant);
                }
            }

            if (colorants.Count + newColorants.Count <= MaximumCount)
            {
                colorants.AddRange(newColorants);

                for (int index = 0; index < newColorants.Count; index++)
                {
                    deviceColorMappings.Add(spotColorSpace.DeviceColorMapping);
                }
            }
        }

        if (colorants.Count == 0)
        {
            return Empty;
        }
        else
        {
            return new SnapSpotColorants([.. colorants], [.. deviceColorMappings]);
        }
    }

    /// <summary>
    /// Returns the default color spaces the device color spaces of the colorant at <paramref name="index"/> map to.
    /// </summary>
    public PdfDeviceColorMapping GetDeviceColorMapping(int index) => _deviceColorMappings[index];

    private static bool ContainsName(List<PdfNamedColorant> colorants, PdfNamedColorant colorant)
    {
        var contains = false;

        foreach (PdfNamedColorant existingColorant in colorants)
        {
            contains |= existingColorant.Name == colorant.Name;
        }

        return contains;
    }

    /// <inheritdoc />
    public bool Equals(SnapSpotColorants? other)
    {
        bool equal = other != null && other._colorants.Length == _colorants.Length;

        for (int index = 0; index < _colorants.Length && equal && other != null; index++)
        {
            equal = ReferenceEquals(_colorants[index], other._colorants[index])
                && _deviceColorMappings[index].Equals(other._deviceColorMappings[index]);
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
