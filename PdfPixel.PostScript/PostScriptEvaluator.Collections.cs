using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    // systemdict and userdict, which are never removed from the dictionary stack.
    private const int PermanentDictionaryCount = 2;

    private const int InternalDictionaryKey = 1183615869;
    private const int InternalDictionaryCapacity = 100;

    private static void PutOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(3);
        PostScriptToken value = stack.Pop();
        PostScriptToken keyOrIndex = stack.Pop();
        PostScriptToken composite = stack.Pop();

        composite.SetValue(keyOrIndex, value);
    }

    private static void GetOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptToken keyOrIndex = stack.Pop();
        PostScriptToken composite = stack.Pop();

        stack.Push(composite.GetValue(keyOrIndex));
    }

    private static void DefOperator(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        stack.Ensure(2);
        PostScriptToken value = stack.Pop();
        PostScriptToken key = stack.Pop();

        state.Dictionaries.Peek().SetValue(key, value);
    }

    private static void EndOperator(PostScriptExecutionState state)
    {
        if (state.Dictionaries.Count == PermanentDictionaryCount)
        {
            throw new InvalidOperationException("dictstackunderflow: end without begin");
        }

        state.Dictionaries.Pop();
    }

    private void InternalDictOperator(PostScriptOperandStack stack)
    {
        if (stack.PopInteger() != InternalDictionaryKey)
        {
            throw new InvalidOperationException("invalidaccess: wrong key of the internal dictionary");
        }

        stack.Push(_internalDict);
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
            case PostScriptArray array when source is PostScriptCollection collection:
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

    private static void WhereOperator(PostScriptExecutionState state)
    {
        PostScriptDictionary? dictionary = state.FindDictionary(state.Stack.Pop());

        if (dictionary != null)
        {
            dictionary.EnsureAccess(PostScriptAccessOperation.Read);
            state.Stack.Push(dictionary);
        }

        state.Stack.Push(new PostScriptBoolean(dictionary != null));
    }

    private static void KnownOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptToken key = stack.Pop();
        PostScriptDictionary dictionary = stack.PopOfType<PostScriptDictionary>();
        dictionary.EnsureAccess(PostScriptAccessOperation.Read);

        stack.Push(new PostScriptBoolean(dictionary.Find(key) != null));
    }

    private static void LengthOperator(PostScriptOperandStack stack)
    {
        PostScriptToken operand = stack.Pop();
        operand.EnsureAccess(PostScriptAccessOperation.Read);

        int length = operand switch
        {
            PostScriptCollection collection => collection.Elements.Length,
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
                _logger.LogWarning("PostScript cvx is not supported on a string.");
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
