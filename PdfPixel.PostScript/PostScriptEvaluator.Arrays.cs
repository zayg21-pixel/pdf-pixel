using PdfPixel.PostScript.Stacks;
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
    /// Stores objects into the array on the stack and replaces it by the part of it that holds them.
    /// </summary>
    private static void StoreObjects(PostScriptOperandStack stack, PostScriptToken[] objects)
    {
        PostScriptCollection array = stack.PopOfType<PostScriptCollection>();
        array.EnsureAccess(PostScriptAccessOperation.Modify);
        PostScriptSequence part = array.GetInterval(0, objects.Length);

        objects.CopyTo(array.Elements);
        stack.Push(part);
    }

    /// <summary>
    /// Returns an object read from program text as the current packing mode requires.
    /// </summary>
    private static PostScriptToken ApplyPacking(PostScriptToken token, PostScriptExecutionState state)
    {
        if (!state.ArrayPacking || token is not PostScriptProcedure procedure)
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
