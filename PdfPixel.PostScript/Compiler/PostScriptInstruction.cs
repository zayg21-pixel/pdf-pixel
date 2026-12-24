using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript.Compiler;

/// <summary>
/// One step of a PostScript function flattened into a list of instructions.
/// </summary>
public readonly struct PostScriptInstruction
{
    /// <summary>
    /// Initializes an instruction running an operator.
    /// </summary>
    /// <param name="operation">The operator to run.</param>
    /// <param name="operandCount">Number of operands the operator takes from the stack.</param>
    public PostScriptInstruction(PostScriptOperator operation, int operandCount)
    {
        Kind = PostScriptInstructionKind.Operator;
        Operator = operation;
        OperandCount = operandCount;
    }

    /// <summary>
    /// Initializes an instruction pushing a number.
    /// </summary>
    /// <param name="number">The number to push.</param>
    public PostScriptInstruction(float number)
    {
        Kind = PostScriptInstructionKind.PushNumber;
        Number = number;
    }

    /// <summary>
    /// Initializes an instruction pushing a boolean or continuing at another instruction.
    /// </summary>
    /// <param name="kind">Kind of the instruction.</param>
    /// <param name="index">Index of the instruction to continue at.</param>
    public PostScriptInstruction(PostScriptInstructionKind kind, int index)
    {
        Kind = kind;
        Index = index;
    }

    /// <summary>
    /// Gets the kind of the instruction.
    /// </summary>
    public PostScriptInstructionKind Kind { get; }

    /// <summary>
    /// Gets the operator to run.
    /// </summary>
    public PostScriptOperator Operator { get; }

    /// <summary>
    /// Gets the number of operands the operator takes from the stack.
    /// </summary>
    public int OperandCount { get; }

    /// <summary>
    /// Gets the number to push.
    /// </summary>
    public float Number { get; }

    /// <summary>
    /// Gets the index of the instruction to continue at.
    /// </summary>
    public int Index { get; }
}
