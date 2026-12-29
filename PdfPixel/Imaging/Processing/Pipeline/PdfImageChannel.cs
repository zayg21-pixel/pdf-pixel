using PdfPixel.Color.ColorSpace;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// What one stored channel of a pixel holds: a color component, a named colorant or alpha.
/// </summary>
public readonly struct PdfImageChannel : IEquatable<PdfImageChannel>
{
    private PdfImageChannel(int? componentIndex, PdfString? colorantName)
    {
        ComponentIndex = componentIndex;
        ColorantName = colorantName;
    }

    /// <summary>
    /// Gets the alpha channel.
    /// </summary>
    public static PdfImageChannel Alpha => default;

    /// <summary>
    /// Gets the index of the color component the channel holds, or null when it holds none.
    /// </summary>
    public int? ComponentIndex { get; }

    /// <summary>
    /// Gets the name of the colorant the channel holds, or null when it holds none.
    /// </summary>
    public PdfString? ColorantName { get; }

    /// <summary>
    /// Gets whether the channel holds alpha.
    /// </summary>
    public bool IsAlpha => ComponentIndex == null && ColorantName == null;

    /// <summary>
    /// Returns the channel holding the color component at <paramref name="index"/>.
    /// </summary>
    public static PdfImageChannel Component(int index)
    {
        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index), "Component index must not be negative.");
        }

        return new PdfImageChannel(index, colorantName: null);
    }

    /// <summary>
    /// Returns the channel holding the colorant <paramref name="name"/>.
    /// </summary>
    public static PdfImageChannel Colorant(in PdfString name) => new(componentIndex: null, name);

    /// <summary>
    /// Returns the channels of the separations of <paramref name="page"/>, without alpha: Cyan, Magenta, Yellow and Black,
    /// then the spot colorants its resources declare.
    /// </summary>
    public static PdfImageChannel[] FromPage(IPdfPage page)
    {
        if (page == null)
        {
            throw new ArgumentNullException(nameof(page));
        }

        List<PdfImageChannel> channels =
        [
            Colorant(PdfTintColorSpaceConverter.CyanColorantName),
            Colorant(PdfTintColorSpaceConverter.MagentaColorantName),
            Colorant(PdfTintColorSpaceConverter.YellowColorantName),
            Colorant(PdfTintColorSpaceConverter.BlackColorantName)
        ];

        foreach (PdfNamedColorant colorant in page.Resources.GetSpotColorants())
        {
            if (colorant.Name is PdfString name)
            {
                channels.Add(Colorant(name));
            }
        }

        return [.. channels];
    }

    /// <inheritdoc />
    public bool Equals(PdfImageChannel other)
    {
        return ComponentIndex == other.ComponentIndex
            && ColorantName == other.ColorantName;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj)
    {
        if (obj is PdfImageChannel other)
        {
            return Equals(other);
        }

        return false;
    }

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(ComponentIndex, ColorantName);

    /// <inheritdoc />
    public override string ToString()
    {
        if (ComponentIndex is int index)
        {
            return "C" + index.ToString(CultureInfo.InvariantCulture);
        }

        if (ColorantName is PdfString name)
        {
            return name.ToString();
        }

        return "A";
    }

    /// <summary>
    /// Equality operator for <see cref="PdfImageChannel"/>.
    /// </summary>
    public static bool operator ==(in PdfImageChannel left, in PdfImageChannel right) => left.Equals(right);

    /// <summary>
    /// Inequality operator for <see cref="PdfImageChannel"/>.
    /// </summary>
    public static bool operator !=(in PdfImageChannel left, in PdfImageChannel right) => !left.Equals(right);
}
