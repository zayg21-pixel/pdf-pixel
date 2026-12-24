using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript.Stacks;

/// <summary>
/// Base class of the stacks of a PostScript program. Objects are indexed from the bottom of the stack.
/// </summary>
/// <typeparam name="T">Type of the objects on the stack.</typeparam>
internal abstract class PostScriptStack<T> where T : PostScriptToken
{
    private const int InitialCapacity = 16;

    private readonly PostScriptError _underflowError;
    private readonly string _underflowDescription;

    /// <summary>
    /// Initializes an empty stack with the error of reading more objects than it holds.
    /// </summary>
    private protected PostScriptStack(PostScriptError underflowError, string underflowDescription)
    {
        _underflowError = underflowError;
        _underflowDescription = underflowDescription;
    }

    /// <summary>
    /// Gets the number of objects on the stack.
    /// </summary>
    public int Count { get; private protected set; }

    /// <summary>
    /// Gets the storage; the objects on the stack are its first <see cref="Count"/> entries.
    /// </summary>
    private protected Entry[] Entries { get; private set; } = new Entry[InitialCapacity];

    /// <summary>
    /// Gets the object at the specified index, 0 being the bottom of the stack.
    /// </summary>
    /// <param name="index">Index of the object.</param>
    public T this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return Entries[index].Token;
        }
    }

    /// <summary>
    /// Pushes an object onto the top of the stack.
    /// </summary>
    /// <param name="token">The object to push.</param>
    public virtual void Push(T token)
    {
        if (Count == Entries.Length)
        {
            Entry[] entries = Entries;
            Array.Resize(ref entries, entries.Length * 2);
            Entries = entries;
        }

        Entries[Count] = new Entry(token);
        Count++;
    }

    /// <summary>
    /// Removes and returns the object on the top of the stack.
    /// </summary>
    /// <returns>The removed object.</returns>
    public virtual T Pop()
    {
        T token = Peek();
        Count--;

        return token;
    }

    /// <summary>
    /// Returns the object on the top of the stack.
    /// </summary>
    /// <returns>The top object.</returns>
    public T Peek()
    {
        Ensure(1);

        return Entries[Count - 1].Token;
    }

    /// <summary>
    /// Throws when the stack holds fewer objects than required.
    /// </summary>
    /// <param name="required">Number of objects required.</param>
    public void Ensure(int required)
    {
        if (Count < required)
        {
            throw new PostScriptException(_underflowError, _underflowDescription);
        }
    }

    /// <summary>
    /// Copies the objects on the stack.
    /// </summary>
    /// <returns>The objects, the bottommost one first.</returns>
    public PostScriptToken[] ToArray()
    {
        var tokens = new PostScriptToken[Count];

        for (int i = 0; i < tokens.Length; i++)
        {
            tokens[i] = Entries[i].Token;
        }

        return tokens;
    }

    /// <summary>
    /// Returns the objects on the stack for <see cref="RestoreSnapshot"/>.
    /// </summary>
    /// <returns>The objects, the bottommost one first.</returns>
    public T[] TakeSnapshot()
    {
        var snapshot = new T[Count];

        for (int i = 0; i < snapshot.Length; i++)
        {
            snapshot[i] = Entries[i].Token;
        }

        return snapshot;
    }

    /// <summary>
    /// Replaces the objects on the stack by the ones it held earlier.
    /// </summary>
    /// <param name="snapshot">The earlier objects, the bottommost one first.</param>
    public void RestoreSnapshot(T[] snapshot)
    {
        Count = 0;

        foreach (T token in snapshot)
        {
            Push(token);
        }
    }

    // Arrays of a struct are written without the covariance check an array of tokens needs.
    private protected readonly struct Entry
    {
        public Entry(T token) => Token = token;

        public T Token { get; }
    }
}
