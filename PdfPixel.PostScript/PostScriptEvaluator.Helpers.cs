using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

/// <summary>
/// Helper method implementations for operator execution (extracted from main evaluator for clarity).
/// </summary>
public partial class PostScriptEvaluator
{
    private void AccessSetOperator(PostScriptOperandStack stack, PostScriptAccess access)
    {
        PostScriptToken top = stack.Pop();
        top.SetAccessLevel(access);
        stack.Push(top);
    }

    private void LoadOperator(PostScriptOperandStack stack)
    {
        string key = PostScriptDictionary.GetKey(stack.Pop());
        PostScriptDictionary? dictionary = FindDictionary(key);

        if (dictionary == null)
        {
            throw new InvalidOperationException("undefined: " + key);
        }

        stack.Push(dictionary.Entries[key]);
    }
}
