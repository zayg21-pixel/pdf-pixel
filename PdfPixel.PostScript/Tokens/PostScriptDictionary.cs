using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// PostScript dictionary object (literal &lt;&lt; ... &gt;&gt; or created via 'dict').
/// </summary>
public sealed class PostScriptDictionary : PostScriptToken
{
    private readonly CaseInsensitiveGetterDictionary<PostScriptToken> _entries = [];

    /// <summary>
    /// Initializes an empty PostScript dictionary with a case-insensitive getter backing store.
    /// </summary>
    public PostScriptDictionary()
    {
    }

    /// <summary>
    /// Initializes a PostScript dictionary populated with the entries from <paramref name="entries"/>.
    /// Keys are copied using their original casing into a case-insensitive getter backing store.
    /// </summary>
    /// <param name="entries">Initial key-value pairs to populate the dictionary.</param>
    public PostScriptDictionary(IDictionary<string, PostScriptToken> entries)
    {
        if (entries != null)
        {
            foreach (KeyValuePair<string, PostScriptToken> entry in entries)
            {
                _entries[entry.Key] = entry.Value;
            }
        }
    }

    /// <summary>
    /// Gets the key-value store backing this PostScript dictionary. Keys support case-insensitive lookup.
    /// </summary>
    public IDictionary<string, PostScriptToken> Entries => _entries;

    /// <summary>
    /// Determines whether the dictionary contains the specified key in the same casing.
    /// </summary>
    /// <param name="key">The key to locate.</param>
    /// <returns>True if the key is found; otherwise false.</returns>
    public bool ContainsExactKey(string key) => _entries.ContainsExactKey(key);

    /// <summary>
    /// Returns a diagnostic string showing the number of entries and the current access level.
    /// </summary>
    public override string ToString()
    {
        int count = (Entries?.Count) ?? 0;
        return "Dictionary(count=" + count + ", access=" + AccessLevel + ")";
    }

    /// <summary>
    /// Returns true only when <paramref name="other"/> is the same object instance, matching PostScript dictionary identity semantics.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other) => ReferenceEquals(this, other);

    /// <summary>
    /// Returns a hash code based on object identity.
    /// </summary>
    public override int GetHashCode() => RuntimeHelpers.GetHashCode(this);

    /// <summary>
    /// Returns the key a token stands for. Names and strings are interchangeable as keys.
    /// Throws if the token is neither.
    /// </summary>
    /// <param name="token">A name or a string.</param>
    /// <returns>The key in <see cref="Entries"/>.</returns>
    public static string GetKey(PostScriptToken token)
    {
        return token switch
        {
            PostScriptLiteralName literalName => literalName.Name,
            PostScriptExecutableName executableName => executableName.Name.Text,
            PostScriptString text => text.ToText(),
            _ => throw new InvalidOperationException("typecheck: dictionary key must be a name or a string")
        };
    }

    /// <summary>
    /// Retrieves the value associated with a key. Throws if the key is not a name or a string,
    /// or is not present in the dictionary.
    /// </summary>
    /// <param name="keyOrIndex">A name or a string used as the lookup key.</param>
    /// <returns>The token stored under the specified key.</returns>
    public override PostScriptToken GetValue(PostScriptToken keyOrIndex)
    {
        EnsureAccess(PostScriptAccessOperation.Read);

        if (!Entries.TryGetValue(GetKey(keyOrIndex), out PostScriptToken? value))
        {
            throw new InvalidOperationException("undefined: key not found in dictionary");
        }

        return value;
    }

    /// <summary>
    /// Stores or replaces the value of a key. Throws if the key is not a name or a string,
    /// or if the access level prohibits modification.
    /// </summary>
    /// <param name="keyOrIndex">A name or a string used as the storage key.</param>
    /// <param name="value">The token value to store.</param>
    public override void SetValue(PostScriptToken keyOrIndex, PostScriptToken value)
    {
        EnsureAccess(PostScriptAccessOperation.Modify);
        Entries[GetKey(keyOrIndex)] = value;
    }
}
