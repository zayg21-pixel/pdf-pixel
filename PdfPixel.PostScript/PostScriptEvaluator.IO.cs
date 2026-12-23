using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    /// <summary>
    /// Handles file-related operators needed for font headers. Currently provides no-op stubs only.
    /// Upstream font parsing code already splits clear / encrypted sections around the 'currentfile eexec' boundary.
    /// Implementations here intentionally avoid real stream I/O.
    /// </summary>
    /// <param name="operation">The operator to execute.</param>
    /// <param name="stack">Operand stack.</param>
    /// <returns>True if the operator was recognized (even if it was a no-op), otherwise false.</returns>
    public bool TryExecuteIOOperator(PostScriptOperator operation, PostScriptOperandStack stack)
    {
        switch (operation)
        {
            case PostScriptOperator.CurrentFile:
            {
                // no op, no real file handling;
                return true;
            }
            case PostScriptOperator.CloseFile:
            {
                // no op, no real file handling;
                return true;
            }
            case PostScriptOperator.Eexec:
            {
                // Stub: encryption boundary already handled externally. No-op here.
                return true;
            }
        }

        return false;
    }
}
