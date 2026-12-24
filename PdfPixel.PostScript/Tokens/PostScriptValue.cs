using System.Collections.Generic;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Value of a composite object, shared by the objects copied from it.
/// </summary>
public abstract class PostScriptValue
{
    /// <summary>
    /// Gets the objects the value holds.
    /// </summary>
    public abstract IEnumerable<PostScriptToken> Children { get; }

    /// <summary>
    /// Creates a copy to give to <see cref="Restore"/> later. The objects the value holds are not copied.
    /// </summary>
    /// <returns>The copy.</returns>
    public abstract PostScriptValue Clone();

    /// <summary>
    /// Makes the value what it was when a copy was created.
    /// </summary>
    /// <param name="saved">A copy created by <see cref="Clone"/> of this value.</param>
    public abstract void Restore(PostScriptValue saved);
}
