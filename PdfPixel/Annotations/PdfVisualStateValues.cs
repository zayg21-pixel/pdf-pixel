namespace PdfPixel.Annotations;

/// <summary>
/// A value for each visual state of an annotation, such as its appearance stream or the caption of a button.
/// </summary>
/// <typeparam name="T">The type of the values, null for a state without one.</typeparam>
public sealed class PdfVisualStateValues<T>
{
    /// <summary>
    /// Initializes the values of the visual states.
    /// </summary>
    /// <param name="normal">The value of the normal state, or null when it has none.</param>
    /// <param name="rollover">The value of the rollover state, or null when it has none.</param>
    /// <param name="down">The value of the down state, or null when it has none.</param>
    public PdfVisualStateValues(T normal, T rollover, T down)
    {
        Normal = normal;
        Rollover = rollover;
        Down = down;

        var supportedStates = PdfAnnotationVisualStateKind.None;

        if (normal != null)
        {
            supportedStates |= PdfAnnotationVisualStateKind.Normal;
        }

        if (rollover != null)
        {
            supportedStates |= PdfAnnotationVisualStateKind.Rollover;
        }

        if (down != null)
        {
            supportedStates |= PdfAnnotationVisualStateKind.Down;
        }

        SupportedStates = supportedStates;
    }

    /// <summary>
    /// Gets the value of the normal state, or null when it has none.
    /// </summary>
    public T Normal { get; }

    /// <summary>
    /// Gets the value of the rollover state, or null when it has none.
    /// </summary>
    public T Rollover { get; }

    /// <summary>
    /// Gets the value of the down state, or null when it has none.
    /// </summary>
    public T Down { get; }

    /// <summary>
    /// Gets the visual states that have a value.
    /// </summary>
    public PdfAnnotationVisualStateKind SupportedStates { get; }

    /// <summary>
    /// Returns the value of <paramref name="visualState"/>, or the one of the normal state when it has none.
    /// </summary>
    public T GetValue(PdfAnnotationVisualStateKind visualState)
    {
        return visualState switch
        {
            PdfAnnotationVisualStateKind.Down => Down ?? Normal,
            PdfAnnotationVisualStateKind.Rollover => Rollover ?? Normal,
            _ => Normal
        };
    }
}
