using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;
using System.Collections.Generic;

namespace PdfPixel.PostScript;

/// <summary>
/// Helper method implementations for operator execution (extracted from main evaluator for clarity).
/// </summary>
public partial class PostScriptEvaluator
{
    private void ReduceAccess(PostScriptOperandStack stack, PostScriptAccess access)
    {
        PostScriptToken operand = stack.Pop();

        if (operand is not PostScriptComposite && operand is not PostScriptFile)
        {
            EnsureUnsupportedResult(operand);
        }

        stack.Push(operand.WithAccess(access));
    }

    /// <summary>
    /// Accepts a literal name as an operand of any type: an operator that is not supported leaves its name in place
    /// of its result. Throws for any other object.
    /// </summary>
    private void EnsureUnsupportedResult(PostScriptToken operand)
    {
        if (operand is not PostScriptLiteralName name)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "operand type not expected: " + operand);
        }

        _logger.LogWarning("PostScript name used as an operand of another type: {Name}", name.Name);
    }

    private void LoadOperator(PostScriptExecutionState state)
    {
        PostScriptToken key = state.Stack.Pop();
        PostScriptToken? value = state.FindValue(key);

        if (value == null)
        {
            if (PostScriptDictionary.GetKey(key) is not PostScriptLiteralName name)
            {
                throw new PostScriptException(PostScriptError.Undefined, "key not found in the dictionary stack: " + key);
            }

            // The name can be an operator that is not supported, so it stands for itself, as when it is executed.
            _logger.LogWarning("Unsupported PostScript operator/name: {Operator}", name.Name);
            value = name;
        }

        state.Stack.Push(value);
    }

    private void SaveOperator(PostScriptExecutionState state)
    {
        PostScriptSave save = new();
        save.Add(_resources);
        save.Add(_internalDict);

        foreach (PostScriptToken token in state.GetStackObjects())
        {
            save.Add(token);
        }

        state.Saves.Add(save);
        state.Stack.Push(save);
    }

    private static void RestoreOperator(PostScriptExecutionState state)
    {
        List<PostScriptSave> saves = state.Saves;
        PostScriptSave save = state.Stack.PopOfType<PostScriptSave>();
        int saveIndex = saves.IndexOf(save);

        if (saveIndex < 0)
        {
            throw new PostScriptException(PostScriptError.InvalidRestore, "save object is not valid any more");
        }

        foreach (PostScriptToken token in state.GetStackObjects())
        {
            EnsureNotNewer(token, saves, saveIndex);
        }

        save.Restore();
        saves.RemoveRange(saveIndex, saves.Count - saveIndex);
    }

    private static void EnsureNotNewer(PostScriptToken token, List<PostScriptSave> saves, int saveIndex)
    {
        bool isNewer = (token is PostScriptSave save)
            ? saves.IndexOf(save) >= saveIndex
            : !saves[saveIndex].Contains(token);

        if (isNewer)
        {
            throw new PostScriptException(PostScriptError.InvalidRestore, "a stack holds an object newer than the save object: " + token);
        }
    }
}
