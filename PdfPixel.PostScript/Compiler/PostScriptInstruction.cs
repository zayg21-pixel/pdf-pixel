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
    /// Initializes an instruction pushing a number or a boolean.
    /// </summary>
    /// <param name="operand">The operand to push.</param>
    public PostScriptInstruction(in PostScriptInstructionOperand operand)
    {
        Kind = PostScriptInstructionKind.Push;
        Operand = operand;
    }

    /// <summary>
    /// Initializes an instruction continuing at another instruction.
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
    /// Gets the operand to push.
    /// </summary>
    public PostScriptInstructionOperand Operand { get; }

    /// <summary>
    /// Gets the index of the instruction to continue at.
    /// </summary>
    public int Index { get; }
}
