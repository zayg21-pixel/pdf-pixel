using PdfPixel.Objects;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// A colorant a Separation or DeviceN space names, and the component of the space whose tints show it.
/// </summary>
public sealed class PdfNamedColorant
{
    /// <summary>
    /// Initializes the colorant <paramref name="name"/> shown by <paramref name="component"/> of
    /// <paramref name="colorSpace"/>.
    /// </summary>
    /// <param name="name">The colorant name, or <see langword="null"/> when absent.</param>
    /// <param name="colorSpace">The Separation or DeviceN space naming the colorant.</param>
    /// <param name="component">The component of <paramref name="colorSpace"/> whose tints show the colorant.</param>
    public PdfNamedColorant(PdfString? name, PdfColorSpaceConverter colorSpace, int component)
    {
        Name = name;
        ColorSpace = colorSpace;
        Component = component;

        if (name != null)
        {
            Colorant = name.Value.AsEnum<PdfColorant>();
        }
    }

    /// <summary>
    /// Gets the colorant name, or <see langword="null"/> when absent.
    /// </summary>
    public PdfString? Name { get; }

    /// <summary>
    /// Gets what <see cref="Name"/> names, <see cref="PdfColorant.Other"/> when absent.
    /// </summary>
    public PdfColorant Colorant { get; }

    /// <summary>
    /// Gets the Separation or DeviceN space naming the colorant.
    /// </summary>
    public PdfColorSpaceConverter ColorSpace { get; }

    /// <summary>
    /// Gets the component of <see cref="ColorSpace"/> whose tints show the colorant.
    /// </summary>
    public int Component { get; }

    /// <summary>
    /// Gets whether the colorant is a spot colorant: named, and neither a process colorant, All nor None.
    /// </summary>
    public bool IsSpot => Colorant == PdfColorant.Other && Name != null;
}
