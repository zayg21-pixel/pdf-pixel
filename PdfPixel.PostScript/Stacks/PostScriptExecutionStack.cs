using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript.Stacks;

/// <summary>
/// Execution stack of a PostScript program: the file it is read from, and the procedures, strings and names being executed.
/// </summary>
internal sealed class PostScriptExecutionStack : PostScriptStack<PostScriptToken>
{
    // Limit of the PostScript Language Reference, Table B.2.
    public const int MaximumCount = 250;

    // Each running error handler can nest a few more procedures, so that a full stack can be handled.
    private const int ErrorHandlerCount = 10;
    private const int MaximumErrorHandlerDepth = 10;

    private int _errorHandlerDepth;

    public PostScriptExecutionStack()
        : base(PostScriptError.Unregistered, "nothing is executed")
    {
    }

    /// <summary>
    /// Pushes an object that starts executing. Throws when the stack is full.
    /// </summary>
    /// <param name="token">The object to push.</param>
    public override void Push(PostScriptToken token)
    {
        if (Count >= MaximumCount + (_errorHandlerDepth * ErrorHandlerCount))
        {
            throw new PostScriptException(PostScriptError.ExecStackOverflow, "procedures nested too deep");
        }

        base.Push(token);
    }

    /// <summary>
    /// Returns the topmost file, the one the program is read from.
    /// </summary>
    /// <returns>The file.</returns>
    public PostScriptFile FindFile()
    {
        for (int i = Count - 1; i >= 0; i--)
        {
            if (Entries[i].Token is PostScriptFile file)
            {
                return file;
            }
        }

        throw new InvalidOperationException("No program is executed.");
    }

    /// <summary>
    /// Removes the objects started after the stack had an earlier count.
    /// </summary>
    /// <param name="count">The earlier count.</param>
    public void Unwind(int count) => Count = count;

    /// <summary>
    /// Starts an error handler, which can itself fail and start another one.
    /// </summary>
    /// <returns>False when too many handlers are running.</returns>
    public bool TryEnterErrorHandler()
    {
        if (_errorHandlerDepth == MaximumErrorHandlerDepth)
        {
            return false;
        }

        _errorHandlerDepth++;
        return true;
    }

    public void LeaveErrorHandler() => _errorHandlerDepth--;
}
