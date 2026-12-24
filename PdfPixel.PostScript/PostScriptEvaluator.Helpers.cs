using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;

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
            // The name can be an operator that is not supported, so it stands for itself, as when it is executed.
            _logger?.LogWarning("Unsupported PostScript operator/name: {Operator}", key);
            stack.Push(new PostScriptLiteralName(key));
            return;
        }

        stack.Push(dictionary.Entries[key]);
    }
}
