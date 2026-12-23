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
                BinaryNumeric(stack, (a, b) => MathF.Truncate(a / b));
                return true;
            }
            case PostScriptOperator.Bitshift:
            {
                BinaryNumeric(stack, (a, b) => (b < 0) ? ((int)a >> -(int)b) : ((int)a << (int)b));
                return true;
            }
            case PostScriptOperator.Cvi:
            {
                UnaryNumeric(stack, a => (int)a);
                return true;
            }
            case PostScriptOperator.Cvr:
            {
                UnaryNumeric(stack, a => a);
                return true;
            }
            case PostScriptOperator.Srand:
            {
                float seed = stack.PopNumber();
                _random = new Random((int)seed);
                return true;
            }
            case PostScriptOperator.Rand:
            {
                var value = (float)_random.NextDouble();
                stack.Push(new PostScriptNumber(value));
                return true;
            }
            case PostScriptOperator.Mod:
            {
                BinaryNumeric(stack, (a, b) => (b == 0f) ? 0f : (a % b));
                return true;
            }
            case PostScriptOperator.Abs:
            {
                UnaryNumeric(stack, MathF.Abs);
                return true;
            }
            case PostScriptOperator.Neg:
            {
                UnaryNumeric(stack, a => -a);
                return true;
            }
            case PostScriptOperator.Sqrt:
            {
                UnaryNumeric(stack, MathF.Sqrt);
                return true;
            }
            case PostScriptOperator.Sin:
            {
                UnaryNumeric(stack, a => MathF.Sin(a * MathF.PI / 180f));
                return true;
            }
            case PostScriptOperator.Cos:
            {
                UnaryNumeric(stack, a => MathF.Cos(a * MathF.PI / 180f));
                return true;
            }
            case PostScriptOperator.Exp:
            {
                BinaryNumeric(stack, MathF.Pow);
                return true;
            }
            case PostScriptOperator.Ln:
            {
                UnaryNumeric(stack, MathF.Log);
                return true;
            }
            case PostScriptOperator.Log:
            {
                UnaryNumeric(stack, MathF.Log10);
                return true;
            }
            case PostScriptOperator.Floor:
            {
                UnaryNumeric(stack, MathF.Floor);
                return true;
            }
            case PostScriptOperator.Ceiling:
            {
                UnaryNumeric(stack, MathF.Ceiling);
                return true;
            }
            case PostScriptOperator.Round:
            {
                UnaryNumeric(stack, a => (float)Math.Floor(a + 0.5));
                return true;
            }
            case PostScriptOperator.Truncate:
            {
                UnaryNumeric(stack, MathF.Truncate);
                return true;
            }
            case PostScriptOperator.Min:
            {
                BinaryNumeric(stack, MathF.Min);
                return true;
            }
            case PostScriptOperator.Max:
            {
                BinaryNumeric(stack, MathF.Max);
                return true;
            }
            case PostScriptOperator.Atan:
            {
                BinaryNumeric(stack, (y, x) => ((MathF.Atan2(y, x) * 180f / MathF.PI) + 360) % 360);
                return true;
            }
        }

        return false;
    }

    private void BinaryNumeric(PostScriptOperandStack stack, Func<float, float, float> operation)
    {
        stack.Ensure(2);

        float right = stack.PopNumber();
        float left = stack.PopNumber();
        stack.Push(new PostScriptNumber(operation(left, right)));
    }

    private void UnaryNumeric(PostScriptOperandStack stack, Func<float, float> operation)
    {
        float value = stack.PopNumber();
        float result = operation(value);
        stack.Push(new PostScriptNumber(result));
    }
}
