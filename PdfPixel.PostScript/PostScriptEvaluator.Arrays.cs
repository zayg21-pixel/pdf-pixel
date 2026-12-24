using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;
using System;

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
}
