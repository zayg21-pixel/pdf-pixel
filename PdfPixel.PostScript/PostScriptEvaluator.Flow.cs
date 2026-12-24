using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.PostScript;

/// <summary>
/// Flow/control operator implementations for the PostScript evaluator. Handles conditional execution
/// (if, ifelse), loop constructs (for, repeat, loop, forall), and interpreter control transfers
/// (exit, stop, stopped).
/// </summary>
public partial class PostScriptEvaluator
{
    // Execution stack limit of the PostScript Language Reference, Table B.2.
    private const int MaximumExecutionDepth = 250;

    /// <summary>
    /// Attempts to handle a flow-control operator. Covers conditional execution (if, ifelse),
    /// loop constructs (for, repeat, loop, forall), interpreter control transfers (exec, exit, stop,
    /// stopped), and bind. Returns true if the operator was recognised and handled;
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
                ExecuteObject(stack.Pop(), stack);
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
                BindOperator(stack);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Replaces the names of operators in a procedure, and in the procedures nested in it, by the operators,
    /// so that a later definition of the same name does not change the procedure.
    /// </summary>
    private void BindOperator(PostScriptOperandStack stack)
    {
        if (stack.Peek() is not IPostScriptCollection)
        {
            throw new InvalidOperationException("typecheck: bind operand is not a procedure");
        }

        Stack<PostScriptProcedure> pending = [];

        // Procedures with reduced access are left as they are.
        if (stack.Peek() is PostScriptProcedure { AccessLevel: PostScriptAccess.Normal } operand)
        {
            pending.Push(operand);
        }

        while (pending.Count > 0)
        {
            List<PostScriptToken> tokens = pending.Pop().Tokens;

            for (int i = 0; i < tokens.Count; i++)
            {
                if (tokens[i] is PostScriptExecutableName executableName)
                {
                    string name = executableName.Name.Text;

                    if (FindDictionary(name)?.Entries[name] is PostScriptBuiltInOperator builtIn)
                    {
                        tokens[i] = builtIn;
                    }
                }
                else if (tokens[i] is PostScriptProcedure { AccessLevel: PostScriptAccess.Normal } nested)
                {
                    nested.SetAccessLevel(PostScriptAccess.ReadOnly);
                    pending.Push(nested);
                }
            }
        }
    }

    private void ExitOperator()
    {
        if (_loopDepth == 0)
        {
            throw new InvalidOperationException("invalidexit: no enclosing loop to exit");
        }

        _exitRequested = true;
    }

    private void StopOperator()
    {
        if (_stoppedDepth == 0)
        {
            throw new InvalidOperationException("stop: no enclosing stopped context");
        }

        _stopRequested = true;
    }

    private void StoppedOperator(PostScriptOperandStack stack)
    {
        PostScriptToken operand = stack.Pop();
        int outerExecutionDepth = _executionDepth;
        int outerLoopDepth = _loopDepth;
        int outerStoppedDepth = _stoppedDepth;
        bool isStopped;

        // The loops around stopped cannot be exited from inside it.
        _loopDepth = 0;
        _stoppedDepth++;

        try
        {
            ExecuteObject(operand, stack);
            isStopped = _stopRequested;
        }
        catch (InvalidOperationException)
        {
            // An error executes stop.
            isStopped = true;
        }

        _executionDepth = outerExecutionDepth;
        _loopDepth = outerLoopDepth;
        _stoppedDepth = outerStoppedDepth;
        _stopRequested = false;
        _exitRequested = false;

        stack.Push(new PostScriptBoolean(isStopped));
    }

    /// <summary>
    /// Executes a procedure, an operator or an executable name; any other object is literal and is pushed back.
    /// </summary>
    private void ExecuteObject(PostScriptToken token, PostScriptOperandStack stack)
    {
        switch (token)
        {
            case PostScriptProcedure procedure:
            {
                ExecuteProcedure(procedure, stack);
                break;
            }
            case PostScriptBuiltInOperator builtIn:
            {
                ExecuteOperator(builtIn.Name.Operator, stack);
                break;
            }
            case PostScriptExecutableName executableName:
            {
                // The value of the name can be the name itself.
                EnterExecution();
                ExecuteName(executableName.Name.Text, stack);
                _executionDepth--;
                break;
            }
            default:
            {
                stack.Push(token);
                break;
            }
        }
    }

    private void ExecuteProcedure(PostScriptProcedure procedure, PostScriptOperandStack stack)
    {
        procedure.EnsureAccess(PostScriptAccessOperation.Execute);
        EnterExecution();
        EvaluateTokens(procedure.Tokens, stack);
        _executionDepth--;
    }

    private void EnterExecution()
    {
        if (_executionDepth == MaximumExecutionDepth)
        {
            throw new InvalidOperationException("execstackoverflow: procedures nested too deep");
        }

        _executionDepth++;
    }

    /// <summary>
    /// Executes the procedure of a loop once.
    /// </summary>
    /// <returns>False when the procedure ended the loop.</returns>
    private bool ExecuteIteration(PostScriptProcedure procedure, PostScriptOperandStack stack)
    {
        ExecuteProcedure(procedure, stack);
        return !_exitRequested && !_stopRequested;
    }

    private void EndLoop()
    {
        _loopDepth--;
        _exitRequested = false;
    }

    private void IfOp(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        PostScriptBoolean condition = stack.PopOfType<PostScriptBoolean>();

        if (condition.BooleanValue)
        {
            ExecuteProcedure(procedure, stack);
        }
    }

    private void IfElseOp(PostScriptOperandStack stack)
    {
        stack.Ensure(3);
        PostScriptProcedure falseProcedure = stack.PopOfType<PostScriptProcedure>();
        PostScriptProcedure trueProcedure = stack.PopOfType<PostScriptProcedure>();
        PostScriptBoolean condition = stack.PopOfType<PostScriptBoolean>();

        ExecuteProcedure((condition.BooleanValue) ? trueProcedure : falseProcedure, stack);
    }

    private void LoopOperator(PostScriptOperandStack stack)
    {
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();

        _loopDepth++;
        while (ExecuteIteration(procedure, stack))
        {
            // The procedure ends the loop.
        }

        EndLoop();
    }

    private void ForLoopOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(4);
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        PostScriptNumber limit = stack.PopOfType<PostScriptNumber>();
        PostScriptNumber increment = stack.PopOfType<PostScriptNumber>();
        PostScriptNumber initial = stack.PopOfType<PostScriptNumber>();
        if (increment.Number == 0f)
        {
            return;
        }

        bool isAscending = increment.Number > 0f;
        bool isIntegerLoop = initial is PostScriptInteger && increment is PostScriptInteger && limit is PostScriptInteger;
        PostScriptNumber current = initial;

        _loopDepth++;
        while (isAscending ? (current <= limit) : (current >= limit))
        {
            stack.Push(current);

            if (!ExecuteIteration(procedure, stack))
            {
                break;
            }

            current += increment;

            // Past the integer range is past any integer limit, which a comparison as real numbers can miss.
            if (isIntegerLoop && current is PostScriptReal)
            {
                break;
            }
        }

        EndLoop();
    }

    private void ForAllOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        PostScriptToken composite = stack.Pop();
        composite.EnsureAccess(PostScriptAccessOperation.Read);

        _loopDepth++;
        switch (composite)
        {
            case IPostScriptCollection collection:
            {
                ForAllElements(collection.Items, procedure, stack);
                break;
            }
            case PostScriptDictionary dictionary:
            {
                ForAllEntries(dictionary, procedure, stack);
                break;
            }
            case PostScriptString textString:
            {
                ForAllBytes(textString.Data, procedure, stack);
                break;
            }
            case PostScriptBinaryString binaryString:
            {
                ForAllBytes(binaryString.Data, procedure, stack);
                break;
            }
            default:
            {
                throw new InvalidOperationException("typecheck: forall operand not iterable");
            }
        }

        EndLoop();
    }

    private void ForAllElements(IReadOnlyList<PostScriptToken> elements, PostScriptProcedure procedure, PostScriptOperandStack stack)
    {
        // The procedure can replace elements, which ends an enumerator of a list.
        for (int i = 0; i < elements.Count; i++)
        {
            stack.Push(elements[i]);

            if (!ExecuteIteration(procedure, stack))
            {
                return;
            }
        }
    }

    private void ForAllEntries(PostScriptDictionary dictionary, PostScriptProcedure procedure, PostScriptOperandStack stack)
    {
        // The procedure can add entries, which ends an enumerator of a dictionary.
        foreach (KeyValuePair<string, PostScriptToken> entry in dictionary.Entries.ToArray())
        {
            stack.Push(new PostScriptLiteralName(entry.Key));
            stack.Push(entry.Value);

            if (!ExecuteIteration(procedure, stack))
            {
                return;
            }
        }
    }

    private void ForAllBytes(byte[] data, PostScriptProcedure procedure, PostScriptOperandStack stack)
    {
        foreach (byte value in data)
        {
            stack.Push(new PostScriptInteger(value));

            if (!ExecuteIteration(procedure, stack))
            {
                return;
            }
        }
    }

    private void RepeatOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        int count = stack.PopInteger();
        if (count < 0)
        {
            throw new InvalidOperationException("rangecheck: repeat count negative");
        }

        _loopDepth++;
        for (int i = 0; i < count; i++)
        {
            if (!ExecuteIteration(procedure, stack))
            {
                break;
            }
        }

        EndLoop();
    }
}
