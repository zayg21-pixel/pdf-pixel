using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private bool TryProcessCollectionOperator(PostScriptOperator operation, PostScriptOperandStack stack)
    {
        switch (operation)
        {
            // Array / object helpers
            case PostScriptOperator.Array:
            {
                CreateArray(stack);
                return true;
            }
            case PostScriptOperator.Dict:
            {
                DictOperator(stack);
                return true;
            }
            case PostScriptOperator.Def:
            {
                DefOperator(stack);
                return true;
            }
            case PostScriptOperator.Put:
            {
                SetOperator(stack); // renamed from ArrayPut to reflect generic composite put
                return true;
            }
            // Dictionary operators
            case PostScriptOperator.Begin:
            {
                    // PostScript: <dict> begin
                    PostScriptDictionary dictToken = stack.PopOfType<PostScriptDictionary>();
                dictToken.EnsureAccess(PostScriptAccessOperation.Read); // Require readable dictionary (we don't mutate here).
                _dictStack.Push(dictToken);
                return true;
            }
            case PostScriptOperator.Get:
            {
                GetOperator(stack);
                return true;
            }
            case PostScriptOperator.Where:
            {
                WhereOperator(stack);
                return true;
            }
            case PostScriptOperator.Known:
            {
                KnownOperator(stack);
                return true;
            }
            case PostScriptOperator.CurrentDict:
            {
                PostScriptDictionary top = _dictStack.Peek();
                top.EnsureAccess(PostScriptAccessOperation.Read);
                stack.Push(top);

                return true;
            }
            case PostScriptOperator.End:
            {
                _dictStack.Pop();
                return true;
            }
        }

        return false;
    }

    private void CreateArray(PostScriptOperandStack stack)
    {
        // PostScript: <n> array creates array with length n (filled with default null tokens conceptually).
        var capacity = (int)stack.PopNumber();
        if (capacity < 0)
        {
            capacity = 0;
        }

        stack.Push(new PostScriptArray(capacity));
    }

    private void SetOperator(PostScriptOperandStack stack)
    {
        // Generic PostScript put: <composite> <keyOrIndex> <value> put
        stack.Ensure(3);
        PostScriptToken value = stack.Pop();
        PostScriptToken keyOrIndex = stack.Pop();
        PostScriptToken composite = stack.Pop();

        // Directly delegate to composite; unsupported types will throw from SetValue base implementation.
        composite.SetValue(keyOrIndex, value);
    }

    private void DefOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptToken valueToken = stack.Pop();
        PostScriptLiteralName nameToken = stack.PopOfType<PostScriptLiteralName>();

        PostScriptDictionary topDict = _dictStack.Peek();
        topDict.EnsureAccess(PostScriptAccessOperation.Modify);
        topDict.Entries[nameToken.Name] = valueToken;
    }

    private void DictOperator(PostScriptOperandStack stack)
    {
        // PostScript: <n> dict -> new dictionary with max length hint n (ignored here)
        stack.PopNumber(); // size hint ignored
        stack.Push(new PostScriptDictionary());
    }

    private void GetOperator(PostScriptOperandStack stack)
    {
        // PostScript: <composite> <keyOrIndex> get
        stack.Ensure(2);
        PostScriptToken keyOrIndex = stack.Pop();
        PostScriptToken composite = stack.Pop();
        // Directly delegate; unsupported types will throw from GetValue base implementation.
        PostScriptToken value = composite.GetValue(keyOrIndex);
        stack.Push(value);
    }

    private void WhereOperator(PostScriptOperandStack stack)
    {
        // PostScript: <name> where -> <dict> true | false
        PostScriptLiteralName nameToken = stack.PopOfType<PostScriptLiteralName>(); // Spec-compliant: only literal names.
        string lookup = nameToken.Name;
        foreach (PostScriptDictionary dict in _dictStack)
        {
            dict.EnsureAccess(PostScriptAccessOperation.Read);
            if (dict.Entries.ContainsKey(lookup))
            {
                stack.Push(dict);
                stack.Push(new PostScriptBoolean(true));
                return;
            }
        }

        stack.Push(new PostScriptBoolean(false));
    }

    private void KnownOperator(PostScriptOperandStack stack)
    {
        // PostScript: <dict> <name> known -> bool (popping reversed order)
        stack.Ensure(2);
        PostScriptLiteralName nameToken = stack.PopOfType<PostScriptLiteralName>();
        PostScriptDictionary dict = stack.PopOfType<PostScriptDictionary>();
        dict.EnsureAccess(PostScriptAccessOperation.Read);
        bool exists = dict.Entries.ContainsKey(nameToken.Name);
        stack.Push(new PostScriptBoolean(exists));
    }
}
