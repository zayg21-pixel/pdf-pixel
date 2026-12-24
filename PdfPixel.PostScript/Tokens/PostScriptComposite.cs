using System;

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

    /// <inheritdoc />
    public override bool IsGlobal => SharedValue.IsGlobal;

    /// <summary>
    /// Throws when this object is in global memory and the other one is in local memory.
    /// </summary>
    /// <param name="element">The object to store in this one.</param>
    public void EnsureCanHold(PostScriptToken element)
    {
        if (element == null)
        {
            throw new ArgumentNullException(nameof(element));
        }

        if (IsGlobal && !element.IsGlobal)
        {
            throw new PostScriptException(PostScriptError.InvalidAccess, "local object cannot be stored in a global one: " + element);
        }
    }
}
