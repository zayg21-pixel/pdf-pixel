using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokenization;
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
    /// Replaces the names of operators in a procedure, and in the procedures nested in it, by the operators,
    /// so that a later definition of the same name does not change the procedure.
    /// </summary>
    private static void BindOperator(PostScriptExecutionState state)
    {
        PostScriptToken operand = state.Stack.Peek();

        if (operand is not PostScriptCollection)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "bind operand is not a procedure");
        }

        Stack<PostScriptProcedure> pending = [];

        if (operand is PostScriptProcedure procedure && CanBind(procedure))
        {
            pending.Push(procedure);
        }

        while (pending.Count > 0)
        {
            Span<PostScriptToken> tokens = pending.Pop().Elements;

            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i] is PostScriptExecutableName executableName)
                {
                    if (state.Dictionaries.FindValue(executableName) is PostScriptBuiltInOperator builtIn)
                    {
                        tokens[i] = builtIn;
                    }
                }
                else if (tokens[i] is PostScriptProcedure nested && CanBind(nested))
                {
                    tokens[i] = nested.WithAccess(PostScriptAccess.ReadOnly);
                    pending.Push(nested);
                }
            }
        }
    }

    /// <summary>
    /// Returns whether bind changes a procedure. The access of packed arrays does not matter.
    /// </summary>
    private static bool CanBind(PostScriptProcedure procedure) => procedure.IsPacked || procedure.AccessLevel == PostScriptAccess.Normal;

    private static void ExitOperator(PostScriptExecutionState state)
    {
        if (state.LoopDepth == 0)
        {
            throw new PostScriptException(PostScriptError.InvalidExit, "no enclosing loop to exit");
        }

        state.Status = PostScriptExecutionStatus.Exit;
    }

    private void StoppedOperator(PostScriptExecutionState state)
    {
        PostScriptToken operand = state.Stack.Pop();
        int outerLoopDepth = state.LoopDepth;
        PostScriptException? outerError = state.Error;

        // The loops around stopped cannot be exited from inside it.
        state.LoopDepth = 0;
        state.Error = null;

        ExecuteObject(operand, state);
        bool isStopped = state.Status == PostScriptExecutionStatus.Stop;

        if (state.Error != null)
        {
            _logger.LogDebug(state.Error, "PostScript error handled by a stopped operator.");
        }

        state.LoopDepth = outerLoopDepth;
        state.Error = outerError;

        if (state.Status != PostScriptExecutionStatus.Quit)
        {
            state.Status = PostScriptExecutionStatus.Running;
            state.Stack.Push(new PostScriptBoolean(isStopped));
        }
    }

    /// <summary>
    /// Executes an object. When it fails, its operands are on the stack again and the handler of the error is executed.
    /// </summary>
    private void ExecuteObject(PostScriptToken token, PostScriptExecutionState state)
    {
        int operandCount = state.Stack.Count;
        int executedCount = state.ExecutedObjects.Count;
        int loopDepth = state.LoopDepth;
        PostScriptException? error = null;

        try
        {
            ProcessObject(token, state);
        }
        catch (PostScriptException exception)
        {
            error = exception;
        }

        if (error != null)
        {
            state.Stack.Restore(operandCount);
            state.ExecutedObjects.Unwind(executedCount);
            state.LoopDepth = loopDepth;
            HandleError(error, token, state);
        }
    }

    /// <summary>
    /// Executes an object. A literal object, and an object of a type for which executing means nothing, is pushed.
    /// </summary>
    private void ProcessObject(PostScriptToken token, PostScriptExecutionState state)
    {
        switch (token)
        {
            case PostScriptProcedure procedure:
            {
                ExecuteProcedure(procedure, state);
                break;
            }
            case PostScriptBuiltInOperator { IsExecutable: true } builtIn:
            {
                ExecuteOperator(builtIn.Name.Operator, state);
                break;
            }
            case PostScriptString { IsExecutable: true } text:
            {
                ExecuteString(text, state);
                break;
            }
            case PostScriptNull { IsExecutable: true }:
            {
                break;
            }
            case PostScriptExecutableName executableName:
            {
                // The value of the name can be the name itself.
                state.ExecutedObjects.Push(executableName);
                ExecuteName(executableName, state);
                state.ExecutedObjects.Pop();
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
        state.ExecutedObjects.Push(procedure);
        EvaluateTokens(procedure.Elements, state);
        state.ExecutedObjects.Pop();
    }

    private void ExecuteString(PostScriptString text, PostScriptExecutionState state)
    {
        text.EnsureAccess(PostScriptAccessOperation.Execute);
        state.ExecutedObjects.Push(text);

        PostScriptTokenizer tokenizer = new(_logger);
        PostScriptToken? token;
        int position = 0;

        do
        {
            token = tokenizer.ReadObject(text.Data, ref position);

            if (token != null)
            {
                EvaluateReadObject(token, state);
            }
        }
        while (token != null && state.Status == PostScriptExecutionStatus.Running);

        HandleTokenizationError(tokenizer, text, state);

        state.ExecutedObjects.Pop();
    }

    private void EvaluateReadObject(PostScriptToken token, PostScriptExecutionState state)
    {
        PostScriptToken completedToken;

        try
        {
            completedToken = CompleteReadObject(token, state);
        }
        catch (PostScriptException error)
        {
            HandleError(error, error.Command ?? token, state);
            return;
        }

        EvaluateToken(completedToken, state);
    }

    /// <summary>
    /// Completes an object of program text with what depends on the state in which the program reaches it:
    /// the values of immediately evaluated names, the packing of procedures and the memory of composite objects.
    /// </summary>
    private static PostScriptToken CompleteReadObject(PostScriptToken token, PostScriptExecutionState state)
    {
        Stack<PostScriptProcedure> pending = [];
        PostScriptToken completedToken = CompleteReadElement(token, pending, state);

        while (pending.Count > 0)
        {
            PostScriptProcedure procedure = pending.Pop();
            Span<PostScriptToken> elements = procedure.Elements;

            for (int i = 0; i < elements.Length; i++)
            {
                PostScriptToken element = CompleteReadElement(elements[i], pending, state);
                procedure.EnsureCanHold(element);
                elements[i] = element;
            }
        }

        return completedToken;
    }

    /// <summary>
    /// Completes an object without the elements of a procedure, which it adds to the pending ones.
    /// </summary>
    private static PostScriptToken CompleteReadElement(PostScriptToken token, Stack<PostScriptProcedure> pending, PostScriptExecutionState state)
    {
        switch (token)
        {
            case PostScriptImmediateName name:
            {
                return FindImmediateValue(name, state);
            }
            case PostScriptProcedure procedure:
            {
                pending.Push(state.Allocate(procedure));
                return (state.ArrayPacking) ? procedure.ToPacked() : procedure;
            }
            case PostScriptComposite composite:
            {
                return state.Allocate(composite);
            }
            default:
            {
                return token;
            }
        }
    }

    private static PostScriptToken FindImmediateValue(PostScriptImmediateName name, PostScriptExecutionState state)
    {
        PostScriptToken? value = state.Dictionaries.FindValue(name.Name);

        if (value == null)
        {
            throw new PostScriptException(PostScriptError.Undefined, "immediately evaluated name without a value") { Command = name.Name };
        }

        return value;
    }

    /// <summary>
    /// Executes the procedure of a loop once.
    /// </summary>
    /// <returns>False when the procedure ended the loop.</returns>
    private bool ExecuteIteration(PostScriptProcedure procedure, PostScriptExecutionState state)
    {
        ExecuteObject(procedure, state);
        return state.Status == PostScriptExecutionStatus.Running;
    }

    private static PostScriptProcedure PopExecutableProcedure(PostScriptOperandStack stack)
    {
        PostScriptProcedure procedure = stack.PopOfType<PostScriptProcedure>();
        procedure.EnsureAccess(PostScriptAccessOperation.Execute);

        return procedure;
    }

    private void IfOperator(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        stack.Ensure(2);
        PostScriptProcedure procedure = PopExecutableProcedure(stack);
        PostScriptBoolean condition = stack.PopOfType<PostScriptBoolean>();

        if (condition.BooleanValue)
        {
            ExecuteObject(procedure, state);
        }
    }

    private void IfElseOperator(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        stack.Ensure(3);
        PostScriptProcedure falseProcedure = PopExecutableProcedure(stack);
        PostScriptProcedure trueProcedure = PopExecutableProcedure(stack);
        PostScriptBoolean condition = stack.PopOfType<PostScriptBoolean>();

        ExecuteObject((condition.BooleanValue) ? trueProcedure : falseProcedure, state);
    }

    private void LoopOperator(PostScriptExecutionState state)
    {
        PostScriptProcedure procedure = PopExecutableProcedure(state.Stack);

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
        PostScriptProcedure procedure = PopExecutableProcedure(stack);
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
        PostScriptProcedure procedure = PopExecutableProcedure(stack);
        PostScriptToken composite = stack.PopReadable<PostScriptToken>();

        state.LoopDepth++;
        switch (composite)
        {
            case PostScriptCollection collection:
            {
                ForAllElements(collection.Elements, procedure, state);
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
                throw new PostScriptException(PostScriptError.TypeCheck, "forall operand not iterable: " + composite);
            }
        }

        state.EndLoop();
    }

    private void ForAllElements(in ReadOnlySpan<PostScriptToken> elements, PostScriptProcedure procedure, PostScriptExecutionState state)
    {
        foreach (PostScriptToken element in elements)
        {
            state.Stack.Push(element);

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
        PostScriptProcedure procedure = PopExecutableProcedure(stack);
        int count = stack.PopNonNegativeInteger();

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
