using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;
using System.Collections.Generic;

namespace PdfPixel.PostScript;

/// <summary>
/// State of an evaluator, which its programs change one after the other.
/// </summary>
internal sealed class PostScriptExecutionState
{
    // The save objects that can be restored, the oldest one first.
    private readonly List<PostScriptSave> _saves = [];

    /// <summary>
    /// Initializes the state before the first program.
    /// </summary>
    /// <param name="systemDictionary">The dictionary at the bottom of the dictionary stack.</param>
    /// <param name="globalDictionary">The dictionary above it.</param>
    /// <param name="userDictionary">The topmost dictionary the program cannot remove.</param>
    /// <param name="internalDictionary">The dictionary of the internaldict operator.</param>
    /// <param name="resources">The resource categories, each a dictionary of its instances.</param>
    public PostScriptExecutionState(
        PostScriptDictionary systemDictionary,
        PostScriptDictionary globalDictionary,
        PostScriptDictionary userDictionary,
        PostScriptDictionary internalDictionary,
        PostScriptDictionary resources)
    {
        InternalDictionary = internalDictionary;
        Resources = resources;
        Dictionaries = new PostScriptDictionaryStack(systemDictionary, globalDictionary, userDictionary);
    }

    /// <summary>
    /// Gets the operand stack.
    /// </summary>
    public PostScriptOperandStack Stack { get; } = new();

    /// <summary>
    /// Gets the dictionary stack.
    /// </summary>
    public PostScriptDictionaryStack Dictionaries { get; }

    /// <summary>
    /// Gets the execution stack.
    /// </summary>
    public PostScriptExecutionStack ExecutedObjects { get; } = new();

    public PostScriptDictionary InternalDictionary { get; }

    public PostScriptDictionary Resources { get; }

    /// <summary>
    /// Gets or sets whether the program is continued.
    /// </summary>
    public PostScriptExecutionStatus Status { get; set; }

    /// <summary>
    /// Gets or sets the error that is being handled or has stopped the program; null when there is none.
    /// </summary>
    public PostScriptException? Error { get; set; }

    /// <summary>
    /// Gets or sets the number of loops that can be exited.
    /// </summary>
    public int LoopDepth { get; set; }

    /// <summary>
    /// Gets or sets whether procedures in program text are read as packed arrays.
    /// </summary>
    public bool ArrayPacking { get; set; }

    /// <summary>
    /// Gets or sets whether the program has closed its own file, which ends it.
    /// </summary>
    public bool IsFileClosed { get; set; }

    /// <summary>
    /// Prepares the state for the next program, whatever has ended the one before it.
    /// </summary>
    public void StartProgram()
    {
        Status = PostScriptExecutionStatus.Running;
        Error = null;
        IsFileClosed = false;
    }

    /// <summary>
    /// Creates a snapshot of everything <see cref="Restore"/> resets.
    /// </summary>
    /// <returns>The save object.</returns>
    public PostScriptSave Save()
    {
        PostScriptSave save = new(CopyValues(), ArrayPacking);
        _saves.Add(save);

        return save;
    }

    /// <summary>
    /// Resets the state to a snapshot. The snapshot and the newer ones cannot be used again.
    /// Throws when that already happened, or when a stack holds an object newer than the snapshot.
    /// </summary>
    /// <param name="save">The save object, not on the operand stack any more.</param>
    public void Restore(PostScriptSave save)
    {
        int index = _saves.IndexOf(save);

        if (index < 0)
        {
            throw new PostScriptException(PostScriptError.InvalidRestore, "save object is not valid any more");
        }

        foreach (PostScriptToken token in GetStackObjects())
        {
            if (IsNewer(token, index))
            {
                throw new PostScriptException(PostScriptError.InvalidRestore, "a stack holds an object newer than the save object: " + token);
            }
        }

        foreach (KeyValuePair<PostScriptValue, PostScriptValue> entry in save.Values)
        {
            entry.Key.Restore(entry.Value);
        }

        ArrayPacking = save.ArrayPacking;
        _saves.RemoveRange(index, _saves.Count - index);
    }

    /// <summary>
    /// Leaves a loop and continues the program after it when the loop was exited.
    /// </summary>
    public void EndLoop()
    {
        LoopDepth--;

        if (Status == PostScriptExecutionStatus.Exit)
        {
            Status = PostScriptExecutionStatus.Running;
        }
    }

    /// <summary>
    /// Copies the values of all composite objects the program can reach.
    /// </summary>
    private Dictionary<PostScriptValue, PostScriptValue> CopyValues()
    {
        Dictionary<PostScriptValue, PostScriptValue> values = [];
        Stack<PostScriptToken> pending = new(GetStackObjects());
        pending.Push(Resources);
        pending.Push(InternalDictionary);

        while (pending.Count > 0)
        {
            if (pending.Pop() is PostScriptComposite composite && !values.ContainsKey(composite.SharedValue))
            {
                values.Add(composite.SharedValue, composite.SharedValue.Clone());

                foreach (PostScriptToken child in composite.SharedValue.Children)
                {
                    pending.Push(child);
                }
            }
        }

        return values;
    }

    private bool IsNewer(PostScriptToken token, int saveIndex)
    {
        return token switch
        {
            PostScriptSave save => _saves.IndexOf(save) > saveIndex,
            PostScriptComposite composite => !_saves[saveIndex].Values.ContainsKey(composite.SharedValue),
            _ => false
        };
    }

    /// <summary>
    /// Returns the objects on the operand, dictionary and execution stacks.
    /// </summary>
    private PostScriptToken[] GetStackObjects() => [.. Stack.ToArray(), .. Dictionaries.ToArray(), .. ExecutedObjects.ToArray()];
}
