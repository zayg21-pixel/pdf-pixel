using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    /// <summary>
    /// Handles the file operators needed for font programs. The only file is the program that is evaluated.
    /// Upstream font parsing code already splits clear / encrypted sections around the 'currentfile eexec' boundary.
    /// </summary>
    /// <param name="operation">The operator to execute.</param>
    /// <param name="state">The state of the evaluation.</param>
    /// <returns>True if the operator was recognized, otherwise false.</returns>
    private bool TryExecuteIOOperator(PostScriptOperator operation, PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;

        switch (operation)
        {
            case PostScriptOperator.CurrentFile:
            {
                stack.Push(_currentFile);
                return true;
            }
            case PostScriptOperator.CloseFile:
            {
                PostScriptToken file = stack.Pop();

                if (file is PostScriptFile)
                {
                    state.IsFileClosed = true;
                }
                else
                {
                    EnsureUnsupportedResult(file);
                }

                return true;
            }
            case PostScriptOperator.Eexec:
            {
                // The encrypted part is evaluated as a program of its own.
                PostScriptToken source = stack.Pop();

                if (source is not PostScriptFile && source is not PostScriptString)
                {
                    EnsureUnsupportedResult(source);
                }

                return true;
            }
        }

        return false;
    }
}
