using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;
using System;
using System.Linq;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    // systemdict and userdict, which are never removed from the dictionary stack.
    private const int PermanentDictionaryCount = 2;

    private const int InternalDictionaryKey = 1183615869;
    private const int InternalDictionaryCapacity = 100;

    private bool TryProcessCollectionOperator(PostScriptOperator operation, PostScriptOperandStack stack)
    {
        switch (operation)
        {
            case PostScriptOperator.ArrayStart:
            case PostScriptOperator.DictionaryStart:
            {
                stack.Push(PostScriptMark.Instance);
                return true;
            }
            case PostScriptOperator.ArrayEnd:
            {
                stack.Push(new PostScriptArray(stack.PopToMark()));
                return true;
            }
            case PostScriptOperator.DictionaryEnd:
            {
                DictionaryEndOperator(stack);
                return true;
            }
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
            case PostScriptOperator.Length:
            {
                LengthOperator(stack);
                return true;
            }
            case PostScriptOperator.MaxLength:
            {
                PostScriptDictionary dictionary = stack.PopOfType<PostScriptDictionary>();
                dictionary.EnsureAccess(PostScriptAccessOperation.Read);
                stack.Push(new PostScriptInteger(dictionary.Capacity));
                return true;
            }
            case PostScriptOperator.Cvx:
            {
                CvxOperator(stack);
                return true;
            }
            case PostScriptOperator.InternalDict:
            {
                if (stack.PopInteger() != InternalDictionaryKey)
                {
                    throw new InvalidOperationException("invalidaccess: wrong key of the internal dictionary");
                }

                stack.Push(_internalDict);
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
        // PostScript: <n> array creates array with length n (filled with null objects).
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
        // PostScript: <n> dict -> new dictionary with capacity n
        int capacity = stack.PopInteger();
        if (capacity < 0)
        {
            throw new InvalidOperationException("rangecheck: dictionary capacity negative");
        }

        stack.Push(new PostScriptDictionary(capacity));
    }

    private static void DictionaryEndOperator(PostScriptOperandStack stack)
    {
        if (stack.CountToMark() % 2 != 0)
        {
            throw new InvalidOperationException("rangecheck: dictionary key without a value");
        }

        PostScriptToken[] operands = stack.PopToMark();
        PostScriptDictionary dictionary = new();

        for (int i = 0; i < operands.Length; i += 2)
        {
            dictionary.SetValue(operands[i], operands[i + 1]);
        }

        stack.Push(dictionary);
    }

    /// <summary>
    /// Duplicates the top operands when the operand is their number,
    /// otherwise copies the elements of a composite object into another one of the same type.
    /// </summary>
    private static void CopyOperator(PostScriptOperandStack stack)
    {
        PostScriptToken operand = stack.Pop();

        if (operand is PostScriptInteger count)
        {
            stack.Copy(count.IntegerValue);
        }
        else
        {
            PostScriptToken source = stack.Pop();
            source.EnsureAccess(PostScriptAccessOperation.Read);
            stack.Push(CopyElements(source, operand));
        }
    }

    private static PostScriptToken CopyElements(PostScriptToken source, PostScriptToken destination)
    {
        switch (destination)
        {
            case PostScriptArray array when source is IPostScriptCollection collection:
            {
                return array.CopyFrom(collection);
            }
            case PostScriptString text when source is PostScriptString sourceText:
            {
                return text.CopyFrom(sourceText);
            }
            case PostScriptDictionary dictionary when source is PostScriptDictionary sourceDictionary:
            {
                dictionary.CopyFrom(sourceDictionary);
                return dictionary;
            }
            default:
            {
                throw new InvalidOperationException("typecheck: copy operands are not composite objects of the same type");
            }
        }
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
        // PostScript: <key> where -> <dict> true | false
        PostScriptToken key = stack.Pop();
        PostScriptDictionary? dictionary = _dictStack.FirstOrDefault(candidate => candidate.Find(key) != null);

        if (dictionary != null)
        {
            dictionary.EnsureAccess(PostScriptAccessOperation.Read);
            stack.Push(dictionary);
        }

        stack.Push(new PostScriptBoolean(dictionary != null));
    }

    private void KnownOperator(PostScriptOperandStack stack)
    {
        // PostScript: <dict> <key> known -> bool (popping reversed order)
        stack.Ensure(2);
        PostScriptToken key = stack.Pop();
        PostScriptDictionary dict = stack.PopOfType<PostScriptDictionary>();
        dict.EnsureAccess(PostScriptAccessOperation.Read);
        bool exists = dict.Find(key) != null;
        stack.Push(new PostScriptBoolean(exists));
    }

    private static void LengthOperator(PostScriptOperandStack stack)
    {
        PostScriptToken operand = stack.Pop();
        operand.EnsureAccess(PostScriptAccessOperation.Read);

        int length = operand switch
        {
            IPostScriptCollection collection => collection.Items.Count,
            PostScriptString text => text.Data.Length,
            PostScriptBinaryString binaryString => binaryString.Data.Length,
            PostScriptDictionary dictionary => dictionary.Entries.Count,
            PostScriptLiteralName literalName => literalName.Name.Length,
            PostScriptExecutableName executableName => executableName.Name.Text.Length,
            _ => throw new InvalidOperationException("typecheck: operand has no length: " + operand.GetType().Name)
        };

        stack.Push(new PostScriptInteger(length));
    }

    private void CvxOperator(PostScriptOperandStack stack)
    {
        PostScriptToken operand = stack.Pop();

        switch (operand)
        {
            case PostScriptArray array:
            {
                stack.Push(array.ToProcedure());
                break;
            }
            case PostScriptLiteralName literalName:
            {
                stack.Push(new PostScriptExecutableName(literalName.Name));
                break;
            }
            case PostScriptString:
            {
                _logger?.LogWarning("PostScript cvx is not supported on a string.");
                stack.Push(operand);
                break;
            }
            default:
            {
                // A simple object other than a name does the same whether it is literal or executable.
                stack.Push(operand);
                break;
            }
        }
    }
}
