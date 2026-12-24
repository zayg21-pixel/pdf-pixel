using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private static void BinaryLogical(PostScriptOperandStack stack, Func<PostScriptToken, PostScriptToken, PostScriptToken> operation)
    {
        stack.Ensure(2);
        PostScriptToken right = stack.Pop();
        PostScriptToken left = stack.Pop();

        stack.Push(operation(left, right));
    }

    private static void BinaryRelational(PostScriptOperandStack stack, Func<PostScriptToken, PostScriptToken, bool> predicate)
        => BinaryLogical(stack, (left, right) => new PostScriptBoolean(predicate(left, right)));
}
