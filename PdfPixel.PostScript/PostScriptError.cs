namespace PdfPixel.PostScript;

/// <summary>
/// Errors of the PostScript Language Reference, section 8.1, that a program can cause.
/// </summary>
public enum PostScriptError
{
    /// <summary>
    /// An internal error of the interpreter.
    /// </summary>
    Unregistered,

    /// <summary>
    /// Too many end operators.
    /// </summary>
    DictStackUnderflow,

    /// <summary>
    /// Procedures are nested too deep.
    /// </summary>
    ExecStackOverflow,

    /// <summary>
    /// The access of an object does not allow the operation.
    /// </summary>
    InvalidAccess,

    /// <summary>
    /// There is no loop to exit.
    /// </summary>
    InvalidExit,

    /// <summary>
    /// A font does not exist or is malformed.
    /// </summary>
    InvalidFont,

    /// <summary>
    /// A save object cannot be restored.
    /// </summary>
    InvalidRestore,

    /// <summary>
    /// An implementation limit is exceeded.
    /// </summary>
    LimitCheck,

    /// <summary>
    /// An operand is out of bounds.
    /// </summary>
    RangeCheck,

    /// <summary>
    /// An operator has too few operands.
    /// </summary>
    StackUnderflow,

    /// <summary>
    /// The program does not follow the syntax of the language.
    /// </summary>
    SyntaxError,

    /// <summary>
    /// An operand is of the wrong type.
    /// </summary>
    TypeCheck,

    /// <summary>
    /// A name or key is not known.
    /// </summary>
    Undefined,

    /// <summary>
    /// A resource category does not have the instance.
    /// </summary>
    UndefinedResource,

    /// <summary>
    /// A result is too large or has no meaning.
    /// </summary>
    UndefinedResult,

    /// <summary>
    /// The operand stack does not hold the expected mark.
    /// </summary>
    UnmatchedMark
}
