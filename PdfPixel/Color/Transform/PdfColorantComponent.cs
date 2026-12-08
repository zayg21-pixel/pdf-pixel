namespace PdfPixel.Color.Transform;

/// <summary>
/// A source component and the target component its colorant paints.
/// </summary>
public readonly struct PdfColorantComponent
{
    /// <summary>
    /// Initializes a source component painting <paramref name="targetComponent"/>.
    /// </summary>
    /// <param name="sourceComponent">The index of the source component.</param>
    /// <param name="targetComponent">The index of the target component.</param>
    public PdfColorantComponent(int sourceComponent, int targetComponent)
    {
        SourceComponent = sourceComponent;
        TargetComponent = targetComponent;
    }

    /// <summary>
    /// Gets the index of the source component.
    /// </summary>
    public int SourceComponent { get; }

    /// <summary>
    /// Gets the index of the target component.
    /// </summary>
    public int TargetComponent { get; }
}
