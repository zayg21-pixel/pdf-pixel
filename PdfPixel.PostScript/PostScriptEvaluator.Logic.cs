using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private bool TryProcessLogicOperator(PostScriptOperator operation, PostScriptOperandStack stack)
    {
        switch (operation)
        {
            case PostScriptOperator.True:
            {
                stack.Push(new PostScriptBoolean(true));
                return true;
            }
            case PostScriptOperator.False:
            {
                stack.Push(new PostScriptBoolean(false));
                return true;
            }
            case PostScriptOperator.Eq:
            {
                BinaryRelational(stack, (l, r) => l == r);
                return true;
            }
            case PostScriptOperator.Ne:
            {
                BinaryRelational(stack, (l, r) => l != r);
                return true;
            }
            case PostScriptOperator.Gt:
            {
                BinaryRelational(stack, (l, r) => l > r);
                return true;
            }
            case PostScriptOperator.Ge:
            {
                BinaryRelational(stack, (l, r) => l >= r);
                return true;
            }
            case PostScriptOperator.Lt:
            {
                BinaryRelational(stack, (l, r) => l < r);
                return true;
            }
            case PostScriptOperator.Le:
            {
                BinaryRelational(stack, (l, r) => l <= r);
                return true;
            }
            case PostScriptOperator.And:
            {
                BinaryLogical(stack, (a, b) => a & b);
                return true;
            }
            case PostScriptOperator.Or:
            {
                BinaryLogical(stack, (a, b) => a | b);
                return true;
            }
            case PostScriptOperator.Xor:
            {
                BinaryLogical(stack, (a, b) => a ^ b);
                return true;
            }
            case PostScriptOperator.Not:
            {
                UnaryLogical(stack);
                return true;
            }
        }

        return false;
    }

    private static void UnaryLogical(PostScriptOperandStack stack)
    {
        PostScriptToken operand = stack.Pop();
        stack.Push(!operand);
    }

    private void BinaryLogical(PostScriptOperandStack stack, Func<PostScriptToken, PostScriptToken, PostScriptToken> predicate)
    {
        stack.Ensure(2);
        PostScriptToken right = stack.Pop();
        PostScriptToken left = stack.Pop();

        stack.Push(predicate(left, right));
    }

    private void BinaryRelational(PostScriptOperandStack stack, Func<PostScriptToken, PostScriptToken, bool> predicate)
    {
        stack.Ensure(2);
        PostScriptToken right = stack.Pop();
        PostScriptToken left = stack.Pop();
        bool result = predicate(left, right);
        stack.Push(new PostScriptBoolean(result));
    }
}
