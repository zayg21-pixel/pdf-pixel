using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;

namespace PdfPixel.PostScript.Compiler;

/// <summary>
/// Flattens a PostScript function into a list of instructions.
/// Only the operators of PDF Type 4 PostScript functions are supported.
/// </summary>
public sealed class PostScriptInstructionBuilder
{
    private const int MaximumNesting = 250;

    private readonly List<PostScriptInstruction> _instructions = [];
    private int _nesting;

    /// <summary>
    /// Gets the instructions of the appended procedures.
    /// </summary>
    public IReadOnlyList<PostScriptInstruction> Instructions => _instructions;

    /// <summary>
    /// Appends the instructions of a procedure.
    /// </summary>
    /// <param name="procedure">The procedure to flatten.</param>
    /// <returns>True when the procedure is a valid function body; otherwise false.</returns>
    public bool TryAppend(PostScriptProcedure procedure)
    {
        if (procedure == null)
        {
            throw new ArgumentNullException(nameof(procedure));
        }

        ReadOnlySpan<PostScriptToken> tokens = procedure.Elements;
        int tokenIndex = 0;

        while (tokenIndex < tokens.Length)
        {
            PostScriptToken token = tokens[tokenIndex];
            tokenIndex++;

            switch (token)
            {
                case PostScriptInteger integer:
                {
                    _instructions.Add(new PostScriptInstruction(PostScriptInstructionOperand.FromInteger(integer.IntegerValue)));
                    break;
                }
                case PostScriptReal real:
                {
                    _instructions.Add(new PostScriptInstruction(PostScriptInstructionOperand.FromReal(real.Number)));
                    break;
                }
                case PostScriptExecutableName { Name.Operator: PostScriptOperator.True }:
                {
                    _instructions.Add(new PostScriptInstruction(PostScriptInstructionOperand.FromBoolean(true)));
                    break;
                }
                case PostScriptExecutableName { Name.Operator: PostScriptOperator.False }:
                {
                    _instructions.Add(new PostScriptInstruction(PostScriptInstructionOperand.FromBoolean(false)));
                    break;
                }
                case PostScriptExecutableName executableName:
                {
                    if (!TryAppendOperator(executableName.Name.Operator))
                    {
                        return false;
                    }

                    break;
                }
                case PostScriptProcedure trueProcedure:
                {
                    // Procedures are only operands of the if or ifelse right after them.
                    if (IsOperator(tokens, tokenIndex, PostScriptOperator.If))
                    {
                        tokenIndex++;

                        if (!TryAppendIf(trueProcedure))
                        {
                            return false;
                        }
                    }
                    else if (tokenIndex < tokens.Length
                        && tokens[tokenIndex] is PostScriptProcedure falseProcedure
                        && IsOperator(tokens, tokenIndex + 1, PostScriptOperator.IfElse))
                    {
                        tokenIndex += 2;

                        if (!TryAppendIfElse(trueProcedure, falseProcedure))
                        {
                            return false;
                        }
                    }
                    else
                    {
                        return false;
                    }

                    break;
                }
                default:
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsOperator(in ReadOnlySpan<PostScriptToken> tokens, int index, PostScriptOperator expected)
    {
        return index < tokens.Length
            && tokens[index] is PostScriptExecutableName executableName
            && executableName.Name.Operator == expected;
    }

    // The operators of Type 4 functions (ISO 32000-2, Table 42), except if and ifelse; null for any other.
    private static int? GetOperandCount(PostScriptOperator operation)
    {
        switch (operation)
        {
            case PostScriptOperator.Abs:
            case PostScriptOperator.Ceiling:
            case PostScriptOperator.Copy:
            case PostScriptOperator.Cos:
            case PostScriptOperator.Cvi:
            case PostScriptOperator.Cvr:
            case PostScriptOperator.Dup:
            case PostScriptOperator.Floor:
            case PostScriptOperator.Index:
            case PostScriptOperator.Ln:
            case PostScriptOperator.Log:
            case PostScriptOperator.Neg:
            case PostScriptOperator.Not:
            case PostScriptOperator.Pop:
            case PostScriptOperator.Round:
            case PostScriptOperator.Sin:
            case PostScriptOperator.Sqrt:
            case PostScriptOperator.Truncate:
            {
                return 1;
            }
            case PostScriptOperator.Add:
            case PostScriptOperator.And:
            case PostScriptOperator.Atan:
            case PostScriptOperator.Bitshift:
            case PostScriptOperator.Div:
            case PostScriptOperator.Eq:
            case PostScriptOperator.Exch:
            case PostScriptOperator.Exp:
            case PostScriptOperator.Ge:
            case PostScriptOperator.Gt:
            case PostScriptOperator.Idiv:
            case PostScriptOperator.Le:
            case PostScriptOperator.Lt:
            case PostScriptOperator.Mod:
            case PostScriptOperator.Mul:
            case PostScriptOperator.Ne:
            case PostScriptOperator.Or:
            case PostScriptOperator.Roll:
            case PostScriptOperator.Sub:
            case PostScriptOperator.Xor:
            {
                return 2;
            }
            default:
            {
                return null;
            }
        }
    }

    private bool TryAppendNested(PostScriptProcedure procedure)
    {
        if (_nesting == MaximumNesting)
        {
            return false;
        }

        _nesting++;
        bool isAppended = TryAppend(procedure);
        _nesting--;

        return isAppended;
    }

    private bool TryAppendIf(PostScriptProcedure trueProcedure)
    {
        int conditionIndex = ReserveJump();

        if (!TryAppendNested(trueProcedure))
        {
            return false;
        }

        SetJump(conditionIndex, PostScriptInstructionKind.JumpIfFalse);
        return true;
    }

    private bool TryAppendIfElse(PostScriptProcedure trueProcedure, PostScriptProcedure falseProcedure)
    {
        int conditionIndex = ReserveJump();

        if (!TryAppendNested(trueProcedure))
        {
            return false;
        }

        int endIndex = ReserveJump();
        SetJump(conditionIndex, PostScriptInstructionKind.JumpIfFalse);

        if (!TryAppendNested(falseProcedure))
        {
            return false;
        }

        SetJump(endIndex, PostScriptInstructionKind.Jump);
        return true;
    }

    private int ReserveJump()
    {
        _instructions.Add(default);
        return _instructions.Count - 1;
    }

    // Sets the reserved jump to continue at the next instruction to be appended.
    private void SetJump(int instructionIndex, PostScriptInstructionKind kind)
        => _instructions[instructionIndex] = new PostScriptInstruction(kind, _instructions.Count);

    private bool TryAppendOperator(PostScriptOperator operation)
    {
        int? operandCount = GetOperandCount(operation);
        if (operandCount == null)
        {
            return false;
        }

        _instructions.Add(new PostScriptInstruction(operation, operandCount.Value));
        return true;
    }
}
