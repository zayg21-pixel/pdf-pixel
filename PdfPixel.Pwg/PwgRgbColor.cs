namespace PdfPixel.Pwg;

/// <summary>
/// An sRGB color.
/// </summary>
public readonly struct PwgRgbColor
{
    /// <summary>
    /// Initializes a color.
    /// </summary>
    /// <param name="red">Red.</param>
    /// <param name="green">Green.</param>
    /// <param name="blue">Blue.</param>
    public PwgRgbColor(byte red, byte green, byte blue)
    {
        Red = red;
        Green = green;
        Blue = blue;
    }

    /// <summary>
    /// Red.
    /// </summary>
    public byte Red { get; }

    /// <summary>
    /// Green.
    /// </summary>
    public byte Green { get; }

    /// <summary>
    /// Blue.
    /// </summary>
    public byte Blue { get; }
}
