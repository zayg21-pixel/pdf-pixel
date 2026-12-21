namespace PdfPixel.Commands;

/// <summary>
/// Begins a text object (BT).
/// </summary>
public sealed class BeginTextObjectCommand : PdfCommand
{
    /// <summary>
    /// Initializes the command beginning a text object composited as <paramref name="knockoutGroup"/>.
    /// </summary>
    /// <param name="knockoutGroup">
    /// The knockout group the text object is composited as, or <see langword="null"/> when its elements composite
    /// directly.
    /// </param>
    public BeginTextObjectCommand(PdfTextKnockoutGroup? knockoutGroup) => KnockoutGroup = knockoutGroup;

    /// <summary>
    /// Gets the command beginning a text object whose elements composite directly.
    /// </summary>
    public static BeginTextObjectCommand Instance { get; } = new(knockoutGroup: null);

    /// <summary>
    /// Gets the knockout group the text object is composited as (ISO 32000-2 9.3.8), or <see langword="null"/> when its
    /// elements composite directly: text knockout is off, or no element would composite differently in the group.
    /// </summary>
    public PdfTextKnockoutGroup? KnockoutGroup { get; }

    /// <inheritdoc />
    public override PdfCommandKind Kind => PdfCommandKind.BeginTextObject;

    /// <inheritdoc />
    public override string ToString()
    {
        if (KnockoutGroup == null)
        {
            return nameof(BeginTextObjectCommand);
        }
        else
        {
            return $"{nameof(BeginTextObjectCommand)} {KnockoutGroup}";
        }
    }
}
