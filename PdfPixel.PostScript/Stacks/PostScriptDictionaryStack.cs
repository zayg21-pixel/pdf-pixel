using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript.Stacks;

/// <summary>
/// Dictionary stack of a PostScript program, in which names are looked up from the top.
/// </summary>
internal sealed class PostScriptDictionaryStack : PostScriptStack<PostScriptDictionary>
{
    private readonly int _permanentCount;

    /// <summary>
    /// Initializes the stack with the dictionaries that cannot be removed.
    /// </summary>
    /// <param name="permanentDictionaries">The dictionaries, the bottommost one first.</param>
    public PostScriptDictionaryStack(params PostScriptDictionary[] permanentDictionaries)
        : base(PostScriptError.DictStackUnderflow, "end without begin")
    {
        foreach (PostScriptDictionary dictionary in permanentDictionaries)
        {
            Push(dictionary);
        }

        _permanentCount = Count;
    }

    /// <summary>
    /// Removes and returns the topmost dictionary. Throws when it is a permanent one.
    /// </summary>
    /// <returns>The removed dictionary.</returns>
    public override PostScriptDictionary Pop()
    {
        Ensure(_permanentCount + 1);
        return base.Pop();
    }

    /// <summary>
    /// Removes all dictionaries except for the permanent ones.
    /// </summary>
    public void Clear()
    {
        while (Count > _permanentCount)
        {
            Pop();
        }
    }

    /// <summary>
    /// Finds the topmost dictionary that holds a key.
    /// </summary>
    /// <param name="key">Any object.</param>
    /// <returns>The dictionary; null when none holds the key.</returns>
    public PostScriptDictionary? FindDictionary(PostScriptToken key)
    {
        for (int i = Count - 1; i >= 0; i--)
        {
            if (this[i].Find(key) != null)
            {
                return this[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the value of a key in the topmost dictionary that holds it.
    /// </summary>
    /// <param name="key">Any object.</param>
    /// <returns>The value; null when no dictionary holds the key.</returns>
    public PostScriptToken? FindValue(PostScriptToken key)
    {
        for (int i = Count - 1; i >= 0; i--)
        {
            PostScriptToken? value = this[i].Find(key);

            if (value != null)
            {
                return value;
            }
        }

        return null;
    }
}
