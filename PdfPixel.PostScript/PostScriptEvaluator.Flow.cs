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
    /// <summary>
    /// Attempts to handle a flow-control operator. Covers conditional execution (if, ifelse),
    /// loop constructs (for, repeat, loop, forall), interpreter control transfers (exec, exit, stop,
    /// stopped), and bind. Returns true if the operator was recognised and handled;
    /// false if it is not a flow-control operator.
    /// </summary>
    /// <param name="operation">The PostScript operator to dispatch.</param>
    /// <param name="state">The state of the evaluation.</param>
    /// <returns>True if <paramref name="operation"/> is a flow-control operator; otherwise false.</returns>
    private bool TryExecuteFlowControlOperator(PostScriptOperator operation, PostScriptExecutionState state)
    {
        switch (operation)
        {
            case PostScriptOperator.Exec:
            {
                ExecuteObject(state.Stack.Pop(), state);
                return true;
            }
            case PostScriptOperator.If:
            {
                IfOp(state);
                return true;
            }
            case PostScriptOperator.IfElse:
            {
                IfElseOp(state);
                return true;
            }
            case PostScriptOperator.For:
            {
                ForLoopOperator(state);
                return true;
            }
            case PostScriptOperator.ForAll:
            {
                ForAllOperator(state);
                return true;
            }
            case PostScriptOperator.Repeat:
            {
                RepeatOperator(state);
                return true;
            }
            case PostScriptOperator.Loop:
            {
                LoopOperator(state);
                return true;
            }
            case PostScriptOperator.Exit:
            {
                ExitOperator(state);
                return true;
            }
            case PostScriptOperator.Stop:
            {
                StopOperator(state);
                return true;
            }
            case PostScriptOperator.Stopped:
            {
                StoppedOperator(state);
                return true;
            }
            case PostScriptOperator.Bind:
            {
                BindOperator(state.Stack);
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
            Span<PostScriptToken> tokens = pending.Pop().Tokens;

            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i] is PostScriptExecutableName executableName)
                {
                    if (FindValue(executableName) is PostScriptBuiltInOperator builtIn)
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

    private static void ExitOperator(PostScriptExecutionState state)
    {
        if (state.LoopDepth == 0)
        {
            throw new InvalidOperationException("invalidexit: no enclosing loop to exit");
        }

        state.Status = PostScriptExecutionStatus.Exit;
    }

    private static void StopOperator(PostScriptExecutionState state)
    {
        if (state.StoppedDepth == 0)
        {
            throw new InvalidOperationException("stop: no enclosing stopped context");
        }

        state.Status = PostScriptExecutionStatus.Stop;
    }

    private void StoppedOperator(PostScriptExecutionState state)
    {
        PostScriptToken operand = state.Stack.Pop();
        int outerLoopDepth = state.LoopDepth;

        // The loops around stopped cannot be exited from inside it.
        state.LoopDepth = 0;
        state.StoppedDepth++;

        ExecuteGuarded(operand, state);
        state.Stack.Push(new PostScriptBoolean(state.Status != PostScriptExecutionStatus.Running));

        state.LoopDepth = outerLoopDepth;
        state.StoppedDepth--;
        state.Resume();
    }

    /// <summary>
    /// Executes an object. An error sets the status and does not reach the caller.
    /// </summary>
    private void ExecuteGuarded(PostScriptToken token, PostScriptExecutionState state)
    {
        try
        {
            ExecuteObject(token, state);
        }
        catch (InvalidOperationException error)
        {
            state.Fail(error);
        }
    }

    /// <summary>
    /// Executes a procedure, an operator or an executable name; any other object is literal and is pushed back.
    /// </summary>
    private void ExecuteObject(PostScriptToken token, PostScriptExecutionState state)
    {
        switch (token)
        {
            case PostScriptProcedure procedure:
            {
                ExecuteProcedure(procedure, state);
                break;
            }
            case PostScriptBuiltInOperator builtIn:
            {
                ExecuteOperator(builtIn.Name.Operator, state);
                break;
            }
            case PostScriptExecutableName executableName:
            {
                // The value of the name can be the name itself.
                state.EnterExecution(executableName);
                ExecuteName(executableName, state);
                state.LeaveExecution();
                break;
            }
            default:
            {
                state.Stack.Push(token);
                break;
            }
        }
    }

    private void ExecuteProcedure(PostScriptProcedure procedure, PostScriptExecutionState state)
    {
        procedure.EnsureAccess(PostScriptAccessOperation.Execute);
        state.EnterExecution(procedure);
        EvaluateTokens(procedure.Tokens, state);
        state.LeaveExecution();
    }

    /// <summary>
    /// Executes the procedure of a loop once.
    /// </summary>
    /// <returns>False when the procedure ended the loop.</returns>
    private bool ExecuteIteration(PostScriptProcedure procedure, PostScriptExecutionState state)
    {
        ExecuteProcedure(procedure, state);
        return state.Status == PostScriptExecutionStatus.Running;
    }

    private void IfOp(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        stack.Ensure(2);
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        PostScriptBoolean condition = stack.PopOfType<PostScriptBoolean>();

        if (condition.BooleanValue)
        {
            ExecuteProcedure(procedure, state);
        }
    }

    private void IfElseOp(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        stack.Ensure(3);
        PostScriptProcedure falseProcedure = stack.PopOfType<PostScriptProcedure>();
        PostScriptProcedure trueProcedure = stack.PopOfType<PostScriptProcedure>();
        PostScriptBoolean condition = stack.PopOfType<PostScriptBoolean>();

        ExecuteProcedure((condition.BooleanValue) ? trueProcedure : falseProcedure, state);
    }

    private void LoopOperator(PostScriptExecutionState state)
    {
        PostScriptProcedure procedure = state.Stack.PopOfType<PostScriptProcedure>();

        state.LoopDepth++;
        while (ExecuteIteration(procedure, state))
        {
            // The procedure ends the loop.
        }

        state.EndLoop();
    }

    private void ForLoopOperator(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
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

        // A real increment makes every value of the control variable a real number, the first one included.
        if (increment is PostScriptReal)
        {
            current = new PostScriptReal(initial.Number);
        }

        state.LoopDepth++;
        while (isAscending ? (current <= limit) : (current >= limit))
        {
            stack.Push(current);

            if (!ExecuteIteration(procedure, state))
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

        state.EndLoop();
    }

    private void ForAllOperator(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        stack.Ensure(2);
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        PostScriptToken composite = stack.Pop();
        composite.EnsureAccess(PostScriptAccessOperation.Read);

        state.LoopDepth++;
        switch (composite)
        {
            case IPostScriptCollection collection:
            {
                ForAllElements(collection.Items, procedure, state);
                break;
            }
            case PostScriptDictionary dictionary:
            {
                ForAllEntries(dictionary, procedure, state);
                break;
            }
            case PostScriptString textString:
            {
                ForAllBytes(textString.Data, procedure, state);
                break;
            }
            case PostScriptBinaryString binaryString:
            {
                ForAllBytes(binaryString.Data, procedure, state);
                break;
            }
            default:
            {
                throw new InvalidOperationException("typecheck: forall operand not iterable");
            }
        }

        state.EndLoop();
    }

    private void ForAllElements(IReadOnlyList<PostScriptToken> elements, PostScriptProcedure procedure, PostScriptExecutionState state)
    {
        // The procedure can replace elements, which ends an enumerator of a list.
        for (int i = 0; i < elements.Count; i++)
        {
            state.Stack.Push(elements[i]);

            if (!ExecuteIteration(procedure, state))
            {
                return;
            }
        }
    }

    private void ForAllEntries(PostScriptDictionary dictionary, PostScriptProcedure procedure, PostScriptExecutionState state)
    {
        // The procedure can add entries, which ends an enumerator of a dictionary.
        foreach (KeyValuePair<PostScriptToken, PostScriptToken> entry in dictionary.Entries.ToArray())
        {
            state.Stack.Push(entry.Key);
            state.Stack.Push(entry.Value);

            if (!ExecuteIteration(procedure, state))
            {
                return;
            }
        }
    }

    private void ForAllBytes(in ReadOnlySpan<byte> data, PostScriptProcedure procedure, PostScriptExecutionState state)
    {
        foreach (byte value in data)
        {
            state.Stack.Push(new PostScriptInteger(value));

            if (!ExecuteIteration(procedure, state))
            {
                return;
            }
        }
    }

    private void RepeatOperator(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        stack.Ensure(2);
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        int count = stack.PopInteger();
        if (count < 0)
        {
            throw new InvalidOperationException("rangecheck: repeat count negative");
        }

        state.LoopDepth++;
        for (int i = 0; i < count; i++)
        {
            if (!ExecuteIteration(procedure, state))
            {
                break;
            }
        }

        state.EndLoop();
    }
}
