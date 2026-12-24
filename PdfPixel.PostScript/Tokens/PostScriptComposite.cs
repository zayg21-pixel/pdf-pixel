namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Base class of the composite objects that hold other objects or bytes: arrays, procedures, strings and dictionaries.
/// </summary>
public abstract class PostScriptComposite : PostScriptToken
{
    /// <summary>
    /// Gets the value, shared by the objects copied from this one.
    /// </summary>
    public abstract PostScriptValue SharedValue { get; }

    /// <summary>
    /// Returns the index an operand stands for. Throws when it is not an integer or is out of range.
    /// </summary>
    private protected static int GetIndex(PostScriptToken token, int length)
    {
        if (token is not PostScriptInteger integer)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "index is not an integer: " + token);
        }

        int index = integer.IntegerValue;
        if (index < 0 || index >= length)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "index out of range: " + token);
        }

        return index;
    }
}
