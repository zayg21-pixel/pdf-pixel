namespace PdfPixel.PostScript.Compiler;

/// <summary>
/// Type of a <see cref="PostScriptInstructionOperand"/>.
/// </summary>
public enum PostScriptInstructionOperandType
{
    /// <summary>
    /// A real number.
    /// </summary>
    Real,

    /// <summary>
    /// An integer.
    /// </summary>
    Integer,

    /// <summary>
    /// A boolean.
    /// </summary>
    Boolean,

    /// <summary>
    /// The result of a failed operation.
    /// </summary>
    Invalid
}
