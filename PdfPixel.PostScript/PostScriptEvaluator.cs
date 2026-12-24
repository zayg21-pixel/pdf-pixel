using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Compiler;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.PostScript;

/// <summary>
/// Extended PostScript evaluator supporting basic arithmetic plus limited object construction
/// (names, strings, arrays) and 'def', 'array', 'put' operators needed for Type1 font header parsing.
/// Restricted interpreter (no graphics ops, no file IO).
/// </summary>
public partial class PostScriptEvaluator
{
    private readonly List<PostScriptToken> _tokens;
    private readonly ILogger<PostScriptEvaluator> _logger;

    // Dictionary stack (system then user); executable names are resolved through this before builtins.
    private readonly Stack<PostScriptDictionary> _dictStack = [];
    private readonly PostScriptDictionary _systemDict = new();
    private readonly PostScriptDictionary _resources = new();
    private readonly PostScriptDictionary _userDict = new();
    private readonly PostScriptDictionary _internalDict = new(InternalDictionaryCapacity);

    private readonly PostScriptRandom _random = new();
    private readonly PostScriptFile _currentFile = new();

    // An error in reading the program is raised after the tokens before it are evaluated.
    private TokenizationStatus _tokenizationStatus;
    private string? _tokenizationMessage;

    /// <summary>
    /// Initializes the evaluator by tokenizing the supplied PostScript byte sequence and setting up the
    /// dictionary stack. When <paramref name="appendExec"/> is true an 'exec' operator is appended so
    /// that a top-level procedure literal is automatically executed.
    /// </summary>
    /// <param name="code">Raw PostScript source bytes to tokenize.</param>
    /// <param name="appendExec">When true, appends an 'exec' operator to execute a top-level procedure.</param>
    /// <param name="logger">Logger for diagnostic and warning output during evaluation.</param>
    public PostScriptEvaluator(in ReadOnlySpan<byte> code, bool appendExec, ILogger<PostScriptEvaluator> logger)
    {
        _logger = logger;
        _tokens = Tokenize(code);

        if (appendExec)
        {
            _tokens.Add(new PostScriptExecutableName("exec"));
        }

        foreach (string operatorName in PostScriptName.OperatorNames)
        {
            _systemDict.SetValue(operatorName, new PostScriptBuiltInOperator(operatorName));
        }

        foreach (string category in _standardCategories)
        {
            _resources.SetValue(category, new PostScriptDictionary());
        }

        _dictStack.Push(_systemDict); // systemdict bottom
        _dictStack.Push(_userDict); // userdict top
    }

    /// <summary>
    /// Compiles the root tokens (procedure) into a math-only function.
    /// Only supports operators used by PDF PostScript functions.
    /// </summary>
    /// <param name="inputCount">Number of values on the stack when the procedure starts.</param>
    /// <param name="outputCount">Number of values the procedure leaves.</param>
    /// <returns>The evaluator of the function, or null when the procedure is not a valid function.</returns>
    public PostScriptInstructionEvaluator? Compile(int inputCount, int outputCount)
    {
        // The root program should have a single procedure to execute (due to appended exec).
        // Extract the first procedure or build a synthetic one from tokens.
        PostScriptProcedure? rootProc = null;
        foreach (PostScriptToken token in _tokens)
        {
            if (token is PostScriptProcedure proc)
            {
                rootProc = proc;
                break;
            }
        }

        if (rootProc == null)
        {
            // Fallback: wrap all tokens as a procedure (common for simple streams).
            rootProc = new PostScriptProcedure(_tokens.ToArray());
        }

        PostScriptInstructionBuilder builder = new();
        if (!builder.TryAppend(rootProc))
        {
            return null;
        }

        return new PostScriptInstructionEvaluator(builder.Instructions, inputCount, outputCount, _logger);
    }

    /// <summary>
    /// Inject or override a value in the system dictionary (e.g., FontDirectory).
    /// </summary>
    public void SetSystemValue(string name, PostScriptToken? value)
    {
        if (string.IsNullOrWhiteSpace(name) || value == null)
        {
            return;
        }

        _systemDict.SetValue(name, value);
    }

    /// <summary>
    /// Evaluate the program's root tokens against a stack.
    /// </summary>
    public void EvaluateTokens(PostScriptOperandStack stack)
    {
        if (stack == null)
        {
            throw new ArgumentNullException(nameof(stack));
        }

        PostScriptExecutionState state = new(stack);

        for (int i = 0; i < _tokens.Count && !state.IsFileClosed && state.Status == PostScriptExecutionStatus.Running; i++)
        {
            EvaluateToken(_tokens[i], state);
        }

        if (state.Status == PostScriptExecutionStatus.Error)
        {
            state.Error?.Throw();
        }

        if (_tokenizationStatus == TokenizationStatus.Error && !state.IsFileClosed)
        {
            throw new InvalidOperationException(_tokenizationMessage);
        }
    }

    /// <summary>
    /// Evaluate the tokens of a procedure.
    /// </summary>
    private void EvaluateTokens(in ReadOnlySpan<PostScriptToken> tokens, PostScriptExecutionState state)
    {
        foreach (PostScriptToken token in tokens)
        {
            EvaluateToken(token, state);

            // The rest of the procedure is skipped, up to the enclosing loop or stopped context.
            if (state.Status != PostScriptExecutionStatus.Running)
            {
                return;
            }
        }
    }

    private void EvaluateToken(PostScriptToken token, PostScriptExecutionState state)
    {
        switch (token)
        {
            case PostScriptExecutableName executableName:
            {
                ExecuteName(executableName, state);
                break;
            }
            case PostScriptBuiltInOperator builtIn:
            {
                ExecuteOperator(builtIn.Name.Operator, state);
                break;
            }
            default:
            {
                // Every other object is literal here, a procedure included.
                state.Stack.Push(token);
                break;
            }
        }
    }

    /// <summary>
    /// Finds the value of a key in the topmost dictionary of the dictionary stack that holds it.
    /// </summary>
    private PostScriptToken? FindValue(PostScriptToken key)
    {
        foreach (PostScriptDictionary dictionary in _dictStack)
        {
            PostScriptToken? value = dictionary.Find(key);

            if (value != null)
            {
                return value;
            }
        }

        return null;
    }

    /// <summary>
    /// Executes the value of a name in the dictionary stack.
    /// </summary>
    private void ExecuteName(PostScriptExecutableName name, PostScriptExecutionState state)
    {
        PostScriptToken? value = FindValue(name);

        if (value == null)
        {
            // TODO: [MEDIUM] implement the missing operators that need no files or graphics.
            // Can be implemented fully:
            //   Strings: string, getinterval, putinterval, search, anchorsearch, token (on a string)
            //   Arrays: aload, astore, packedarray, setpacking, currentpacking
            //   Dictionaries: store, undef, countdictstack, dictstack, cleardictstack, globaldict, statusdict,
            //     errordict, $error
            //   Types: type, cvlit, cvx (on a string), cvn, cvs, cvrs, xcheck, rcheck, wcheck, null
            //   Fonts: findfont, undefinefont, scalefont, makefont, composefont, findencoding, ISOLatin1Encoding,
            //     GlobalFontDirectory, resourceforall
            //   Matrices: matrix, identmatrix, concatmatrix, invertmatrix, and with a matrix operand: scale, rotate, translate,
            //     transform, dtransform, itransform, idtransform
            // Can be implemented with fixed or simple answers:
            //   Memory: setglobal, currentglobal, gcheck, vmstatus, vmreclaim, setvmthreshold, defineuserobject,
            //     execuserobject, undefineuserobject, UserObjects
            //   System: version, languagelevel, product, revision, serialnumber, realtime, usertime, countexecstack,
            //     execstack, quit
            //   Output: =, ==, print, flush
            _logger?.LogWarning("Unsupported PostScript operator/name: {Operator}", name.Name.Text);
            // push as literal name instead
            state.Stack.Push(new PostScriptLiteralName(name.Name.Text));
            return;
        }

        ExecuteGuarded(value, state);
    }

    /// <summary>
    /// Executes an operator. When it fails, its operands are on the stack again.
    /// </summary>
    private void ExecuteOperator(PostScriptOperator operation, PostScriptExecutionState state)
    {
        int operandCount = state.Stack.Count;

        try
        {
            ProcessOperator(operation, state);
        }
        catch (InvalidOperationException error)
        {
            state.Stack.Restore(operandCount);
            state.Fail(error);
        }
    }

    private void ProcessOperator(PostScriptOperator operation, PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;

        if (TryProcessMathOperator(operation, stack))
        {
            return;
        }

        if (TryProcessLogicOperator(operation, stack))
        {
            return;
        }

        if (TryProcessStackOperator(operation, stack))
        {
            return;
        }

        if (TryExecuteFlowControlOperator(operation, state))
        {
            return;
        }

        if (TryProcessCollectionOperator(operation, stack))
        {
            return;
        }

        // File-related stub operators (currentfile, closefile, eexec)
        if (TryExecuteIOOperator(operation, state))
        {
            return;
        }

        if (TryProcessResourceOperator(operation, stack))
        {
            return;
        }

        switch (operation)
        {
            case PostScriptOperator.SystemDict:
            {
                stack.Push(_systemDict);
                break;
            }
            case PostScriptOperator.UserDict:
            {
                stack.Push(_userDict);
                break;
            }
            case PostScriptOperator.ReadOnly:
            {
                AccessSetOperator(stack, PostScriptAccess.ReadOnly);
                break;
            }
            case PostScriptOperator.ExecuteOnly:
            {
                AccessSetOperator(stack, PostScriptAccess.ExecuteOnly);
                break;
            }
            case PostScriptOperator.NoAccess:
            {
                AccessSetOperator(stack, PostScriptAccess.NoAccess);
                break;
            }
            case PostScriptOperator.Load:
            {
                LoadOperator(stack);
                break;
            }
            case PostScriptOperator.Save:
            {
                SaveOperator(state);
                break;
            }
            case PostScriptOperator.Restore:
            {
                RestoreOperator(state);
                break;
            }
            default:
            {
                throw new InvalidOperationException("Unknown operator: " + operation);
            }
        }
    }
}
