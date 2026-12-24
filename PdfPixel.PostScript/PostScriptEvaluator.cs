using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Compiler;
using PdfPixel.PostScript.Names;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokenization;
using PdfPixel.PostScript.Tokens;
using System;
using System.Diagnostics;

namespace PdfPixel.PostScript;

/// <summary>
/// Extended PostScript evaluator supporting basic arithmetic plus limited object construction
/// (names, strings, arrays) and 'def', 'array', 'put' operators needed for Type1 font header parsing.
/// Restricted interpreter (no graphics ops, no file IO).
/// </summary>
public partial class PostScriptEvaluator
{
    private readonly ILogger<PostScriptEvaluator> _logger;
    private readonly IPostScriptOutput? _output;
    private readonly PostScriptExecutionState _state;

    private readonly PostScriptDictionary _systemDict = new();

    // The values of errordict and $error.
    private readonly PostScriptDictionary _errorHandlers = new();
    private readonly PostScriptDictionary _errorRecord = new();

    private readonly PostScriptRandom _random = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    /// <summary>
    /// Initializes the evaluator.
    /// </summary>
    /// <param name="logger">Logger for diagnostic and warning output during evaluation.</param>
    /// <param name="output">Receives what the programs print, or null to discard it.</param>
    public PostScriptEvaluator(ILogger<PostScriptEvaluator> logger, IPostScriptOutput? output = null)
    {
        _logger = logger;
        _output = output;

        PostScriptDictionary globalDictionary = new();
        globalDictionary.SharedValue.IsGlobal = true;
        PostScriptDictionary userDictionary = new();
        PostScriptDictionary internalDictionary = new(InternalDictionaryCapacity);
        _state = new PostScriptExecutionState(_systemDict, globalDictionary, userDictionary, internalDictionary, CreateUserParameters());

        foreach (PostScriptOperator operation in PostScriptName.Operators)
        {
            PostScriptBuiltInOperator builtIn = new(operation);
            _systemDict.SetValue(builtIn.Name.Text, builtIn);
        }

        _systemDict.SetValue(PostScriptSystemNames.True, new PostScriptBoolean(true));
        _systemDict.SetValue(PostScriptSystemNames.False, new PostScriptBoolean(false));
        _systemDict.SetValue(PostScriptSystemNames.Null, PostScriptNull.Instance);

        _systemDict.SetValue(PostScriptSystemNames.SystemDictionary, _systemDict);
        _systemDict.SetValue(PostScriptSystemNames.GlobalDictionary, globalDictionary);
        _systemDict.SetValue(PostScriptSystemNames.SharedDictionary, globalDictionary);
        _systemDict.SetValue(PostScriptSystemNames.UserDictionary, userDictionary);
        _systemDict.SetValue(PostScriptSystemNames.StatusDictionary, new PostScriptDictionary());

        DefineSystemValues();
        DefineErrorDictionaries();
        DefineFontValues();
        DefineOutputProcedures();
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
        PostScriptInstructionBuilder builder = new();
        int position = 0;
        PostScriptToken? token = tokenizer.ReadObject(code, ref position);

        while (token != null && token is not PostScriptProcedure)
        {
            token = tokenizer.ReadObject(code, ref position);
        }

        if (token is not PostScriptProcedure procedure || !builder.TryAppend(procedure))
        {
            return null;
        }

        return new PostScriptInstructionEvaluator(builder.Instructions, inputCount, outputCount, logger);
    }

    /// <summary>
    /// Evaluates a program from the current position of its file, up to the end unless the program ends earlier.
    /// It continues with the operands and definitions the programs before it have left.
    /// </summary>
    /// <param name="file">The file of the program.</param>
    /// <exception cref="PostScriptException">The program failed outside a stopped context.</exception>
    public void Evaluate(PostScriptFile file)
    {
        if (file == null)
        {
            throw new ArgumentNullException(nameof(file));
        }

        // Programs only read the system dictionary. It is global, though some dictionaries it holds are local.
        _systemDict.WithAccess(PostScriptAccess.ReadOnly);
        _systemDict.SharedValue.IsGlobal = true;
        _state.StartProgram();

        ExecuteFile(file, _state);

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
    /// Makes the value of an operator's name in systemdict a procedure that executes the operator, so bind leaves
    /// the name as it is and a program can replace it.
    /// </summary>
    private void DefineProcedure(PostScriptOperator operation)
    {
        PostScriptBuiltInOperator builtIn = new(operation);
        _systemDict.SetValue(builtIn.Name.Text, new PostScriptProcedure([builtIn]));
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
    /// Executes the value of a name in the dictionary stack. A name without a value is pushed as a literal name.
    /// </summary>
    /// <remarks>
    /// Recovery case for embedded fonts, where a name without a value should be an <c>undefined</c> error. Some fonts
    /// have binary data after the font, or use names that nothing defines, and an error would lose a font that is
    /// otherwise usable. The operands of an unknown operator stay on the stack, so what follows can fail or give a
    /// wrong result; the warning tells where that started.
    /// </remarks>
    private void ExecuteName(PostScriptExecutableName name, PostScriptExecutionState state)
    {
        PostScriptToken? value = state.Dictionaries.FindValue(name);

        if (value == null)
        {
            _logger.LogWarning("Unsupported PostScript operator/name: {Operator}", name.Name.Text);
            state.Stack.Push(new PostScriptLiteralName(name.Name.Text));
            return;
        }

        ExecuteObject(value, state);
    }
}
