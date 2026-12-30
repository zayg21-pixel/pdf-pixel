namespace PdfPixel.Pwg;

/// <summary>
/// Parameters controlling how a <see cref="PwgWriter"/> writes a file.
/// </summary>
public sealed class PwgWritingParameters
{
    /// <summary>
    /// Gets a new instance holding the default values.
    /// </summary>
    public static PwgWritingParameters Default => new();

    /// <summary>
    /// Number of pages of the file, or <see langword="null"/> when it is not known.
    /// </summary>
    public int? TotalPageCount { get; set; }
}
