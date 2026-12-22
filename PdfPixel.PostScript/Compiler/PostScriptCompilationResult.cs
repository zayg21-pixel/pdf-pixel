namespace PdfPixel.PostScript.Compiler;

/// <summary>
/// Result of compiling a PostScript procedure.
/// </summary>
public sealed class PostScriptCompilationResult
{
    /// <summary>
    /// Initializes a result of a procedure that did not compile.
    /// </summary>
    /// <param name="status">Why the procedure did not compile.</param>
    public PostScriptCompilationResult(PostScriptCompilationStatus status) => Status = status;

    /// <summary>
    /// Initializes a result of a compiled procedure.
    /// </summary>
    /// <param name="function">The compiled procedure.</param>
    public PostScriptCompilationResult(PostScriptFunction function)
    {
        Status = PostScriptCompilationStatus.Compiled;
        Function = function;
    }

    /// <summary>
    /// Gets the outcome of the compilation.
    /// </summary>
    public PostScriptCompilationStatus Status { get; }

    /// <summary>
    /// Gets the compiled procedure, or null when it did not compile.
    /// </summary>
    public PostScriptFunction? Function { get; }
}
