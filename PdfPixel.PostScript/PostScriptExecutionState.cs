using PdfPixel.PostScript.Graphics;
using PdfPixel.PostScript.Resources;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;
using System.Collections.Generic;

namespace PdfPixel.PostScript;

/// <summary>
/// State of an evaluator, which its programs change one after the other.
/// </summary>
internal sealed class PostScriptExecutionState
{
    private static readonly PostScriptLiteralName _fontDirectoryKey = new("FontDirectory");

    private readonly PostScriptDictionary _systemDictionary;

    // The save objects that can be restored, the oldest one first.
    private readonly List<PostScriptSave> _saves = [];

    /// <summary>
    /// Initializes the state before the first program.
    /// </summary>
    /// <param name="systemDictionary">The dictionary at the bottom of the dictionary stack.</param>
    /// <param name="globalDictionary">The dictionary above it.</param>
    /// <param name="userDictionary">The topmost dictionary the program cannot remove.</param>
    /// <param name="internalDictionary">The dictionary of the internaldict operator.</param>
    /// <param name="userParameters">The user parameters by their names.</param>
    public PostScriptExecutionState(
        PostScriptDictionary systemDictionary,
        PostScriptDictionary globalDictionary,
        PostScriptDictionary userDictionary,
        PostScriptDictionary internalDictionary,
        PostScriptDictionary userParameters)
    {
        _systemDictionary = systemDictionary;
        UserDictionary = userDictionary;
        InternalDictionary = internalDictionary;
        UserParameters = userParameters;
        Dictionaries = new PostScriptDictionaryStack(systemDictionary, globalDictionary, userDictionary);
        SetGlobalAllocation(isGlobal: false);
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

    /// <summary>
    /// Gets the current graphics state and the saved ones.
    /// </summary>
    public PostScriptGraphicsStateStack Graphics { get; } = new();

    public PostScriptDictionary UserDictionary { get; }

    public PostScriptDictionary InternalDictionary { get; }

    public PostScriptDictionary UserParameters { get; }

    public PostScriptResources Resources { get; } = new();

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
    /// Gets whether new composite objects are global, and only global resources are visible.
    /// </summary>
    public bool IsGlobalAllocation { get; private set; }

    /// <summary>
    /// Gets the number of save objects that can be restored.
    /// </summary>
    public int SaveDepth => _saves.Count;

    /// <summary>
    /// Prepares the state for the next program, whatever has ended the one before it.
    /// </summary>
    public void StartProgram()
    {
        Status = PostScriptExecutionStatus.Running;
        Error = null;
    }

    /// <summary>
    /// Sets the allocation mode, and FontDirectory to the fonts that are visible in it.
    /// </summary>
    public void SetGlobalAllocation(bool isGlobal)
    {
        IsGlobalAllocation = isGlobal;
        _systemDictionary.Store(_fontDirectoryKey, isGlobal ? Resources.GlobalFonts : Resources.LocalFonts);
    }

    /// <summary>
    /// Makes a new object global or local, as the allocation mode requires. Objects are stored in it only after that.
    /// </summary>
    /// <typeparam name="T">Type of the object.</typeparam>
    /// <param name="composite">The new object.</param>
    /// <returns>The same object.</returns>
    public T Allocate<T>(T composite) where T : PostScriptComposite
    {
        composite.SharedValue.IsGlobal = IsGlobalAllocation;
        return composite;
    }

    /// <summary>
    /// Creates a snapshot of everything <see cref="Restore"/> resets.
    /// </summary>
    /// <returns>The save object.</returns>
    public PostScriptSave Save()
    {
        PostScriptSave save = new(CopyLocalValues(), ArrayPacking, IsGlobalAllocation);
        _saves.Add(save);
        Graphics.SaveSnapshot();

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
        SetGlobalAllocation(save.IsGlobalAllocation);
        _saves.RemoveRange(index, _saves.Count - index);
        Graphics.RestoreSnapshot(index);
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
    /// Copies the values of all local composite objects the program can reach.
    /// </summary>
    private Dictionary<PostScriptValue, PostScriptValue> CopyLocalValues()
    {
        Dictionary<PostScriptValue, PostScriptValue> values = [];
        HashSet<PostScriptValue> visited = [];
        Stack<PostScriptToken> pending = new(GetStackObjects());
        pending.Push(Resources.LocalDefinitions);
        pending.Push(InternalDictionary);
        pending.Push(UserParameters);

        while (pending.Count > 0)
        {
            if (pending.Pop() is PostScriptComposite composite && visited.Add(composite.SharedValue))
            {
                if (!composite.IsGlobal)
                {
                    values.Add(composite.SharedValue, composite.SharedValue.Clone());
                }

                // The system dictionary is global and still holds local dictionaries.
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
            PostScriptComposite composite => !composite.IsGlobal && !_saves[saveIndex].Values.ContainsKey(composite.SharedValue),
            _ => false
        };
    }

    /// <summary>
    /// Returns the objects on the operand, dictionary and execution stacks.
    /// </summary>
    private PostScriptToken[] GetStackObjects() => [.. Stack.ToArray(), .. Dictionaries.ToArray(), .. ExecutedObjects.ToArray()];
}
