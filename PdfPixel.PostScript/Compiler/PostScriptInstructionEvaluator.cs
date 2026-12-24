using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.PostScript.Compiler;

/// <summary>
/// Evaluates a PostScript function flattened into a list of instructions.
/// </summary>
public sealed class PostScriptInstructionEvaluator
{
    // Operand stack limit of PostScript interpreters (PLRM, Appendix B).
    private const int StackCapacity = 500;

    private readonly PostScriptInstruction[] _instructions;
    private readonly int _inputCount;
    private readonly int _outputCount;
    private readonly ILogger _logger;
    private readonly PostScriptInstructionOperand[] _stack;
    private bool _isFailureLogged;

    /// <summary>
    /// Initializes the evaluator of a function.
    /// </summary>
    /// <param name="instructions">Instructions of the function.</param>
    /// <param name="inputCount">Number of inputs on the stack when the function starts.</param>
    /// <param name="outputCount">Number of values read from the top of the stack when the function ends.</param>
    /// <param name="logger">Logger for evaluation failures.</param>
    public PostScriptInstructionEvaluator(IReadOnlyList<PostScriptInstruction> instructions, int inputCount, int outputCount, ILogger logger)
    {
        _instructions = instructions.ToArray();
        _inputCount = inputCount;
        _outputCount = outputCount;
        _logger = logger;
        _stack = new PostScriptInstructionOperand[inputCount + StackCapacity];
    }

    /// <summary>
    /// Evaluates the function. Outputs the function does not leave are zeros, all of them when it fails.
    /// </summary>
    /// <param name="input">First of the consecutive input values.</param>
    /// <param name="output">First of the consecutive output values.</param>
    public void Evaluate(ref float input, ref float output)
    {
        int? count = Execute(ref input);

        if (count == null && !_isFailureLogged)
        {
            _isFailureLogged = true;
            _logger.LogWarning("A PostScript function failed for some of its inputs; it gives zeros for them.");
        }

        int start = (count ?? 0) - _outputCount;

        for (int outputIndex = 0; outputIndex < _outputCount; outputIndex++)
        {
            int stackIndex = start + outputIndex;
            Unsafe.Add(ref output, outputIndex) = (stackIndex >= 0) ? _stack[stackIndex].Real : 0f;
        }
    }

    private static void Roll(ref PostScriptInstructionOperand first, int count, int shift)
    {
        int last = count - 1;
        int upSteps = ((shift % count) + count) % count;
        int downSteps = count - upSteps;

        if (upSteps <= downSteps)
        {
            for (int step = 0; step < upSteps; step++)
            {
                PostScriptInstructionOperand top = Unsafe.Add(ref first, last);

                for (int i = last; i > 0; i--)
                {
                    Unsafe.Add(ref first, i) = Unsafe.Add(ref first, i - 1);
                }

                first = top;
            }
        }
        else
        {
            for (int step = 0; step < downSteps; step++)
            {
                PostScriptInstructionOperand bottom = first;

                for (int i = 0; i < last; i++)
                {
                    Unsafe.Add(ref first, i) = Unsafe.Add(ref first, i + 1);
                }

                Unsafe.Add(ref first, last) = bottom;
            }
        }
    }

    // Returns the number of operands left, or null when the function fails.
    private int? Execute(ref float input)
    {
        ref PostScriptInstruction instructions = ref MemoryMarshal.GetReference(_instructions.AsSpan());
        ref PostScriptInstructionOperand stack = ref MemoryMarshal.GetReference(_stack.AsSpan());
        int instructionCount = _instructions.Length;
        int capacity = _stack.Length;
        int count = 0;

        for (; count < _inputCount; count++)
        {
            Unsafe.Add(ref stack, count) = PostScriptInstructionOperand.FromReal(Unsafe.Add(ref input, count));
        }

        int instructionIndex = 0;

        while (instructionIndex < instructionCount)
        {
            ref PostScriptInstruction instruction = ref Unsafe.Add(ref instructions, instructionIndex);
            instructionIndex++;

            switch (instruction.Kind)
            {
                case PostScriptInstructionKind.Operator:
                {
                    break;
                }
                case PostScriptInstructionKind.Push:
                {
                    if (count == capacity)
                    {
                        return null;
                    }

                    Unsafe.Add(ref stack, count) = instruction.Operand;
                    count++;
                    continue;
                }
                case PostScriptInstructionKind.Jump:
                {
                    instructionIndex = instruction.Index;
                    continue;
                }
                case PostScriptInstructionKind.JumpIfFalse:
                {
                    if (count == 0)
                    {
                        return null;
                    }

                    count--;
                    ref PostScriptInstructionOperand condition = ref Unsafe.Add(ref stack, count);

                    if (condition.Type != PostScriptInstructionOperandType.Boolean)
                    {
                        return null;
                    }

                    if (!condition.IsTrue)
                    {
                        instructionIndex = instruction.Index;
                    }

                    continue;
                }
                default:
                {
                    throw new InvalidOperationException("Unknown instruction: " + instruction.Kind);
                }
            }

            if (count < instruction.OperandCount)
            {
                return null;
            }

            // Operators with one operand do not access the one below it.
            ref PostScriptInstructionOperand top = ref Unsafe.Add(ref stack, count - 1);
            ref PostScriptInstructionOperand below = ref Unsafe.Add(ref stack, count - 2);
            PostScriptInstructionOperand result;

            // Operators giving one result leave it to be stored below; stack operators continue.
            switch (instruction.Operator)
            {
                case PostScriptOperator.Abs:
                {
                    result = top.Absolute();
                    break;
                }
                case PostScriptOperator.Add:
                {
                    result = below + top;
                    break;
                }
                case PostScriptOperator.Atan:
                {
                    result = PostScriptInstructionOperand.ArcTangent(below, top);
                    break;
                }
                case PostScriptOperator.Ceiling:
                {
                    result = top.Ceiling();
                    break;
                }
                case PostScriptOperator.Cos:
                {
                    result = top.Cosine();
                    break;
                }
                case PostScriptOperator.Cvi:
                {
                    result = top.ToInteger();
                    break;
                }
                case PostScriptOperator.Cvr:
                {
                    result = top.ToReal();
                    break;
                }
                case PostScriptOperator.Div:
                {
                    result = below / top;
                    break;
                }
                case PostScriptOperator.Exp:
                {
                    result = PostScriptInstructionOperand.Power(below, top);
                    break;
                }
                case PostScriptOperator.Floor:
                {
                    result = top.Floor();
                    break;
                }
                case PostScriptOperator.Idiv:
                {
                    result = PostScriptInstructionOperand.DivideIntegers(below, top);
                    break;
                }
                case PostScriptOperator.Ln:
                {
                    result = top.NaturalLogarithm();
                    break;
                }
                case PostScriptOperator.Log:
                {
                    result = top.CommonLogarithm();
                    break;
                }
                case PostScriptOperator.Mod:
                {
                    result = below % top;
                    break;
                }
                case PostScriptOperator.Mul:
                {
                    result = below * top;
                    break;
                }
                case PostScriptOperator.Neg:
                {
                    result = -top;
                    break;
                }
                case PostScriptOperator.Round:
                {
                    result = top.Round();
                    break;
                }
                case PostScriptOperator.Sin:
                {
                    result = top.Sine();
                    break;
                }
                case PostScriptOperator.Sqrt:
                {
                    result = top.SquareRoot();
                    break;
                }
                case PostScriptOperator.Sub:
                {
                    result = below - top;
                    break;
                }
                case PostScriptOperator.Truncate:
                {
                    result = top.Truncate();
                    break;
                }
                case PostScriptOperator.And:
                {
                    result = below & top;
                    break;
                }
                case PostScriptOperator.Bitshift:
                {
                    result = PostScriptInstructionOperand.Shift(below, top);
                    break;
                }
                case PostScriptOperator.Eq:
                {
                    result = PostScriptInstructionOperand.FromBoolean(below == top);
                    break;
                }
                case PostScriptOperator.Ge:
                {
                    result = below >= top;
                    break;
                }
                case PostScriptOperator.Gt:
                {
                    result = below > top;
                    break;
                }
                case PostScriptOperator.Le:
                {
                    result = below <= top;
                    break;
                }
                case PostScriptOperator.Lt:
                {
                    result = below < top;
                    break;
                }
                case PostScriptOperator.Ne:
                {
                    result = PostScriptInstructionOperand.FromBoolean(below != top);
                    break;
                }
                case PostScriptOperator.Not:
                {
                    result = !top;
                    break;
                }
                case PostScriptOperator.Or:
                {
                    result = below | top;
                    break;
                }
                case PostScriptOperator.Xor:
                {
                    result = below ^ top;
                    break;
                }
                case PostScriptOperator.Copy:
                {
                    int copyCount = top.Integer;
                    count--;

                    if (top.Type != PostScriptInstructionOperandType.Integer || copyCount < 0 || copyCount > count || copyCount > capacity - count)
                    {
                        return null;
                    }

                    for (int i = 0; i < copyCount; i++)
                    {
                        Unsafe.Add(ref stack, count) = Unsafe.Add(ref stack, count - copyCount);
                        count++;
                    }

                    continue;
                }
                case PostScriptOperator.Dup:
                {
                    if (count == capacity)
                    {
                        return null;
                    }

                    Unsafe.Add(ref stack, count) = top;
                    count++;
                    continue;
                }
                case PostScriptOperator.Exch:
                {
                    PostScriptInstructionOperand value = top;
                    top = below;
                    below = value;
                    continue;
                }
                case PostScriptOperator.Index:
                {
                    int depth = top.Integer;

                    if (top.Type != PostScriptInstructionOperandType.Integer || depth < 0 || depth >= count - 1)
                    {
                        return null;
                    }

                    top = Unsafe.Add(ref stack, count - 2 - depth);
                    continue;
                }
                case PostScriptOperator.Pop:
                {
                    count--;
                    continue;
                }
                case PostScriptOperator.Roll:
                {
                    int shift = top.Integer;
                    int rollCount = below.Integer;
                    count -= 2;

                    if (!PostScriptInstructionOperand.AreIntegers(below, top) || rollCount < 0 || rollCount > count)
                    {
                        return null;
                    }

                    if (rollCount > 0)
                    {
                        Roll(ref Unsafe.Add(ref stack, count - rollCount), rollCount, shift);
                    }

                    continue;
                }
                default:
                {
                    throw new InvalidOperationException("Unknown operator: " + instruction.Operator);
                }
            }

            if (result.Type == PostScriptInstructionOperandType.Invalid)
            {
                return null;
            }

            count -= instruction.OperandCount - 1;
            Unsafe.Add(ref stack, count - 1) = result;
        }

        return count;
    }
}
