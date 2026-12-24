using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;

namespace PdfPixel.PostScript;

/// <summary>
/// Helper method implementations for operator execution (extracted from main evaluator for clarity).
/// </summary>
public partial class PostScriptEvaluator
{
    private void AccessSetOperator(PostScriptOperandStack stack, PostScriptAccess access)
    {
        PostScriptToken top = stack.Peek();

        if (top is PostScriptComposite || top is PostScriptFile)
        {
            top.SetAccessLevel(access);
        }
        else
        {
            EnsureUnsupportedResult(top);
        }
    }

    /// <summary>
    /// Accepts a literal name as an operand of any type: an operator that is not supported leaves its name in place
    /// of its result. Throws for any other object.
    /// </summary>
    private void EnsureUnsupportedResult(PostScriptToken operand)
    {
        if (operand is not PostScriptLiteralName name)
        {
            throw new InvalidOperationException("typecheck: operand type not expected: " + operand.GetType().Name);
        }

        _logger?.LogWarning("PostScript name used as an operand of another type: {Name}", name.Name);
    }

    private void LoadOperator(PostScriptOperandStack stack)
    {
        PostScriptToken key = stack.Pop();
        PostScriptToken? value = FindValue(key);

        if (value == null)
        {
            if (PostScriptDictionary.GetKey(key) is not PostScriptLiteralName name)
            {
                throw new InvalidOperationException("undefined: key not found in the dictionary stack");
            }

            // The name can be an operator that is not supported, so it stands for itself, as when it is executed.
            _logger?.LogWarning("Unsupported PostScript operator/name: {Operator}", name.Name);
            value = name;
        }

        stack.Push(value);
    }

    private void SaveOperator(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        PostScriptSave save = new();
        save.Add(_resources);
        save.Add(_internalDict);

        foreach (PostScriptDictionary dictionary in _dictStack)
        {
            save.Add(dictionary);
        }

        foreach (PostScriptToken token in state.ExecutionStack)
        {
            save.Add(token);
        }

        for (int i = 0; i < stack.Count; i++)
        {
            save.Add(stack[i]);
        }

        state.Saves.Add(save);
        stack.Push(save);
    }

    private void RestoreOperator(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        List<PostScriptSave> saves = state.Saves;
        PostScriptSave save = stack.PopOfType<PostScriptSave>();
        int saveIndex = saves.IndexOf(save);

        if (saveIndex < 0)
        {
            throw new InvalidOperationException("invalidrestore: save object is not valid any more");
        }

        for (int i = 0; i < stack.Count; i++)
        {
            EnsureNotNewer(stack[i], saves, saveIndex);
        }

        foreach (PostScriptDictionary dictionary in _dictStack)
        {
            EnsureNotNewer(dictionary, saves, saveIndex);
        }

        foreach (PostScriptToken token in state.ExecutionStack)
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
            throw new InvalidOperationException("invalidrestore: a stack holds an object newer than the save object");
        }
    }
}
