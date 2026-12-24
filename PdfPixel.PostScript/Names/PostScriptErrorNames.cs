using System.Collections.Generic;

namespace PdfPixel.PostScript.Names;

/// <summary>
/// Names of the errors in PostScript, the keys of their handlers in errordict.
/// </summary>
internal static class PostScriptErrorNames
{
    private static readonly Dictionary<PostScriptError, string> _names = new()
    {
        [PostScriptError.Unregistered] = "unregistered",
        [PostScriptError.ConfigurationError] = "configurationerror",
        [PostScriptError.DictFull] = "dictfull",
        [PostScriptError.DictStackOverflow] = "dictstackoverflow",
        [PostScriptError.DictStackUnderflow] = "dictstackunderflow",
        [PostScriptError.ExecStackOverflow] = "execstackoverflow",
        [PostScriptError.Interrupt] = "interrupt",
        [PostScriptError.InvalidAccess] = "invalidaccess",
        [PostScriptError.InvalidExit] = "invalidexit",
        [PostScriptError.InvalidFileAccess] = "invalidfileaccess",
        [PostScriptError.InvalidFont] = "invalidfont",
        [PostScriptError.InvalidRestore] = "invalidrestore",
        [PostScriptError.IOError] = "ioerror",
        [PostScriptError.LimitCheck] = "limitcheck",
        [PostScriptError.NoCurrentPoint] = "nocurrentpoint",
        [PostScriptError.RangeCheck] = "rangecheck",
        [PostScriptError.StackOverflow] = "stackoverflow",
        [PostScriptError.StackUnderflow] = "stackunderflow",
        [PostScriptError.SyntaxError] = "syntaxerror",
        [PostScriptError.Timeout] = "timeout",
        [PostScriptError.TypeCheck] = "typecheck",
        [PostScriptError.Undefined] = "undefined",
        [PostScriptError.UndefinedFileName] = "undefinedfilename",
        [PostScriptError.UndefinedResource] = "undefinedresource",
        [PostScriptError.UndefinedResult] = "undefinedresult",
        [PostScriptError.UnmatchedMark] = "unmatchedmark",
        [PostScriptError.VMError] = "VMerror"
    };

    /// <summary>
    /// Gets the names of all errors.
    /// </summary>
    public static IReadOnlyCollection<string> All => _names.Values;

    /// <summary>
    /// Returns the name of an error.
    /// </summary>
    public static string GetName(PostScriptError error) => _names[error];
}
