using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;

namespace PdfPixel.PostScript;

/// <summary>
/// Flow/control operator implementations for the PostScript evaluator. Handles conditional execution
/// (if, ifelse), loop constructs (for, repeat, loop, forall), and interpreter control transfers
/// (exit, stop, stopped).
/// </summary>
public partial class PostScriptEvaluator
{
    /// <summary>
    /// Attempts to handle a flow-control operator. Covers conditional execution (if, ifelse),
    /// loop constructs (for, repeat, loop, forall), interpreter control transfers (exec, exit, stop,
    /// stopped), and the bind optimization stub. Returns true if the operator was recognised and handled;
    /// false if it is not a flow-control operator.
    /// </summary>
    /// <param name="operation">The PostScript operator to dispatch.</param>
    /// <param name="stack">The operand stack used by the current evaluation context.</param>
    /// <returns>True if <paramref name="operation"/> is a flow-control operator; otherwise false.</returns>
    public bool TryExecuteFlowControlOperator(PostScriptOperator operation, PostScriptOperandStack stack)
    {
        if (stack == null)
        {
            throw new ArgumentNullException(nameof(stack));
        }

        switch (operation)
        {
            case PostScriptOperator.Exec:
            {
                ExecProc(stack);
                return true;
            }
            case PostScriptOperator.If:
            {
                IfOp(stack);
                return true;
            }
            case PostScriptOperator.IfElse:
            {
                IfElseOp(stack);
                return true;
            }
            case PostScriptOperator.For:
            {
                ForLoopOperator(stack);
                return true;
            }
            case PostScriptOperator.ForAll:
            {
                ForAllOperator(stack);
                return true;
            }
            case PostScriptOperator.Repeat:
            {
                RepeatOperator(stack);
                return true;
            }
            case PostScriptOperator.Loop:
            {
                LoopOperator(stack);
                return true;
            }
            case PostScriptOperator.Exit:
            {
                ExitOperator();
                return true;
            }
            case PostScriptOperator.Stop:
            {
                StopOperator();
                return true;
            }
            case PostScriptOperator.Stopped:
            {
                StoppedOperator(stack);
                return true;
            }
            case PostScriptOperator.Bind:
            {
                // bind replaces executable operator names within a procedure with direct references to
                // those operators, so later redefinitions of the same names no longer affect the procedure.
                // Names are always resolved dynamically here instead, so a redefined operator would be
                // picked up where real PostScript would keep the original. This only matters for inputs
                // that redefine built-in operator names, which does not occur in Type1 font or
                // PDF function PostScript in practice.
                // TODO: [LOW] implement bind's early-binding semantics, can be found in fit11-talk.pdf
                return true;
            }
        }

        return false;
    }

    private void ExitOperator()
    {
        if (_loopDepth <=0)
        {
            throw new System.InvalidOperationException("exit: no active loop to exit");
        }

        _exitRequested = true;
    }

    private void StopOperator()
    {
        // 'stop' signals an early termination; if inside a 'stopped' handler it is captured, else hard-aborts evaluation.
        _stopRequested = true;
        if (_stoppedDepth <=0)
        {
            // Outside stopped context: throw for visibility but retain flag so outer dispatch halts.
            throw new System.InvalidOperationException("stop: no active stopped context");
        }
    }

    private void StoppedOperator(PostScriptOperandStack stack)
    {
        // stopped expects: <proc> stopped ; executes proc and pushes true if a stop occurred, else false.
        stack.Ensure(1);
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        procedure.EnsureAccess(PostScriptAccessOperation.Execute);
        int previousStoppedDepth = _stoppedDepth;
        bool previousStopFlag = _stopRequested;
        _stoppedDepth++;
        _stopRequested = false; // clear for inner scope
        EvaluateTokens(procedure.Tokens, stack);
        bool didStop = _stopRequested;
        // Restore outer state
        _stopRequested = previousStopFlag;
        _stoppedDepth = previousStoppedDepth;
        stack.Push(new PostScriptBoolean(didStop));
    }

    private void LoopOperator(PostScriptOperandStack stack)
    {
        // loop expects a single procedure operand: proc loop
        stack.Ensure(1);
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        procedure.EnsureAccess(PostScriptAccessOperation.Execute);
        _loopDepth++;
        while (!_exitRequested && !_stopRequested)
        {

            EvaluateTokens(procedure.Tokens, stack);
        }

        _loopDepth--;
        if (_loopDepth ==0 && _exitRequested)
        {
            _exitRequested = false;
        }
    }

    private void ExecProc(PostScriptOperandStack stack)
    {
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        procedure.EnsureAccess(PostScriptAccessOperation.Execute);
        foreach (PostScriptToken inner in procedure.Tokens)
        {
            if (inner is PostScriptExecutableName exec)
            {
                ExecuteOperator(exec.Name, stack);
            }
            else
            {
                stack.Push(inner);
            }

            if (_exitRequested && _loopDepth <=0)
            {
                _exitRequested = false;
            }

            if (_stopRequested && _stoppedDepth <=0)
            {
                // Hard stop outside handler: cease early.
                break;
            }
        }
    }

    private bool PopCondition(PostScriptOperandStack stack)
    {
        PostScriptToken token = stack.Pop();
        return token switch
        {
            PostScriptBoolean b => b.BooleanValue,
            PostScriptNumber n => n.Number !=0f,
            _ => false
        };
    }

    private void IfOp(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        bool condition = PopCondition(stack);
        if (!condition)
        {
            return;
        }

        procedure.EnsureAccess(PostScriptAccessOperation.Execute);
        foreach (PostScriptToken inner in procedure.Tokens)
        {
            if (inner is PostScriptExecutableName exec)
            {
                ExecuteOperator(exec.Name, stack);
            }
            else
            {
                stack.Push(inner);
            }

            if (_exitRequested && _loopDepth <=0)
            {
                _exitRequested = false;
            }

            if (_stopRequested && _stoppedDepth <=0)
            {
                break;
            }
        }
    }

    private void IfElseOp(PostScriptOperandStack stack)
    {
        stack.Ensure(3);
        PostScriptProcedure falseProcedure = stack.PopOfType<PostScriptProcedure>();
        PostScriptProcedure trueProcedure = stack.PopOfType<PostScriptProcedure>();
        bool condition = PopCondition(stack);
        PostScriptProcedure chosen = condition ? trueProcedure : falseProcedure;
        chosen.EnsureAccess(PostScriptAccessOperation.Execute);
        foreach (PostScriptToken inner in chosen.Tokens)
        {
            if (inner is PostScriptExecutableName exec)
            {
                ExecuteOperator(exec.Name, stack);
            }
            else
            {
                stack.Push(inner);
            }

            if (_exitRequested && _loopDepth <=0)
            {
                _exitRequested = false;
            }

            if (_stopRequested && _stoppedDepth <=0)
            {
                break;
            }
        }
    }

    private void ForLoopOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(4);
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        PostScriptNumber limit = stack.PopOfType<PostScriptNumber>();
        PostScriptNumber increment = stack.PopOfType<PostScriptNumber>();
        PostScriptNumber initial = stack.PopOfType<PostScriptNumber>();
        procedure.EnsureAccess(PostScriptAccessOperation.Execute);
        float startValue = initial.Number;
        float stepValue = increment.Number;
        float endValue = limit.Number;
        if (stepValue ==0f)
        {
            return;
        }

        _loopDepth++;
        if (stepValue >0f)
        {
            for (float current = startValue; current <= endValue; current += stepValue)
            {
                if (_exitRequested || _stopRequested)
                {
                    break;
                }

                stack.Push(new PostScriptNumber(current));
                EvaluateTokens(procedure.Tokens, stack);
            }
        }
        else
        {
            for (float current = startValue; current >= endValue; current += stepValue)
            {
                if (_exitRequested || _stopRequested)
                {
                    break;
                }

                stack.Push(new PostScriptNumber(current));
                EvaluateTokens(procedure.Tokens, stack);
            }
        }

        _loopDepth--;
        if (_loopDepth ==0 && _exitRequested)
        {
            _exitRequested = false;
        }
    }

    private void ForAllOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        PostScriptToken composite = stack.Pop();
        procedure.EnsureAccess(PostScriptAccessOperation.Execute);
        _loopDepth++;
        switch (composite)
        {
            case PostScriptArray array:
            {
                foreach (PostScriptToken element in array.Elements)
                {
                    if (_exitRequested || _stopRequested)
                    {
                        break;
                    }

                    stack.Push(element);
                    EvaluateTokens(procedure.Tokens, stack);
                }

                break;
            }
            case PostScriptDictionary dict:
            {
                foreach (KeyValuePair<string, PostScriptToken> kvp in dict.Entries)
                {
                    if (_exitRequested || _stopRequested)
                    {
                        break;
                    }

                    stack.Push(new PostScriptLiteralName(kvp.Key));
                    stack.Push(kvp.Value);
                    EvaluateTokens(procedure.Tokens, stack);
                }

                break;
            }
            case PostScriptString str:
            {
                for (int i =0; i < str.Data.Length; i++)
                {
                    if (_exitRequested || _stopRequested)
                    {
                        break;
                    }

                    int code = str.Data[i];
                    stack.Push(new PostScriptNumber(code));
                    EvaluateTokens(procedure.Tokens, stack);
                }

                break;
            }
            case PostScriptBinaryString bin:
            {
                byte[] data = bin.Data;
                for (int i =0; i < data.Length; i++)
                {
                    if (_exitRequested || _stopRequested)
                    {
                        break;
                    }

                    stack.Push(new PostScriptNumber(data[i]));
                    EvaluateTokens(procedure.Tokens, stack);
                }

                break;
            }
            default:
            {
                _loopDepth--;
                throw new System.InvalidOperationException("typecheck: forall operand not iterable");
            }
        }

        _loopDepth--;
        if (_loopDepth ==0 && _exitRequested)
        {
            _exitRequested = false;
        }
    }

    private void RepeatOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        PostScriptNumber countToken = stack.PopOfType<PostScriptNumber>();
        var count = (int)countToken.Number;
        if (count <0)
        {
            throw new System.InvalidOperationException("rangecheck: repeat count negative");
        }

        procedure.EnsureAccess(PostScriptAccessOperation.Execute);
        _loopDepth++;
        for (int i =0; i < count; i++)
        {
            if (_exitRequested || _stopRequested)
            {
                break;
            }

            EvaluateTokens(procedure.Tokens, stack);
        }

        _loopDepth--;
        if (_loopDepth ==0 && _exitRequested)
        {
            _exitRequested = false;
        }
    }
}
