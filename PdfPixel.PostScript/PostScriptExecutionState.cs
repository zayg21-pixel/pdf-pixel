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

    /// <summary>
    /// Initializes the state of a program that is not started.
    /// </summary>
    /// <param name="stack">The operand stack of the program.</param>
    /// <param name="systemDictionary">The dictionary at the bottom of the dictionary stack.</param>
    /// <param name="userDictionary">The dictionary above it.</param>
    public PostScriptExecutionState(PostScriptOperandStack stack, PostScriptDictionary systemDictionary, PostScriptDictionary userDictionary)
    {
        Stack = stack;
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

    /// <summary>
    /// Gets the save objects that can be restored, the oldest one first.
    /// </summary>
    public List<PostScriptSave> Saves { get; } = [];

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
    /// Returns the objects on the operand, dictionary and execution stacks.
    /// </summary>
    /// <returns>The objects of all stacks.</returns>
    public IEnumerable<PostScriptToken> GetStackObjects()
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
}
