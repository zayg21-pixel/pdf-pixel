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
}
