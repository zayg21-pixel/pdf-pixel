using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokenization;
using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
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

        PostScriptString text = stack.PopReadable<PostScriptString>();
        PostScriptNumber? number = PostScriptNumberParser.Read(text.Data);

        if (number == null)
        {
            throw (PostScriptNumberParser.IsTooLarge(text.ToText().Trim()))
                ? new PostScriptException(PostScriptError.LimitCheck, "number too large: " + text)
                : new PostScriptException(PostScriptError.TypeCheck, "string is not a number: " + text);
        }

        return number;
    }

    private static float SquareRoot(float value)
    {
        if (value < 0f)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "operand is negative");
        }

        return MathF.Sqrt(value);
    }

    private static float EnsurePositive(float value)
    {
        if (value <= 0f)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "operand is not positive");
        }

        return value;
    }

    private static void EnsureResult(float result)
    {
        if (float.IsNaN(result) || float.IsInfinity(result))
        {
            throw new PostScriptException(PostScriptError.UndefinedResult, "no real number result");
        }
    }

    private static void PushReal(PostScriptOperandStack stack, float result)
    {
        EnsureResult(result);
        stack.Push(new PostScriptReal(result));
    }

    private static void IntegerDivideOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);

        int right = stack.PopInteger();
        int left = stack.PopInteger();
        int? result = PostScriptMath.Divide(left, right);

        if (result == null)
        {
            throw new PostScriptException(PostScriptError.UndefinedResult, "no integer result");
        }

        stack.Push(new PostScriptInteger(result.Value));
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
