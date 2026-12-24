using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Entries of a dictionary and its access level, which belongs to the value and not to the object.
/// </summary>
public sealed class PostScriptDictionaryValue : PostScriptValue
{
    /// <summary>
    /// Gets the entries.
    /// </summary>
    public Dictionary<PostScriptToken, PostScriptToken> Entries { get; } = [];

    /// <summary>
    /// Gets or sets the access level.
    /// </summary>
    public PostScriptAccess AccessLevel { get; set; }

    /// <inheritdoc />
    public override IEnumerable<PostScriptToken> Children => Entries.Keys.Concat(Entries.Values);

    /// <summary>
    /// Stores the entries of another dictionary, replacing the values of the keys both have.
    /// </summary>
    /// <param name="source">The value of the other dictionary.</param>
    public void AddEntries(PostScriptDictionaryValue source)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        foreach (KeyValuePair<PostScriptToken, PostScriptToken> entry in source.Entries)
        {
            Entries[entry.Key] = entry.Value;
        }
    }

    /// <inheritdoc />
    public override PostScriptValue Clone()
    {
        PostScriptDictionaryValue clone = new() { AccessLevel = AccessLevel };
        clone.AddEntries(this);

        return clone;
    }

    /// <inheritdoc />
    public override void Restore(PostScriptValue saved)
    {
        var value = (PostScriptDictionaryValue)saved;
        Entries.Clear();
        AddEntries(value);
        AccessLevel = value.AccessLevel;
    }
}
