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
        PostScriptToken nameToken = stack.Pop();
        string? lookupName = null;
        if (nameToken is PostScriptLiteralName litName)
        {
            lookupName = litName.Name;
        }
        else if (nameToken is PostScriptExecutableName execName)
        {
            lookupName = execName.Name.Text;
        }

        if (lookupName == null)
        {
            stack.Push(nameToken);
            return;
        }

        if (TryLookupDict(lookupName, out PostScriptToken? valueToken) && valueToken != null)
        {
            if (valueToken is PostScriptDictionary d && d.AccessLevel == PostScriptAccess.NoAccess)
            {
                // Cannot load from noaccess dictionary.
                stack.Push(nameToken);
                return;
            }

            stack.Push(valueToken);
        }
        else
        {
            stack.Push(nameToken);
        }
    }
}
