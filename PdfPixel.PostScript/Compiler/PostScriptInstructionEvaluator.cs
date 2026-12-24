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
    private readonly Operand[] _stack;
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
        _stack = new Operand[inputCount + StackCapacity];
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
            Unsafe.Add(ref output, outputIndex) = (stackIndex >= 0) ? _stack[stackIndex].Value : 0f;
        }
    }

    private static void Roll(ref Operand first, int count, int shift)
    {
        int last = count - 1;
        int upSteps = ((shift % count) + count) % count;
        int downSteps = count - upSteps;

        if (upSteps <= downSteps)
        {
            for (int step = 0; step < upSteps; step++)
            {
                Operand top = Unsafe.Add(ref first, last);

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
                Operand bottom = first;

                for (int i = 0; i < last; i++)
                {
                    Unsafe.Add(ref first, i) = Unsafe.Add(ref first, i + 1);
                }

                Unsafe.Add(ref first, last) = bottom;
            }
        }
    }

    private static float Shift(int value, int shift)
    {
        if (shift < 0)
        {
            return value >> -shift;
        }

        return value << shift;
    }

    // Returns the number of operands left, or null when the function fails.
    private int? Execute(ref float input)
    {
        ref PostScriptInstruction instructions = ref MemoryMarshal.GetReference(_instructions.AsSpan());
        ref Operand stack = ref MemoryMarshal.GetReference(_stack.AsSpan());
        int instructionCount = _instructions.Length;
        int capacity = _stack.Length;
        int count = 0;

        for (; count < _inputCount; count++)
        {
            Unsafe.Add(ref stack, count) = new Operand(Unsafe.Add(ref input, count));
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
                case PostScriptInstructionKind.PushNumber:
                {
                    if (count == capacity)
                    {
                        return null;
                    }

                    Unsafe.Add(ref stack, count) = new Operand(instruction.Number);
                    count++;
                    continue;
                }
                case PostScriptInstructionKind.PushTrue:
                {
                    if (count == capacity)
                    {
                        return null;
                    }

                    Unsafe.Add(ref stack, count) = new Operand(true);
                    count++;
                    continue;
                }
                case PostScriptInstructionKind.PushFalse:
                {
                    if (count == capacity)
                    {
                        return null;
                    }

                    Unsafe.Add(ref stack, count) = new Operand(false);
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

                    if (!Unsafe.Add(ref stack, count).IsTrue)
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
            ref Operand top = ref Unsafe.Add(ref stack, count - 1);
            ref Operand below = ref Unsafe.Add(ref stack, count - 2);

            switch (instruction.Operator)
            {
                case PostScriptOperator.Abs:
                {
                    top = new Operand(MathF.Abs(top.Value));
                    break;
                }
                case PostScriptOperator.Add:
                {
                    below = new Operand(below.Value + top.Value);
                    count--;
                    break;
                }
                case PostScriptOperator.Atan:
                {
                    float degrees = MathF.Atan2(below.Value, top.Value) * (180f / MathF.PI);
                    below = new Operand((degrees + 360f) % 360f);
                    count--;
                    break;
                }
                case PostScriptOperator.Ceiling:
                {
                    top = new Operand(MathF.Ceiling(top.Value));
                    break;
                }
                case PostScriptOperator.Cos:
                {
                    top = new Operand(MathF.Cos(top.Value * (MathF.PI / 180f)));
                    break;
                }
                case PostScriptOperator.Div:
                {
                    below = new Operand(below.Value / top.Value);
                    count--;
                    break;
                }
                case PostScriptOperator.Exp:
                {
                    below = new Operand(MathF.Pow(below.Value, top.Value));
                    count--;
                    break;
                }
                case PostScriptOperator.Floor:
                {
                    top = new Operand(MathF.Floor(top.Value));
                    break;
                }
                case PostScriptOperator.Idiv:
                {
                    below = new Operand(MathF.Truncate(below.Value / top.Value));
                    count--;
                    break;
                }
                case PostScriptOperator.Ln:
                {
                    top = new Operand(MathF.Log(top.Value));
                    break;
                }
                case PostScriptOperator.Log:
                {
                    top = new Operand(MathF.Log10(top.Value));
                    break;
                }
                case PostScriptOperator.Mod:
                {
                    var dividend = (int)below.Value;
                    var divisor = (int)top.Value;
                    bool hasNoRemainder = divisor == 0 || divisor == -1;
                    below = new Operand(hasNoRemainder ? 0f : (dividend % divisor));
                    count--;
                    break;
                }
                case PostScriptOperator.Mul:
                {
                    below = new Operand(below.Value * top.Value);
                    count--;
                    break;
                }
                case PostScriptOperator.Neg:
                {
                    top = new Operand(-top.Value);
                    break;
                }
                case PostScriptOperator.Round:
                {
                    top = new Operand((float)Math.Floor(top.Value + 0.5));
                    break;
                }
                case PostScriptOperator.Sin:
                {
                    top = new Operand(MathF.Sin(top.Value * (MathF.PI / 180f)));
                    break;
                }
                case PostScriptOperator.Sqrt:
                {
                    top = new Operand(MathF.Sqrt(top.Value));
                    break;
                }
                case PostScriptOperator.Sub:
                {
                    below = new Operand(below.Value - top.Value);
                    count--;
                    break;
                }
                case PostScriptOperator.Cvi:
                case PostScriptOperator.Truncate:
                {
                    top = new Operand(MathF.Truncate(top.Value));
                    break;
                }
                case PostScriptOperator.And:
                {
                    below = (below.IsBoolean || top.IsBoolean)
                        ? new Operand(below.IsTrue && top.IsTrue)
                        : new Operand((float)((int)below.Value & (int)top.Value));
                    count--;
                    break;
                }
                case PostScriptOperator.Bitshift:
                {
                    below = new Operand(Shift((int)below.Value, (int)top.Value));
                    count--;
                    break;
                }
                case PostScriptOperator.Eq:
                {
                    below = new Operand(below.Value == top.Value);
                    count--;
                    break;
                }
                case PostScriptOperator.Ge:
                {
                    below = new Operand(below.Value >= top.Value);
                    count--;
                    break;
                }
                case PostScriptOperator.Gt:
                {
                    below = new Operand(below.Value > top.Value);
                    count--;
                    break;
                }
                case PostScriptOperator.Le:
                {
                    below = new Operand(below.Value <= top.Value);
                    count--;
                    break;
                }
                case PostScriptOperator.Lt:
                {
                    below = new Operand(below.Value < top.Value);
                    count--;
                    break;
                }
                case PostScriptOperator.Ne:
                {
                    below = new Operand(below.Value != top.Value);
                    count--;
                    break;
                }
                case PostScriptOperator.Not:
                {
                    top = (top.IsBoolean)
                        ? new Operand(!top.IsTrue)
                        : new Operand((float)~(int)top.Value);
                    break;
                }
                case PostScriptOperator.Or:
                {
                    below = (below.IsBoolean || top.IsBoolean)
                        ? new Operand(below.IsTrue || top.IsTrue)
                        : new Operand((float)((int)below.Value | (int)top.Value));
                    count--;
                    break;
                }
                case PostScriptOperator.Xor:
                {
                    below = (below.IsBoolean || top.IsBoolean)
                        ? new Operand(below.IsTrue != top.IsTrue)
                        : new Operand((float)((int)below.Value ^ (int)top.Value));
                    count--;
                    break;
                }
                case PostScriptOperator.Copy:
                {
                    var copyCount = (int)top.Value;
                    count--;

                    if (copyCount < 0 || copyCount > count || copyCount > capacity - count)
                    {
                        return null;
                    }

                    for (int i = 0; i < copyCount; i++)
                    {
                        Unsafe.Add(ref stack, count) = Unsafe.Add(ref stack, count - copyCount);
                        count++;
                    }

                    break;
                }
                case PostScriptOperator.Dup:
                {
                    if (count == capacity)
                    {
                        return null;
                    }

                    Unsafe.Add(ref stack, count) = top;
                    count++;
                    break;
                }
                case PostScriptOperator.Exch:
                {
                    Operand value = top;
                    top = below;
                    below = value;
                    break;
                }
                case PostScriptOperator.Index:
                {
                    var depth = (int)top.Value;

                    if (depth < 0 || depth >= count - 1)
                    {
                        return null;
                    }

                    top = Unsafe.Add(ref stack, count - 2 - depth);
                    break;
                }
                case PostScriptOperator.Pop:
                {
                    count--;
                    break;
                }
                case PostScriptOperator.Roll:
                {
                    var shift = (int)top.Value;
                    var rollCount = (int)below.Value;
                    count -= 2;

                    if (rollCount <= 0 || rollCount > count)
                    {
                        return null;
                    }

                    Roll(ref Unsafe.Add(ref stack, count - rollCount), rollCount, shift);
                    break;
                }
                default:
                {
                    throw new InvalidOperationException("Unknown operator: " + instruction.Operator);
                }
            }
        }

        return count;
    }

    // Number in the low half, its bits as a float, and a flag for booleans, which are 1 and 0, in the high half.
    private readonly struct Operand
    {
        private const long BooleanFlag = 1L << 32;

        private readonly long _bits;

        public Operand(float value) => _bits = Unsafe.As<float, uint>(ref value);

        public Operand(bool value)
        {
            float number = value ? 1f : 0f;
            _bits = BooleanFlag | Unsafe.As<float, uint>(ref number);
        }

        public float Value
        {
            get
            {
                var numberBits = (int)_bits;
                return Unsafe.As<int, float>(ref numberBits);
            }
        }

        public bool IsBoolean => (_bits & BooleanFlag) != 0;

        public bool IsTrue => Value != 0f;
    }
}
