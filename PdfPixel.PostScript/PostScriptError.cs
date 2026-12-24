namespace PdfPixel.PostScript;

/// <summary>
/// Errors of the PostScript Language Reference, section 8.1. The evaluator does not raise all of them, but a program
/// can replace the handler of each.
/// </summary>
public enum PostScriptError
{
    /// <summary>
    /// An internal error of the interpreter.
    /// </summary>
    Unregistered,

    /// <summary>
    /// A device or parameter request cannot be satisfied.
    /// </summary>
    ConfigurationError,

    /// <summary>
    /// A dictionary has no room for another entry.
    /// </summary>
    DictFull,

    /// <summary>
    /// Too many begin operators.
    /// </summary>
    DictStackOverflow,

    /// <summary>
    /// Too many end operators.
    /// </summary>
    DictStackUnderflow,

    /// <summary>
    /// Procedures are nested too deep.
    /// </summary>
    ExecStackOverflow,

    /// <summary>
    /// The program is interrupted from outside.
    /// </summary>
    Interrupt,

    /// <summary>
    /// The access of an object does not allow the operation.
    /// </summary>
    InvalidAccess,

    /// <summary>
    /// There is no loop to exit.
    /// </summary>
    InvalidExit,

    /// <summary>
    /// A file does not allow the requested access.
    /// </summary>
    InvalidFileAccess,

    /// <summary>
    /// A font does not exist or is malformed.
    /// </summary>
    InvalidFont,

    /// <summary>
    /// A save object cannot be restored.
    /// </summary>
    InvalidRestore,

    /// <summary>
    /// Reading or writing a file failed.
    /// </summary>
    IOError,

    /// <summary>
    /// An implementation limit is exceeded.
    /// </summary>
    LimitCheck,

    /// <summary>
    /// The current path has no current point.
    /// </summary>
    NoCurrentPoint,

    /// <summary>
    /// An operand is out of bounds.
    /// </summary>
    RangeCheck,

    /// <summary>
    /// The operand stack has no room for another object.
    /// </summary>
    StackOverflow,

    /// <summary>
    /// An operator has too few operands.
    /// </summary>
    StackUnderflow,

    /// <summary>
    /// The program does not follow the syntax of the language.
    /// </summary>
    SyntaxError,

    /// <summary>
    /// A time limit is exceeded.
    /// </summary>
    Timeout,

    /// <summary>
    /// An operand is of the wrong type.
    /// </summary>
    TypeCheck,

    /// <summary>
    /// A name or key is not known.
    /// </summary>
    Undefined,

    /// <summary>
    /// A file does not exist.
    /// </summary>
    UndefinedFileName,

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
    UnmatchedMark,

    /// <summary>
    /// The memory for objects is used up.
    /// </summary>
    VMError
}
