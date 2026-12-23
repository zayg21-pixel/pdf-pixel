using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript;

/// <summary>
/// Partial implementation of the <see cref="PostScriptEvaluator"/> focused on operand stack manipulation
/// operators (dup, exch, pop, roll, index, copy, clear) plus marker and diagnostic helpers
/// (mark, count, counttomark, cleartomark, stack, pstack). These operators provide core stack
/// semantics required by restricted PostScript execution for PDF Type1 font programs and
/// calculator functions while intentionally limiting introspection and side effects.
/// </summary>
public partial class PostScriptEvaluator
{
    private bool TryProcessStackOperator(PostScriptOperator operation, PostScriptOperandStack stack)
    {
        switch (operation)
        {
            // Stack manipulation
            case PostScriptOperator.Dup:
            {
                stack.Duplicate();
                return true;
            }
            case PostScriptOperator.Exch:
            {
                stack.Exchange();
                return true;
            }
            case PostScriptOperator.Pop:
            {
                stack.Pop();
                return true;
            }
            case PostScriptOperator.Roll:
            {
                stack.Ensure(2);
                var shift = (int)stack.PopNumber();
                var count = (int)stack.PopNumber();
                stack.Roll(count, shift);
                return true;
            }
            case PostScriptOperator.Index:
            {
                stack.Index((int)stack.PopNumber());
                return true;
            }
            case PostScriptOperator.Copy:
            {
                stack.Copy((int)stack.PopNumber());
                return true;
            }
            case PostScriptOperator.Clear:
            {
                stack.Clear();
                return true;
            }
            case PostScriptOperator.Mark:
            {
                stack.Push(PostScriptMark.Instance);
                return true;
            }
            case PostScriptOperator.Count:
            {
                stack.Push(new PostScriptNumber(stack.Count));
                return true;
            }
            case PostScriptOperator.CountToMark:
            {
                stack.Push(new PostScriptNumber(stack.CountToMark()));
                return true;
            }
            case PostScriptOperator.ClearToMark:
            {
                stack.ClearToMark();
                return true;
            }
            case PostScriptOperator.Stack:
            {
                // Debug: logs only count (no enumeration to avoid exposing executeonly contents by reference).
                _logger?.LogInformation("PostScript stack operator invoked. Count={Count}", stack.Count);
                return true;
            }
            case PostScriptOperator.Pstack:
            {
                // Debug: logs only count (full dump omitted intentionally).
                _logger?.LogInformation("PostScript pstack operator invoked. Count={Count}", stack.Count);
                return true;
            }
        }

        return false;
    }
}
