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

    private Random _random = new();
    private int _loopDepth;
    private bool _exitRequested;
    private bool _stopRequested;
    private int _stoppedDepth;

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

        _dictStack.Push(_systemDict); // systemdict bottom
        _dictStack.Push(_userDict); // userdict top
        _loopDepth = 0;
        _exitRequested = false;
        _stopRequested = false;
        _stoppedDepth = 0;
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
            rootProc = new PostScriptProcedure(_tokens.ToList());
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

        _systemDict.Entries[name] = value;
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

        _loopDepth = 0;
        _exitRequested = false;
        _stopRequested = false;
        _stoppedDepth = 0;

        EvaluateTokens(_tokens, stack);
    }

    /// <summary>
    /// Evaluate tokens against a stack.
    /// </summary>
    private void EvaluateTokens(List<PostScriptToken> tokens, PostScriptOperandStack stack)
    {
        for (int i = 0; i < tokens.Count; i++)
        {
            if (_stopRequested && _stoppedDepth == 0)
            {
                // Hard stop outside any stopped handler: terminate evaluation early.
                break;
            }

            PostScriptToken token = tokens[i];
            switch (token)
            {
                case PostScriptNumber number:
                {
                    stack.Push(number);
                    break;
                }
                case PostScriptString textString:
                {
                    stack.Push(textString);
                    break;
                }
                case PostScriptDictionary dictionary:
                {
                    stack.Push(dictionary);
                    break;
                }
                case PostScriptBinaryString binaryString:
                {
                    stack.Push(binaryString);
                    break;
                }
                case PostScriptLiteralName literalName:
                {
                    stack.Push(literalName);
                    break;
                }
                case PostScriptArray array:
                {
                    stack.Push(array);
                    break;
                }
                case PostScriptProcedure procedure:
                {
                    stack.Push(procedure);
                    break;
                }
                case PostScriptExecutableName exec:
                {
                    ExecuteOperator(exec.Name, stack);
                    break;
                }
                case PostScriptBoolean b:
                {
                    stack.Push(b);
                    break;
                }
            }

            // Early exit propagation: if exit requested outside any loop just clear flag (defensive).
            if (_exitRequested && _loopDepth <= 0)
            {
                _exitRequested = false;
            }

            // Clear stray stop if no handler active (left set for outer abort semantics).
            if (_stopRequested && _stoppedDepth == 0)
            {
                // Intentionally left as is.
            }
        }
    }

    private bool TryLookupDict(string name, out PostScriptToken? value)
    {
        foreach (PostScriptDictionary dict in _dictStack)
        {
            if (dict.Entries.TryGetValue(name, out value))
            {
                return true;
            }
        }

        value = null;
        return false;
    }

    /// <summary>
    /// Executes an operator or looks up a defined name/procedure via the dictionary stack.
    /// </summary>
    private void ExecuteOperator(in PostScriptName name, PostScriptOperandStack stack)
    {
        if (_stopRequested && _stoppedDepth == 0)
        {
            // Hard stop: ignore further operators.
            return;
        }

        // Dictionary stack lookup (system/user and any begin-added dictionaries)
        if (TryLookupDict(name.Text, out PostScriptToken? dictValue) && dictValue != null)
        {
            if (dictValue is PostScriptProcedure dictProc)
            {
                EvaluateTokens(dictProc.Tokens, stack);
            }
            else
            {
                stack.Push(dictValue);
            }

            return;
        }

        if (TryProcessMathOperator(name.Operator, stack))
        {
            return;
        }

        if (TryProcessLogicOperator(name.Operator, stack))
        {
            return;
        }

        if (TryProcessStackOperator(name.Operator, stack))
        {
            return;
        }

        if (TryExecuteFlowControlOperator(name.Operator, stack))
        {
            return;
        }

        if (TryProcessCollectionOperator(name.Operator, stack))
        {
            return;
        }

        // File-related stub operators (currentfile, closefile, eexec)
        if (TryExecuteIOOperator(name.Operator, stack))
        {
            return;
        }

        if (TryProcessResourceOperator(name.Operator, stack))
        {
            return;
        }

        switch (name.Operator)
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
                stack.Push(new PostScriptSave());
                break;
            }
            case PostScriptOperator.Restore:
            {
                while (stack.Count > 0)
                {
                    PostScriptToken top = stack.Pop();
                    if (top is PostScriptSave)
                    {
                        break;
                    }
                    // Discard non-marker tokens above save.
                }

                // If no marker found, nothing else to do.
                break;
            }
            default:
            {
                _logger?.LogWarning("Unsupported PostScript operator/name: {Operator}", name.Text);
                // push as literal name instead
                stack.Push(new PostScriptLiteralName(name.Text));
                break;
            }
        }
    }
}
