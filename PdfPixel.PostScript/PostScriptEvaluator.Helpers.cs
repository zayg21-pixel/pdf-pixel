using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;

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
            // Some fonts make the font name read-only. A name can't be modified, so it stays as it is.
            EnsureUnsupportedResult(operand);
        }

        stack.Push(operand.WithAccess(access));
    }

    /// <summary>
    /// Accepts a literal name as an operand of any type. Throws for any other object.
    /// </summary>
    /// <remarks>
    /// Recovery case for embedded fonts, where a name should be a <c>typecheck</c> error. An unknown operator leaves
    /// its name in place of its result, so that name can be the operand of the operators that define the font.
    /// </remarks>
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
        PostScriptToken? value = state.Dictionaries.FindValue(key);

        if (value == null)
        {
            if (PostScriptDictionary.GetKey(key) is not PostScriptLiteralName name)
            {
                throw new PostScriptException(PostScriptError.Undefined, "key not found in the dictionary stack: " + key);
            }

            // Recovery case: a name without a value stands for itself, as when it is executed.
            _logger.LogWarning("Unsupported PostScript operator/name: {Operator}", name.Name);
            value = name;
        }

        state.Stack.Push(value);
    }
}
