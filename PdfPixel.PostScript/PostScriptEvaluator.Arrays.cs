using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private static void LoadElementsOperator(PostScriptOperandStack stack)
    {
        PostScriptCollection array = stack.PopReadable<PostScriptCollection>();

        foreach (PostScriptToken element in array.Elements)
        {
            stack.Push(element);
        }

        stack.Push(array);
    }

    private static void StoreElementsOperator(PostScriptOperandStack stack)
    {
        PostScriptCollection array = stack.PopOfType<PostScriptCollection>();
        array.SetElements(stack.Pop(array.Length));
        stack.Push(array);
    }

    private static void PackedArrayOperator(PostScriptExecutionState state)
    {
        int count = state.Stack.PopNonNegativeInteger();
        PostScriptToken[] elements = state.Stack.Pop(count);

        state.Stack.Push(CreateArray(elements, state).ToPacked());
    }

    private static PostScriptArray CreateArray(PostScriptToken[] elements, PostScriptExecutionState state)
    {
        PostScriptArray array = state.Allocate(new PostScriptArray(elements.Length));
        array.SetElements(elements);

        return array;
    }

    /// <summary>
    /// Stores objects into the array on the stack and replaces it by the part of it that holds them.
    /// </summary>
    private static void StoreObjects(PostScriptOperandStack stack, PostScriptToken[] objects)
    {
        PostScriptCollection array = stack.PopOfType<PostScriptCollection>();
        PostScriptSequence part = array.GetInterval(0, objects.Length);

        array.SetElements(objects);
        stack.Push(part);
    }
}
