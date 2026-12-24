using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

/// <summary>
/// Thrown when a PostScript program fails.
/// </summary>
public sealed class PostScriptException : Exception
{
    /// <inheritdoc />
    public PostScriptException()
    {
    }

    /// <inheritdoc />
    public PostScriptException(string message)
        : base(message)
    {
    }

    /// <inheritdoc />
    public PostScriptException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    /// Initializes the exception of an object that is not known yet.
    /// </summary>
    /// <param name="error">The error.</param>
    /// <param name="description">What is wrong.</param>
    public PostScriptException(PostScriptError error, string description)
        : base(description)
    {
        Error = error;
    }

    /// <summary>
    /// Initializes the exception of an object that failed.
    /// </summary>
    /// <param name="error">The error.</param>
    /// <param name="description">What is wrong.</param>
    /// <param name="command">The object that was executed.</param>
    public PostScriptException(PostScriptError error, string description, PostScriptToken command)
        : this(error, description)
    {
        Command = command;
    }

    /// <summary>
    /// Gets the error.
    /// </summary>
    public PostScriptError Error { get; }

    /// <summary>
    /// Gets the name of the error in PostScript, such as typecheck.
    /// </summary>
    public string ErrorName
    {
        get
        {
            return Error switch
            {
                PostScriptError.Unregistered => "unregistered",
                PostScriptError.DictStackUnderflow => "dictstackunderflow",
                PostScriptError.ExecStackOverflow => "execstackoverflow",
                PostScriptError.InvalidAccess => "invalidaccess",
                PostScriptError.InvalidExit => "invalidexit",
                PostScriptError.InvalidRestore => "invalidrestore",
                PostScriptError.LimitCheck => "limitcheck",
                PostScriptError.RangeCheck => "rangecheck",
                PostScriptError.StackUnderflow => "stackunderflow",
                PostScriptError.SyntaxError => "syntaxerror",
                PostScriptError.TypeCheck => "typecheck",
                PostScriptError.Undefined => "undefined",
                PostScriptError.UndefinedResource => "undefinedresource",
                PostScriptError.UndefinedResult => "undefinedresult",
                PostScriptError.UnmatchedMark => "unmatchedmark",
                _ => throw new InvalidOperationException("Unknown PostScript error: " + Error)
            };
        }
    }

    /// <summary>
    /// Gets the operator or other object that failed; null when no program was executed.
    /// </summary>
    public PostScriptToken? Command { get; internal set; }

    /// <summary>
    /// Gets the name of the error, what is wrong and the object that failed.
    /// </summary>
    public override string Message
    {
        get
        {
            string message = ErrorName + ": " + base.Message;

            return (Command == null) ? message : message + " (" + Command + ")";
        }
    }
}
