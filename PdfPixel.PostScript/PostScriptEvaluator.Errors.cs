using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokenization;
using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private const string HandleErrorName = "handleerror";
    private const string NewErrorKey = "newerror";
    private const string ErrorNameKey = "errorname";
    private const string CommandKey = "command";
    private const string ErrorInformationKey = "errorinfo";
    private const string RecordStacksKey = "recordstacks";

    // PLRM, section 8.1.
    private static readonly string[] _errorNames =
    [
        "configurationerror",
        "dictfull",
        "dictstackoverflow",
        "dictstackunderflow",
        "execstackoverflow",
        "interrupt",
        "invalidaccess",
        "invalidexit",
        "invalidfileaccess",
        "invalidfont",
        "invalidrestore",
        "ioerror",
        "limitcheck",
        "nocurrentpoint",
        "rangecheck",
        "stackoverflow",
        "stackunderflow",
        "syntaxerror",
        "timeout",
        "typecheck",
        "undefined",
        "undefinedfilename",
        "undefinedresource",
        "undefinedresult",
        "unmatchedmark",
        "unregistered",
        "VMerror"
    ];

    /// <summary>
    /// Returns the handler an error has unless the program replaces it.
    /// </summary>
    private static PostScriptProcedure CreateErrorHandler(string errorName)
        => new([new PostScriptLiteralName(errorName), new PostScriptBuiltInOperator(".error")]);

    private void DefineErrorDictionaries()
    {
        foreach (string errorName in _errorNames)
        {
            _errorHandlers.SetValue(errorName, CreateErrorHandler(errorName));
        }

        _errorHandlers.SetValue(HandleErrorName, new PostScriptBuiltInOperator(HandleErrorName));

        _errorRecord.SetValue(NewErrorKey, new PostScriptBoolean(false));
        _errorRecord.SetValue(ErrorNameKey, PostScriptNull.Instance);
        _errorRecord.SetValue(CommandKey, PostScriptNull.Instance);
        _errorRecord.SetValue(ErrorInformationKey, PostScriptNull.Instance);
        _errorRecord.SetValue(RecordStacksKey, new PostScriptBoolean(true));
        _errorRecord.SetValue("binary", new PostScriptBoolean(false));

        _systemDict.SetValue("errordict", _errorHandlers);
        _systemDict.SetValue("$error", _errorRecord);

        // The name in systemdict executes whatever the program has put into errordict.
        PostScriptProcedure executeHandler = new(
        [
            _errorHandlers,
            new PostScriptLiteralName(HandleErrorName),
            new PostScriptBuiltInOperator("get"),
            new PostScriptBuiltInOperator("exec")
        ]);
        _systemDict.SetValue(HandleErrorName, executeHandler);
    }

    /// <summary>
    /// Executes the handler of an error. Unless it stops the program, the program continues after the failed object.
    /// </summary>
    private void HandleError(PostScriptException error, PostScriptToken command, PostScriptExecutionState state)
    {
        PostScriptException? outerError = state.Error;

        error.Command = command;
        state.Error = error;

        if (!state.ExecutedObjects.TryEnterErrorHandler())
        {
            // The handlers themselves keep failing.
            state.Status = PostScriptExecutionStatus.Stop;
            return;
        }

        state.Stack.Push(command);
        ExecuteObject(_errorHandlers.Find(error.ErrorName) ?? CreateErrorHandler(error.ErrorName), state);
        state.ExecutedObjects.LeaveErrorHandler();

        if (state.Status != PostScriptExecutionStatus.Stop)
        {
            state.Error = outerError;
        }
    }

    /// <summary>
    /// Handles the error at which reading a program ended, after the objects before it are executed.
    /// </summary>
    private void HandleTokenizationError(PostScriptTokenizer tokenizer, PostScriptToken source, PostScriptExecutionState state)
    {
        if (state.Status == PostScriptExecutionStatus.Running && tokenizer.Error != null && tokenizer.ErrorMessage != null)
        {
            HandleError(new PostScriptException(tokenizer.Error.Value, tokenizer.ErrorMessage), source, state);
        }
    }

    /// <summary>
    /// Records an error in $error and stops the program.
    /// </summary>
    private void RecordErrorOperator(PostScriptExecutionState state)
    {
        PostScriptLiteralName errorName = state.Stack.PopOfType<PostScriptLiteralName>();
        PostScriptToken command = state.Stack.Pop();

        state.SetGlobalAllocation(isGlobal: false);

        _errorRecord.SetValue(NewErrorKey, new PostScriptBoolean(true));
        _errorRecord.SetValue(ErrorNameKey, errorName);
        _errorRecord.SetValue(CommandKey, command);
        _errorRecord.SetValue(ErrorInformationKey, PostScriptNull.Instance);

        if (_errorRecord.Find(RecordStacksKey) is PostScriptBoolean { BooleanValue: true })
        {
            _errorRecord.SetValue("ostack", new PostScriptArray(state.Stack.ToArray()));
            _errorRecord.SetValue("estack", new PostScriptArray(state.ExecutedObjects.ToArray()));
            _errorRecord.SetValue("dstack", new PostScriptArray(state.Dictionaries.ToArray()));
        }

        state.Status = PostScriptExecutionStatus.Stop;
    }

    /// <summary>
    /// Reports the error recorded in $error, once.
    /// </summary>
    private void HandleErrorOperator()
    {
        if (_errorRecord.Find(NewErrorKey) is not PostScriptBoolean { BooleanValue: true })
        {
            return;
        }

        _logger.LogWarning("PostScript error {ErrorName} in {Command}.", _errorRecord.Find(ErrorNameKey), _errorRecord.Find(CommandKey));

        _errorRecord.SetValue(NewErrorKey, new PostScriptBoolean(false));
        _errorRecord.SetValue(ErrorInformationKey, PostScriptNull.Instance);
    }
}
