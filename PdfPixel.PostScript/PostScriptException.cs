using PdfPixel.PostScript.Tokens;
using System;
using System.Text;

namespace PdfPixel.PostScript;

/// <summary>
/// Thrown when a PostScript program fails.
/// </summary>
public sealed class PostScriptException : Exception
{
    // The description and the failed object can hold all elements of a large array.
    private const int MaximumTextLength = 200;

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
    /// Initializes the exception of an error.
    /// </summary>
    /// <param name="error">The error.</param>
    /// <param name="description">What is wrong.</param>
    public PostScriptException(PostScriptError error, string description)
        : base(description)
    {
        Error = error;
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
                PostScriptError.InvalidFont => "invalidfont",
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
            string message = ErrorName + ": " + Shorten(base.Message);

            return (Command == null) ? message : message + " (" + Shorten(Command.ToString()) + ")";
        }
    }

    private static string Shorten(string text)
    {
        if (text.Length > MaximumTextLength)
        {
            StringBuilder builder = new();
            return builder.Append(text, 0, MaximumTextLength).Append("...").ToString();
        }

        return text;
    }
}
