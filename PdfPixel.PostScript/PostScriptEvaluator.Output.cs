using PdfPixel.PostScript.Names;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private void DefineOutputProcedures()
    {
        DefineProcedure(PostScriptSystemNames.PrintText);
        DefineProcedure(PostScriptSystemNames.PrintSyntax);
        DefineProcedure(PostScriptSystemNames.Stack);
        DefineProcedure(PostScriptSystemNames.Pstack);
    }

    private void PrintOperator(PostScriptOperandStack stack)
    {
        PostScriptString text = stack.PopReadable<PostScriptString>();
        _output?.Write(text.Data);
    }

    private void PrintStack(PostScriptOperandStack stack, bool isSyntax)
    {
        PostScriptToken[] operands = stack.ToArray();

        for (int i = operands.Length - 1; i >= 0; i--)
        {
            PrintLine(operands[i], isSyntax);
        }
    }

    private void PrintLine(PostScriptToken operand, bool isSyntax)
    {
        if (_output == null)
        {
            return;
        }

        PostScriptString text;

        if (isSyntax)
        {
            text = PostScriptString.FromText(operand.ToString());
        }
        else if (operand is PostScriptString { AccessLevel: > PostScriptAccess.ReadOnly })
        {
            // Unlike cvs, printing has no access error.
            text = PostScriptString.FromText(NoTextRepresentation);
        }
        else
        {
            text = GetTextRepresentation(operand);
        }

        _output.Write(text.Data);
        _output.Write([(byte)'\n']);
    }
}
