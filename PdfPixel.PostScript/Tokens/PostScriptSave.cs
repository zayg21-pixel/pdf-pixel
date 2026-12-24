using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Save object: a snapshot of the state of a program.
/// </summary>
public sealed class PostScriptSave : PostScriptToken
{
    internal PostScriptSave(Dictionary<PostScriptValue, PostScriptValue> values, bool arrayPacking)
    {
        Values = values;
        ArrayPacking = arrayPacking;
    }

    /// <summary>
    /// Gets the values of the composite objects that existed, each with its copy.
    /// </summary>
    internal Dictionary<PostScriptValue, PostScriptValue> Values { get; }

    internal bool ArrayPacking { get; }

    /// <summary>
    /// Returns the diagnostic string "Save".
    /// </summary>
    public override string ToString() => "Save";

    /// <summary>
    /// Returns true only when <paramref name="other"/> is a save object sharing the saved values of this one.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other) => other is PostScriptSave save && ReferenceEquals(Values, save.Values);

    /// <summary>
    /// Returns a hash code based on the identity of the saved values.
    /// </summary>
    public override int GetHashCode() => RuntimeHelpers.GetHashCode(Values);
}
