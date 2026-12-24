using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// PostScript dictionary object (literal &lt;&lt; ... &gt;&gt; or created via 'dict').
/// </summary>
public sealed class PostScriptDictionary : PostScriptComposite
{
    private readonly PostScriptDictionaryValue _value = new();
    private readonly int _capacity;

    /// <summary>
    /// Initializes an empty dictionary.
    /// </summary>
    public PostScriptDictionary()
    {
    }

    /// <summary>
    /// Initializes an empty dictionary with a capacity.
    /// </summary>
    /// <param name="capacity">The number of entries expected; the dictionary can hold more.</param>
    public PostScriptDictionary(int capacity) => _capacity = capacity;

    /// <summary>
    /// Gets the number of entries the dictionary can hold before it grows.
    /// </summary>
    public int Capacity => Math.Max(_capacity, Entries.Count);

    /// <inheritdoc />
    public override PostScriptAccess AccessLevel
    {
        get => _value.AccessLevel;
        private protected set => _value.AccessLevel = value;
    }

    /// <summary>
    /// Gets the entries. A name or a string used as a key is a literal name here.
    /// </summary>
    public IReadOnlyDictionary<PostScriptToken, PostScriptToken> Entries => _value.Entries;

    /// <inheritdoc />
    public override PostScriptValue SharedValue => _value;

    /// <summary>
    /// Returns a diagnostic string showing the number of entries and the current access level.
    /// </summary>
    public override string ToString() => "Dictionary(count=" + Entries.Count + ", access=" + AccessLevel + ")";

    /// <summary>
    /// Returns true only when <paramref name="other"/> is a dictionary sharing the entries of this one.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other) => other is PostScriptDictionary dictionary && ReferenceEquals(_value, dictionary._value);

    /// <summary>
    /// Returns a hash code based on the identity of the entries.
    /// </summary>
    public override int GetHashCode() => RuntimeHelpers.GetHashCode(_value);

    /// <summary>
    /// Reduces the access of this dictionary and of every object sharing its entries.
    /// </summary>
    /// <param name="access">New access level.</param>
    /// <returns>This dictionary.</returns>
    public override PostScriptToken WithAccess(PostScriptAccess access)
    {
        if (access > AccessLevel)
        {
            AccessLevel = access;
        }

        return this;
    }

    /// <summary>
    /// Returns the object a key is stored as. Names and strings are interchangeable as keys.
    /// </summary>
    /// <param name="key">Any object.</param>
    /// <returns>A literal name for a name or a string; any other object itself.</returns>
    public static PostScriptToken GetKey(PostScriptToken key)
    {
        return key switch
        {
            PostScriptExecutableName executableName => new PostScriptLiteralName(executableName.Name.Text),
            PostScriptString text => new PostScriptLiteralName(text.ToText()),
            _ => key
        };
    }

    /// <summary>
    /// Finds the value of a key, whatever the access level is.
    /// </summary>
    /// <param name="key">Any object.</param>
    /// <returns>The value; null when the dictionary does not have the key.</returns>
    public PostScriptToken? Find(PostScriptToken key)
    {
        _value.Entries.TryGetValue(key, out PostScriptToken? value);
        return value;
    }

    /// <summary>
    /// Finds the value of a name, whatever the access level is.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The value; null when the dictionary does not have the name.</returns>
    public PostScriptToken? Find(string name) => Find(new PostScriptLiteralName(name));

    /// <summary>
    /// Retrieves the value associated with a key. Throws if the key is not present in the dictionary.
    /// </summary>
    /// <param name="keyOrIndex">Any object used as the lookup key.</param>
    /// <returns>The token stored under the specified key.</returns>
    public override PostScriptToken GetValue(PostScriptToken keyOrIndex)
    {
        EnsureAccess(PostScriptAccessOperation.Read);

        return Find(keyOrIndex) ?? throw new PostScriptException(PostScriptError.Undefined, "key not found in the dictionary: " + keyOrIndex);
    }

    /// <summary>
    /// Stores or replaces the value of a key. Throws if the key is the null object
    /// or if the access level prohibits modification.
    /// </summary>
    /// <param name="keyOrIndex">Any object except the null object, used as the storage key.</param>
    /// <param name="value">The token value to store.</param>
    public override void SetValue(PostScriptToken keyOrIndex, PostScriptToken value)
    {
        EnsureAccess(PostScriptAccessOperation.Modify);
        EnsureCanStore(keyOrIndex, value);
        Store(keyOrIndex, value);
    }

    /// <summary>
    /// Stores or replaces the value of a name. Throws if the access level prohibits modification.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The token value to store.</param>
    public void SetValue(string name, PostScriptToken value) => SetValue(new PostScriptLiteralName(name), value);

    /// <summary>
    /// Removes a key and its value.
    /// </summary>
    /// <param name="key">Any object.</param>
    /// <returns>True when the dictionary had the key.</returns>
    public bool Remove(PostScriptToken key)
    {
        EnsureAccess(PostScriptAccessOperation.Modify);
        return Discard(key);
    }

    /// <summary>
    /// Throws when a key is the null object, or when a key or its value is local and this dictionary is global.
    /// </summary>
    internal void EnsureCanStore(PostScriptToken key, PostScriptToken value)
    {
        if (key is PostScriptNull)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "dictionary key is the null object");
        }

        EnsureCanHold(GetKey(key));
        EnsureCanHold(value);
    }

    /// <summary>
    /// Stores or replaces the value of a key without any check, for dictionaries only the evaluator changes.
    /// </summary>
    internal void Store(PostScriptToken key, PostScriptToken value) => _value.Entries[GetKey(key)] = value;

    /// <summary>
    /// Removes a key and its value, whatever the access level is.
    /// </summary>
    internal bool Discard(PostScriptToken key) => _value.Entries.Remove(key);

    /// <summary>
    /// Stores the entries of another dictionary, replacing the values of the keys both have.
    /// </summary>
    /// <param name="source">The dictionary to copy.</param>
    public void CopyFrom(PostScriptDictionary source)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        EnsureAccess(PostScriptAccessOperation.Modify);

        foreach (PostScriptToken child in source._value.Children)
        {
            EnsureCanHold(child);
        }

        // A dictionary copied into itself already has all entries.
        if (!ReferenceEquals(_value, source._value))
        {
            _value.AddEntries(source._value);
        }
    }
}
