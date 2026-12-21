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
    /// <param name="alternateSpace">The alternate space of <paramref name="colorSpace"/>.</param>
    /// <param name="component">The component of <paramref name="colorSpace"/> whose tints show the colorant.</param>
    /// <param name="separation">The Separation space showing the colorant alone, or <see langword="null"/>.</param>
    /// <param name="process">
    /// The process color space of an NChannel space whose components it may name, or <see langword="null"/>.
    /// </param>
    internal PdfNamedColorant(
        PdfString? name,
        PdfColorSpaceConverter colorSpace,
        PdfColorSpaceConverter alternateSpace,
        int component,
        PdfSeparationColorSpaceConverter? separation,
        PdfDeviceNProcess? process)
    {
        Name = name;
        ColorSpace = colorSpace;
        AlternateSpace = alternateSpace;
        Component = component;

        if (name != null)
        {
            Colorant = name.Value.AsEnum<PdfColorant>();

            if (process != null)
            {
                ProcessComponent = GetProcessComponent(process, name.Value);
            }
        }

        if (ProcessComponent != null)
        {
            if (process?.ColorSpace?.Components == 4)
            {
                Colorant = GetCmykColorant(ProcessComponent.Value);
            }
        }
        else
        {
            Separation = separation;
        }
    }

    /// <summary>
    /// Gets the colorant name, or <see langword="null"/> when absent.
    /// </summary>
    public PdfString? Name { get; }

    /// <summary>
    /// Gets what the colorant is as it affects painting: a process colorant of a CMYK color space by its name or by the
    /// process component it names, one of the special names, <see cref="PdfColorant.Other"/> otherwise.
    /// </summary>
    public PdfColorant Colorant { get; }

    /// <summary>
    /// Gets the Separation or DeviceN space naming the colorant.
    /// </summary>
    public PdfColorSpaceConverter ColorSpace { get; }

    /// <summary>
    /// Gets the alternate space of <see cref="ColorSpace"/>.
    /// </summary>
    public PdfColorSpaceConverter AlternateSpace { get; }

    /// <summary>
    /// Gets the component of <see cref="ColorSpace"/> whose tints show the colorant.
    /// </summary>
    public int Component { get; }

    /// <summary>
    /// Gets the Separation space showing the colorant alone: <see cref="ColorSpace"/> itself for a Separation space, the
    /// entry of the DeviceN space's attributes for the colorant, or <see langword="null"/> when it has none or names a
    /// process component.
    /// </summary>
    public PdfSeparationColorSpaceConverter? Separation { get; }

    /// <summary>
    /// Gets the component of the process color space of an NChannel space the colorant names, its value given in the
    /// process color space's natural form, or <see langword="null"/> when it names none.
    /// </summary>
    public int? ProcessComponent { get; }

    /// <summary>
    /// Gets whether the colorant is a spot colorant: named, and neither a process colorant, All nor None.
    /// </summary>
    public bool IsSpot => Colorant == PdfColorant.Other && Name != null && ProcessComponent == null;

    private static int? GetProcessComponent(PdfDeviceNProcess process, in PdfString name)
    {
        for (int index = 0; index < process.Components.Count; index++)
        {
            if (process.Components[index] == name)
            {
                return index;
            }
        }

        return null;
    }

    private static PdfColorant GetCmykColorant(int processComponent)
    {
        switch (processComponent)
        {
            case 0:
            {
                return PdfColorant.Cyan;
            }
            case 1:
            {
                return PdfColorant.Magenta;
            }
            case 2:
            {
                return PdfColorant.Yellow;
            }
            case 3:
            {
                return PdfColorant.Black;
            }
            default:
            {
                return PdfColorant.Other;
            }
        }
    }
}
