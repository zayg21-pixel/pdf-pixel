using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Save object: the values the composite objects had when it was created.
/// </summary>
public sealed class PostScriptSave : PostScriptToken
{
    private readonly Dictionary<PostScriptValue, PostScriptValue> _values = [];

    /// <summary>
    /// Adds the value of an object and of every object that can be reached from it.
    /// </summary>
    /// <param name="token">The object to add; a simple object has nothing to save.</param>
    public void Add(PostScriptToken token)
    {
        Stack<PostScriptToken> pending = [];
        pending.Push(token);

        while (pending.Count > 0)
        {
            if (pending.Pop() is PostScriptComposite composite && !_values.ContainsKey(composite.SharedValue))
            {
                _values.Add(composite.SharedValue, composite.SharedValue.Clone());

                foreach (PostScriptToken child in composite.SharedValue.Children)
                {
                    pending.Push(child);
                }
            }
        }
    }

    /// <summary>
    /// Returns whether an object already existed when this save object was created.
    /// </summary>
    /// <param name="token">The object to look for.</param>
    /// <returns>True for a composite object that existed and for every simple object.</returns>
    public bool Contains(PostScriptToken token) => token is not PostScriptComposite composite || _values.ContainsKey(composite.SharedValue);

    /// <summary>
    /// Gives the added objects back the values they had.
    /// </summary>
    public void Restore()
    {
        foreach (KeyValuePair<PostScriptValue, PostScriptValue> entry in _values)
        {
            entry.Key.Restore(entry.Value);
        }
    }

    /// <summary>
    /// Returns the diagnostic string "Save".
    /// </summary>
    public override string ToString() => "Save";

    /// <summary>
    /// Returns true only when <paramref name="other"/> is a save object sharing the saved values of this one.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other) => other is PostScriptSave save && ReferenceEquals(_values, save._values);

    /// <summary>
    /// Returns a hash code based on the identity of the saved values.
    /// </summary>
    public override int GetHashCode() => RuntimeHelpers.GetHashCode(_values);
}
