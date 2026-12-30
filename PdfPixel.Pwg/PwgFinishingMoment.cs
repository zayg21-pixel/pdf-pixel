namespace PdfPixel.Pwg;

/// <summary>
/// When a printer cuts the media or offsets the output.
/// </summary>
public enum PwgFinishingMoment
{
    /// <summary>
    /// Never.
    /// </summary>
    Never = 0,

    /// <summary>
    /// After the file.
    /// </summary>
    AfterDocument = 1,

    /// <summary>
    /// After the job.
    /// </summary>
    AfterJob = 2,

    /// <summary>
    /// After each copy.
    /// </summary>
    AfterSet = 3,

    /// <summary>
    /// After the page.
    /// </summary>
    AfterPage = 4
}
