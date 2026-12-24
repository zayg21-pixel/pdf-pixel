namespace PdfPixel.PostScript;

/// <summary>
/// Tells whether a program continues with the next object or skips the rest of its procedures.
/// </summary>
internal enum PostScriptExecutionStatus
{
    /// <summary>
    /// The next object is executed.
    /// </summary>
    Running,

    /// <summary>
    /// The program skips to the end of the enclosing loop.
    /// </summary>
    Exit,

    /// <summary>
    /// The program skips to the enclosing stopped context, or ends when there is none.
    /// </summary>
    Stop,

    /// <summary>
    /// The program ends, whatever encloses the object.
    /// </summary>
    Quit
}
