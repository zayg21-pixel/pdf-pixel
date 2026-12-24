using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Compiler;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokenization;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace PdfPixel.PostScript;

/// <summary>
/// Extended PostScript evaluator supporting basic arithmetic plus limited object construction
/// (names, strings, arrays) and 'def', 'array', 'put' operators needed for Type1 font header parsing.
/// Restricted interpreter (no graphics ops, no file IO).
/// </summary>
public partial class PostScriptEvaluator
{
    private readonly ILogger<PostScriptEvaluator> _logger;
    private readonly PostScriptExecutionState _state;

    private readonly PostScriptDictionary _systemDict = new();
    private readonly PostScriptDictionary _resources = new();

    // The values of errordict and $error.
    private readonly PostScriptDictionary _errorHandlers = new();
    private readonly PostScriptDictionary _errorRecord = new();

    private readonly PostScriptRandom _random = new();
    private readonly PostScriptFile _currentFile = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    /// <summary>
    /// Initializes the evaluator.
    /// </summary>
    /// <param name="logger">Logger for diagnostic and warning output during evaluation.</param>
    public PostScriptEvaluator(ILogger<PostScriptEvaluator> logger)
    {
        _logger = logger;

        PostScriptDictionary globalDictionary = new();
        globalDictionary.SharedValue.IsGlobal = true;
        PostScriptDictionary userDictionary = new();
        PostScriptDictionary internalDictionary = new(InternalDictionaryCapacity);
        _state = new PostScriptExecutionState(_systemDict, globalDictionary, userDictionary, internalDictionary, CreateUserParameters(), _resources);

        foreach (string operatorName in PostScriptName.OperatorNames)
        {
            _systemDict.SetValue(operatorName, new PostScriptBuiltInOperator(operatorName));
        }

        _systemDict.SetValue("true", new PostScriptBoolean(true));
        _systemDict.SetValue("false", new PostScriptBoolean(false));
        _systemDict.SetValue("null", PostScriptNull.Instance);

        _systemDict.SetValue("systemdict", _systemDict);
        _systemDict.SetValue("globaldict", globalDictionary);
        _systemDict.SetValue("shareddict", globalDictionary);
        _systemDict.SetValue("userdict", userDictionary);
        _systemDict.SetValue("statusdict", new PostScriptDictionary());

        DefineSystemValues();
        DefineErrorDictionaries();

        foreach (string category in _standardCategories)
        {
            _resources.SetValue(category, new PostScriptDictionary());
        }
    }

    /// <summary>
    /// Gets the operands the evaluated programs have left.
    /// </summary>
    internal PostScriptOperandStack OperandStack => _state.Stack;

    /// <summary>
    /// Compiles a PDF PostScript function, a program that is a single procedure.
    /// Only supports the operators of these functions.
    /// </summary>
    /// <param name="code">The program text.</param>
    /// <param name="inputCount">Number of values on the stack when the procedure starts.</param>
    /// <param name="outputCount">Number of values the procedure leaves.</param>
    /// <param name="logger">Logger of the function.</param>
    /// <returns>The evaluator of the function, or null when the program is not a valid function.</returns>
    public static PostScriptInstructionEvaluator? Compile(in ReadOnlySpan<byte> code, int inputCount, int outputCount, ILogger logger)
    {
        PostScriptTokenizer tokenizer = new(logger);
        PostScriptProcedure? procedure = tokenizer.Tokenize(code).OfType<PostScriptProcedure>().FirstOrDefault();
        PostScriptInstructionBuilder builder = new();

        if (procedure == null || !builder.TryAppend(procedure))
        {
            return null;
        }

        return new PostScriptInstructionEvaluator(builder.Instructions, inputCount, outputCount, logger);
    }

    /// <summary>
    /// Inject or override a value in the system dictionary (e.g., FontDirectory).
    /// Throws after a program is evaluated.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value; null is ignored.</param>
    /// <param name="isGlobal">Whether a composite value is in global memory: programs can then store it in global objects,
    /// and it can hold only global and simple objects itself.</param>
    public void SetSystemValue(string name, PostScriptToken? value, bool isGlobal)
    {
        if (string.IsNullOrWhiteSpace(name) || value == null)
        {
            return;
        }

        if (value is PostScriptComposite composite)
        {
            composite.SharedValue.IsGlobal = isGlobal;
        }

        _systemDict.SetValue(name, value);
    }

    /// <summary>
    /// Evaluates a program. It continues with the operands and definitions the programs before it have left.
    /// </summary>
    /// <param name="code">The program text.</param>
    /// <exception cref="PostScriptException">The program failed outside a stopped context.</exception>
    public void Evaluate(in ReadOnlySpan<byte> code)
    {
        PostScriptTokenizer tokenizer = new(_logger);
        List<PostScriptToken> tokens = tokenizer.Tokenize(code);

        // Programs only read the system dictionary. It is global, though some dictionaries it holds are local.
        _systemDict.WithAccess(PostScriptAccess.ReadOnly);
        _systemDict.SharedValue.IsGlobal = true;
        _state.StartProgram();

        for (int i = 0; i < tokens.Count && !_state.IsFileClosed && _state.Status == PostScriptExecutionStatus.Running; i++)
        {
            EvaluateReadObject(tokens[i], _state);
        }

        if (!_state.IsFileClosed)
        {
            HandleTokenizationError(tokenizer, _currentFile, _state);
        }

        if (_state.Status == PostScriptExecutionStatus.Stop)
        {
            if (_state.Error != null)
            {
                throw _state.Error;
            }

            _logger.LogWarning("PostScript program ended by a stop operator without an enclosing stopped context.");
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
            case PostScriptProcedure:
            {
                // A procedure in a program is an operand, it is executed only by name or by an operator.
                state.Stack.Push(token);
                break;
            }
            default:
            {
                ExecuteObject(token, state);
                break;
            }
        }
    }

    /// <summary>
    /// Executes the value of a name in the dictionary stack.
    /// </summary>
    private void ExecuteName(PostScriptExecutableName name, PostScriptExecutionState state)
    {
        PostScriptToken? value = state.Dictionaries.FindValue(name);

        if (value == null)
        {
            // TODO: [MEDIUM] implement the missing operators that need no graphics.
            // Can be implemented fully:
            //   Files: readstring, readhexstring, readline, read, and token on a file;
            //     eexec that decrypts and runs the rest of the file; file, filter, run, status, bytesavailable,
            //     fileposition, setfileposition, resetfile, flushfile, write, writestring, writehexstring,
            //     deletefile, renamefile, filenameforall
            //   Binary objects: printobject, writeobject, setobjectformat, currentobjectformat, defineusername
            //   Tokenizer: remove the RD and -| special case once readstring works
            //   Fonts: findfont, undefinefont, scalefont, makefont, composefont, findencoding, ISOLatin1Encoding,
            //     GlobalFontDirectory, resourceforall
            //   Matrices: matrix, identmatrix, concatmatrix, invertmatrix, and with a matrix operand: scale, rotate, translate,
            //     transform, dtransform, itransform, idtransform
            // Can be implemented with fixed or simple answers:
            //   System: setsystemparams, currentsystemparams, setdevparams, currentdevparams, start, startjob, serverdict,
            //     executive, echo, prompt
            //   Font cache: cachestatus, setcachelimit, setcacheparams, currentcacheparams, ucachestatus, setucacheparams
            //   Output: =, ==, print, flush
            _logger.LogWarning("Unsupported PostScript operator/name: {Operator}", name.Name.Text);
            // push as literal name instead
            state.Stack.Push(new PostScriptLiteralName(name.Name.Text));
            return;
        }

        ExecuteObject(value, state);
    }
}
