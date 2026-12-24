using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private bool TryProcessMathOperator(PostScriptOperator operation, PostScriptOperandStack stack)
    {
        switch (operation)
        {
            case PostScriptOperator.Add:
            {
                BinaryNumeric(stack, (a, b) => a + b);
                return true;
            }
            case PostScriptOperator.Sub:
            {
                BinaryNumeric(stack, (a, b) => a - b);
                return true;
            }
            case PostScriptOperator.Mul:
            {
                BinaryNumeric(stack, (a, b) => a * b);
                return true;
            }
            case PostScriptOperator.Div:
            {
                BinaryNumeric(stack, (a, b) => a / b);
                return true;
            }
            case PostScriptOperator.Idiv:
            {
                BinaryInteger(stack, PostScriptMath.Divide);
                return true;
            }
            case PostScriptOperator.Bitshift:
            {
                stack.Ensure(2);
                int shift = stack.PopInteger();
                int value = stack.PopInteger();
                stack.Push(new PostScriptInteger(PostScriptMath.Shift(value, shift)));
                return true;
            }
            case PostScriptOperator.Cvi:
            {
                stack.Push(new PostScriptInteger((int)PopNumberOrString(stack)));
                return true;
            }
            case PostScriptOperator.Cvr:
            {
                stack.Push(new PostScriptReal(PopNumberOrString(stack).Number));
                return true;
            }
            case PostScriptOperator.Srand:
            {
                _random.SetSeed(stack.PopInteger());
                return true;
            }
            case PostScriptOperator.Rrand:
            {
                stack.Push(new PostScriptInteger(_random.State));
                return true;
            }
            case PostScriptOperator.Rand:
            {
                stack.Push(new PostScriptInteger(_random.Next()));
                return true;
            }
            case PostScriptOperator.Mod:
            {
                BinaryNumeric(stack, (a, b) => a % b);
                return true;
            }
            case PostScriptOperator.Abs:
            {
                UnaryNumeric(stack, PostScriptMath.Absolute, MathF.Abs);
                return true;
            }
            case PostScriptOperator.Neg:
            {
                stack.Push(-stack.PopOfType<PostScriptNumber>());
                return true;
            }
            case PostScriptOperator.Sqrt:
            {
                UnaryReal(stack, MathF.Sqrt);
                return true;
            }
            case PostScriptOperator.Sin:
            {
                UnaryReal(stack, a => MathF.Sin(a * MathF.PI / 180f));
                return true;
            }
            case PostScriptOperator.Cos:
            {
                UnaryReal(stack, a => MathF.Cos(a * MathF.PI / 180f));
                return true;
            }
            case PostScriptOperator.Exp:
            {
                BinaryReal(stack, MathF.Pow);
                return true;
            }
            case PostScriptOperator.Ln:
            {
                UnaryReal(stack, MathF.Log);
                return true;
            }
            case PostScriptOperator.Log:
            {
                UnaryReal(stack, MathF.Log10);
                return true;
            }
            case PostScriptOperator.Floor:
            {
                UnaryNumeric(stack, a => a, MathF.Floor);
                return true;
            }
            case PostScriptOperator.Ceiling:
            {
                UnaryNumeric(stack, a => a, MathF.Ceiling);
                return true;
            }
            case PostScriptOperator.Round:
            {
                UnaryNumeric(stack, a => a, PostScriptMath.Round);
                return true;
            }
            case PostScriptOperator.Truncate:
            {
                UnaryNumeric(stack, a => a, MathF.Truncate);
                return true;
            }
            case PostScriptOperator.Min:
            {
                BinaryNumeric(stack, (a, b) => (a <= b) ? a : b);
                return true;
            }
            case PostScriptOperator.Max:
            {
                BinaryNumeric(stack, (a, b) => (a >= b) ? a : b);
                return true;
            }
            case PostScriptOperator.Atan:
            {
                BinaryReal(stack, ArcTangent);
                return true;
            }
        }

        return false;
    }

    private static float ArcTangent(float numerator, float denominator)
    {
        if (numerator == 0f && denominator == 0f)
        {
            return float.NaN;
        }

        return ((MathF.Atan2(numerator, denominator) * 180f / MathF.PI) + 360f) % 360f;
    }

    private static PostScriptNumber PopNumberOrString(PostScriptOperandStack stack)
    {
        if (stack.Peek() is not PostScriptString)
        {
            return stack.PopOfType<PostScriptNumber>();
        }

        PostScriptString text = stack.PopOfType<PostScriptString>();
        text.EnsureAccess(PostScriptAccessOperation.Read);

        return ReadNumber(text.Data) ?? throw new InvalidOperationException("typecheck: string is not a number");
    }

    private static void PushReal(PostScriptOperandStack stack, float result)
    {
        if (float.IsNaN(result) || float.IsInfinity(result))
        {
            throw new InvalidOperationException("undefinedresult: no real number result");
        }

        stack.Push(new PostScriptReal(result));
    }

    private static void BinaryNumeric(PostScriptOperandStack stack, Func<PostScriptNumber, PostScriptNumber, PostScriptNumber> operation)
    {
        stack.Ensure(2);

        PostScriptNumber right = stack.PopOfType<PostScriptNumber>();
        PostScriptNumber left = stack.PopOfType<PostScriptNumber>();
        PostScriptNumber result = operation(left, right);

        if (result is PostScriptReal real)
        {
            PushReal(stack, real.Number);
        }
        else
        {
            stack.Push(result);
        }
    }

    private static void BinaryInteger(PostScriptOperandStack stack, Func<int, int, int?> operation)
    {
        stack.Ensure(2);

        int right = stack.PopInteger();
        int left = stack.PopInteger();
        int? result = operation(left, right);

        if (result == null)
        {
            throw new InvalidOperationException("undefinedresult: no integer result");
        }

        stack.Push(new PostScriptInteger(result.Value));
    }

    private static void BinaryReal(PostScriptOperandStack stack, Func<float, float, float> operation)
    {
        stack.Ensure(2);

        float right = stack.PopNumber();
        float left = stack.PopNumber();
        PushReal(stack, operation(left, right));
    }

    // An integer operation gives null when its result is outside the integer range; the result is then a real number.
    private static void UnaryNumeric(PostScriptOperandStack stack, Func<int, int?> integerOperation, Func<float, float> realOperation)
    {
        PostScriptNumber number = stack.PopOfType<PostScriptNumber>();
        int? integerResult = null;

        if (number is PostScriptInteger integer)
        {
            integerResult = integerOperation(integer.IntegerValue);
        }

        if (integerResult != null)
        {
            stack.Push(new PostScriptInteger(integerResult.Value));
        }
        else
        {
            stack.Push(new PostScriptReal(realOperation(number.Number)));
        }
    }

    private static void UnaryReal(PostScriptOperandStack stack, Func<float, float> operation)
    {
        float value = stack.PopNumber();
        PushReal(stack, operation(value));
    }
}
