using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private const int InternalDictionaryKey = 1183615869;
    private const int InternalDictionaryCapacity = 100;

    // Limit of arrays and strings in the PostScript Language Reference, Table B.1.
    private const int MaximumLength = 65535;

    private static int PopLength(PostScriptOperandStack stack)
    {
        int length = stack.PopNonNegativeInteger();
        if (length > MaximumLength)
        {
            throw new PostScriptException(PostScriptError.LimitCheck, "array or string too long");
        }

        return length;
    }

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

    /// <summary>
    /// Replaces the value of a key in the topmost dictionary that holds it, or defines it in the current one.
    /// </summary>
    private static void StoreOperator(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        stack.Ensure(2);
        PostScriptToken value = stack.Pop();
        PostScriptToken key = stack.Pop();
        PostScriptDictionary dictionary = state.Dictionaries.FindDictionary(key) ?? state.Dictionaries.Peek();

        dictionary.SetValue(key, value);
    }

    private static void UndefOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptToken key = stack.Pop();
        PostScriptDictionary dictionary = stack.PopOfType<PostScriptDictionary>();

        dictionary.Remove(key);
    }

    private static void InternalDictOperator(PostScriptExecutionState state)
    {
        if (state.Stack.PopInteger() != InternalDictionaryKey)
        {
            throw new PostScriptException(PostScriptError.InvalidAccess, "wrong key of the internal dictionary");
        }

        state.Stack.Push(state.InternalDictionary);
    }

    private static void DictionaryEndOperator(PostScriptOperandStack stack)
    {
        if (stack.CountToMark() % 2 != 0)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "dictionary key without a value");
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
            case PostScriptSequence sequence when source is PostScriptSequence sourceSequence:
            {
                return sequence.CopyFrom(sourceSequence);
            }
            case PostScriptDictionary dictionary when source is PostScriptDictionary sourceDictionary:
            {
                dictionary.CopyFrom(sourceDictionary);
                return dictionary;
            }
            default:
            {
                throw new PostScriptException(PostScriptError.TypeCheck, "copy operands are not composite objects of the same type: " + source + ", " + destination);
            }
        }
    }

    private static void WhereOperator(PostScriptExecutionState state)
    {
        PostScriptDictionary? dictionary = state.Dictionaries.FindDictionary(state.Stack.Pop());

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
            PostScriptSequence sequence => sequence.Length,
            PostScriptBinaryString binaryString => binaryString.Data.Length,
            PostScriptDictionary dictionary => dictionary.Entries.Count,
            PostScriptLiteralName literalName => literalName.Name.Length,
            PostScriptExecutableName executableName => executableName.Name.Text.Length,
            _ => throw new PostScriptException(PostScriptError.TypeCheck, "operand has no length: " + operand)
        };

        stack.Push(new PostScriptInteger(length));
    }
}
