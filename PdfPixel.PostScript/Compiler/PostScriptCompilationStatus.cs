namespace PdfPixel.PostScript.Compiler;

/// <summary>
/// Outcome of compiling a PostScript procedure.
/// </summary>
public enum PostScriptCompilationStatus
{
    /// <summary>
    /// The procedure compiled.
    /// </summary>
    Compiled,

    /// <summary>
    /// The procedure may be valid, but only the interpreter can run it.
    /// </summary>
    NotSupported,

    /// <summary>
    /// The procedure is not a valid PDF function.
    /// </summary>
    Invalid
}
