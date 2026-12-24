using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    // systemdict and userdict, which are never removed from the dictionary stack.
    private const int PermanentDictionaryCount = 2;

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
                if (_dictStack.Count == PermanentDictionaryCount)
                {
                    throw new InvalidOperationException("dictstackunderflow: end without begin");
                }

                _dictStack.Pop();
                return true;
            }
        }

        return false;
    }

    private void CreateArray(PostScriptOperandStack stack)
    {
        // PostScript: <n> array creates array with length n (filled with default null tokens conceptually).
        int capacity = stack.PopInteger();
        if (capacity < 0)
        {
            throw new InvalidOperationException("rangecheck: array length negative");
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
        PostScriptToken keyToken = stack.Pop();

        _dictStack.Peek().SetValue(keyToken, valueToken);
    }

    private void DictOperator(PostScriptOperandStack stack)
    {
        // PostScript: <n> dict -> new dictionary with max length hint n (ignored here)
        stack.PopInteger(); // size hint ignored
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
        PostScriptDictionary? dictionary = FindDictionary(PostScriptDictionary.GetKey(stack.Pop()));

        if (dictionary != null)
        {
            dictionary.EnsureAccess(PostScriptAccessOperation.Read);
            stack.Push(dictionary);
        }

        stack.Push(new PostScriptBoolean(dictionary != null));
    }

    private void KnownOperator(PostScriptOperandStack stack)
    {
        // PostScript: <dict> <name> known -> bool (popping reversed order)
        stack.Ensure(2);
        string key = PostScriptDictionary.GetKey(stack.Pop());
        PostScriptDictionary dict = stack.PopOfType<PostScriptDictionary>();
        dict.EnsureAccess(PostScriptAccessOperation.Read);
        bool exists = dict.Entries.ContainsKey(key);
        stack.Push(new PostScriptBoolean(exists));
    }
}
