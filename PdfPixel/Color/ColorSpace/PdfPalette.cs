using PdfPixel.Objects;
using System;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// The palette of an Indexed color space: the colors its indices select, given in its base color space.
/// </summary>
public sealed class PdfPalette
{
    private const float MaximumLookupValue = byte.MaxValue;

    private readonly float[] _colors;
    private readonly int _componentCount;

    internal PdfPalette(PdfColorSpaceConverter baseColorSpace, int highestIndex, byte[] lookup)
    {
        BaseColorSpace = baseColorSpace ?? throw new ArgumentNullException(nameof(baseColorSpace));
        HighestIndex = Math.Max(0, highestIndex);
        Lookup = lookup ?? Array.Empty<byte>();
        _componentCount = BaseColorSpace.Components;
        _colors = CreateColors();
    }

    /// <summary>
    /// Gets the color space the palette colors are given in (base).
    /// </summary>
    public PdfColorSpaceConverter BaseColorSpace { get; }

    /// <summary>
    /// Gets the highest valid index (hival).
    /// </summary>
    public int HighestIndex { get; }

    /// <summary>
    /// Gets the palette bytes, one per base component of each color (lookup).
    /// </summary>
    public byte[] Lookup { get; }

    /// <summary>
    /// Returns the color <paramref name="index"/> selects, in <see cref="BaseColorSpace"/>. An index outside
    /// 0 to <see cref="HighestIndex"/> selects the nearest valid color.
    /// </summary>
    public PdfColor GetColor(int index)
    {
        int clampedIndex = Math.Max(0, Math.Min(HighestIndex, index));

        return new PdfColor(_colors.AsMemory(clampedIndex * _componentCount, _componentCount));
    }

    /// <summary>
    /// Returns the color <paramref name="index"/> selects, in <see cref="BaseColorSpace"/>, rounding it to the nearest
    /// integer with 0.5 rounded up. An index outside 0 to <see cref="HighestIndex"/> selects the nearest valid color.
    /// </summary>
    public PdfColor GetColor(float index) => GetColor(GetIndex(index));

    /// <summary>
    /// Returns the index <paramref name="index"/> selects: rounded to the nearest integer with 0.5 rounded up, and an
    /// index outside 0 to <see cref="HighestIndex"/> taken as the nearest valid one.
    /// </summary>
    public int GetIndex(float index) => Math.Max(0, Math.Min(HighestIndex, (int)Math.Floor(index + 0.5f)));

    /// <summary>
    /// Returns the lookup byte of base component <paramref name="component"/> of the color at
    /// <paramref name="index"/>, zero where the lookup string ends before it.
    /// </summary>
    public byte GetLookupValue(int index, int component)
    {
        int lookupIndex = (index * _componentCount) + component;

        return (lookupIndex < Lookup.Length) ? Lookup[lookupIndex] : (byte)0;
    }

    private float[] CreateColors()
    {
        PdfRange[]? componentRanges = BaseColorSpace.ComponentRanges;
        var colors = new float[(HighestIndex + 1) * _componentCount];

        for (int index = 0; index <= HighestIndex; index++)
        {
            for (int component = 0; component < _componentCount; component++)
            {
                float normalizedValue = GetLookupValue(index, component) / MaximumLookupValue;
                int colorIndex = (index * _componentCount) + component;

                if (componentRanges != null)
                {
                    colors[colorIndex] = componentRanges[component].Denormalize(normalizedValue);
                }
                else
                {
                    colors[colorIndex] = normalizedValue;
                }
            }
        }

        return colors;
    }
}
