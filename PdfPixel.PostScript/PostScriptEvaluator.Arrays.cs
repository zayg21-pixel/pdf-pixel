using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private static void LoadElementsOperator(PostScriptOperandStack stack)
    {
        PostScriptCollection array = stack.PopOfType<PostScriptCollection>();
        array.EnsureAccess(PostScriptAccessOperation.Read);

        foreach (PostScriptToken element in array.Elements)
        {
            stack.Push(element);
        }

        stack.Push(array);
    }

    private static void StoreElementsOperator(PostScriptOperandStack stack)
    {
        PostScriptCollection array = stack.PopOfType<PostScriptCollection>();
        array.EnsureAccess(PostScriptAccessOperation.Modify);

        stack.Pop(array.Length).CopyTo(array.Elements);
        stack.Push(array);
    }

    private static void PackedArrayOperator(PostScriptOperandStack stack)
    {
        int count = stack.PopNonNegativeInteger();
        PostScriptArray array = new(stack.Pop(count));

        stack.Push(array.ToPacked());
    }

    /// <summary>
    /// Returns an object read from program text as the current packing mode requires.
    /// </summary>
    private static PostScriptToken ApplyPacking(PostScriptToken token, PostScriptExecutionState state)
    {
        if (!state.ArrayPacking|| token is not PostScriptProcedure procedure)
        {
            return token;
        }

        Stack<PostScriptProcedure> pending = [];
        pending.Push(procedure);

        while (pending.Count > 0)
        {
            Span<PostScriptToken> tokens = pending.Pop().Elements;

            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i] is PostScriptProcedure nested)
                {
                    tokens[i] = nested.ToPacked();
                    pending.Push(nested);
                }
            }
        }

        return procedure.ToPacked();
    }
}
