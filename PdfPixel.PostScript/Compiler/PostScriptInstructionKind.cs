namespace PdfPixel.PostScript.Compiler;

/// <summary>
/// Kind of a <see cref="PostScriptInstruction"/>.
/// </summary>
public enum PostScriptInstructionKind
{
    /// <summary>
    /// Runs an operator.
    /// </summary>
    Operator,

    /// <summary>
    /// Pushes a number or a boolean.
    /// </summary>
    Push,

    /// <summary>
    /// Continues at another instruction.
    /// </summary>
    Jump,

    /// <summary>
    /// Pops a condition and continues at another instruction when it is false.
    /// </summary>
    JumpIfFalse
}
