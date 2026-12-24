using PdfPixel.PostScript.Tokens;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.PostScript;

/// <summary>
/// State of one evaluation of a program.
/// </summary>
internal sealed class PostScriptExecutionState
{
    // Execution stack limit of the PostScript Language Reference, Table B.2.
    private const int MaximumExecutionDepth = 250;

    private readonly List<PostScriptToken> _executionStack = [];

    // The save objects that can be restored, the oldest one first.
    private readonly List<PostScriptSave> _saves = [];

    /// <summary>
    /// Initializes the state of a program that is not started.
    /// </summary>
    /// <param name="stack">The operand stack of the program.</param>
    /// <param name="systemDictionary">The dictionary at the bottom of the dictionary stack.</param>
    /// <param name="userDictionary">The dictionary above it.</param>
    /// <param name="internalDictionary">The dictionary of the internaldict operator.</param>
    /// <param name="resources">The resource categories, each a dictionary of its instances.</param>
    public PostScriptExecutionState(
        PostScriptOperandStack stack,
        PostScriptDictionary systemDictionary,
        PostScriptDictionary userDictionary,
        PostScriptDictionary internalDictionary,
        PostScriptDictionary resources)
    {
        Stack = stack;
        InternalDictionary = internalDictionary;
        Resources = resources;
        Dictionaries.Push(systemDictionary);
        Dictionaries.Push(userDictionary);
    }

    /// <summary>
    /// Gets the operand stack.
    /// </summary>
    public PostScriptOperandStack Stack { get; }

    /// <summary>
    /// Gets the dictionary stack, in which names are looked up.
    /// </summary>
    public Stack<PostScriptDictionary> Dictionaries { get; } = [];

    public PostScriptDictionary InternalDictionary { get; }

    public PostScriptDictionary Resources { get; }

    /// <summary>
    /// Gets or sets whether the program is continued.
    /// </summary>
    public PostScriptExecutionStatus Status { get; set; }

    /// <summary>
    /// Gets or sets the number of loops that can be exited.
    /// </summary>
    public int LoopDepth { get; set; }

    public int ExecutionDepth => _executionStack.Count;

    /// <summary>
    /// Gets or sets whether procedures in program text are read as packed arrays.
    /// </summary>
    public bool ArrayPacking { get; set; }

    /// <summary>
    /// Gets or sets whether the program has closed its own file, which ends it.
    /// </summary>
    public bool IsFileClosed { get; set; }

    /// <summary>
    /// Finds the topmost dictionary of the dictionary stack that holds a key.
    /// </summary>
    /// <param name="key">Any object.</param>
    /// <returns>The dictionary; null when none holds the key.</returns>
    public PostScriptDictionary? FindDictionary(PostScriptToken key) => Dictionaries.FirstOrDefault(dictionary => dictionary.Find(key) != null);

    /// <summary>
    /// Finds the value of a key in the topmost dictionary of the dictionary stack that holds it.
    /// </summary>
    /// <param name="key">Any object.</param>
    /// <returns>The value; null when no dictionary holds the key.</returns>
    public PostScriptToken? FindValue(PostScriptToken key) => FindDictionary(key)?.Find(key);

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
    /// Adds an object to the execution stack. Throws when the stack is full.
    /// </summary>
    /// <param name="token">The procedure or name to execute.</param>
    public void EnterExecution(PostScriptToken token)
    {
        if (_executionStack.Count == MaximumExecutionDepth)
        {
            throw new PostScriptException(PostScriptError.ExecStackOverflow, "procedures nested too deep");
        }

        _executionStack.Add(token);
    }

    /// <summary>
    /// Removes the innermost object from the execution stack.
    /// </summary>
    public void LeaveExecution() => _executionStack.RemoveAt(_executionStack.Count - 1);

    /// <summary>
    /// Removes the innermost objects from the execution stack, down to an earlier depth.
    /// </summary>
    public void UnwindExecution(int depth) => _executionStack.RemoveRange(depth, _executionStack.Count - depth);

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
    private IEnumerable<PostScriptToken> GetStackObjects()
    {
        for (int i = 0; i < Stack.Count; i++)
        {
            yield return Stack[i];
        }

        foreach (PostScriptDictionary dictionary in Dictionaries)
        {
            yield return dictionary;
        }

        foreach (PostScriptToken token in _executionStack)
        {
            yield return token;
        }
    }
}
