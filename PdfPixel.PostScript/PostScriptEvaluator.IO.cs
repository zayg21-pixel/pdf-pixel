using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript;

// File operators needed for font programs. The only file is the program that is evaluated.
public partial class PostScriptEvaluator
{
    private void CloseFileOperator(PostScriptExecutionState state)
    {
        PostScriptToken file = state.Stack.Pop();

        if (file is PostScriptFile)
        {
            state.IsFileClosed = true;
        }
        else
        {
            EnsureUnsupportedResult(file);
        }
    }

    // The encrypted part is evaluated as a program of its own.
    private void EexecOperator(PostScriptOperandStack stack)
    {
        PostScriptToken source = stack.Pop();

        if (source is not PostScriptFile && source is not PostScriptString)
        {
            EnsureUnsupportedResult(source);
        }
    }
}
