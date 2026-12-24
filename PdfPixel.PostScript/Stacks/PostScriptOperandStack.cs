using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript.Stacks;

/// <summary>
/// Operand stack of a PostScript program. Operands are indexed from the bottom of the stack.
/// </summary>
internal sealed class PostScriptOperandStack : PostScriptStack<PostScriptToken>
{
    public PostScriptOperandStack()
        : base(PostScriptError.StackUnderflow, "too few operands")
    {
    }

    /// <summary>
    /// Removes and returns the top operands.
    /// </summary>
    /// <param name="count">Number of operands to remove.</param>
    /// <returns>The removed operands, the lowest one first.</returns>
    public PostScriptToken[] Pop(int count)
    {
        Ensure(count);
        var operands = new PostScriptToken[count];

        for (int i = count - 1; i >= 0; i--)
        {
            operands[i] = Pop();
        }

        return operands;
    }

    /// <summary>
    /// Removes and returns the top operand, which must be of the specified type.
    /// </summary>
    /// <typeparam name="T">Type of the operand.</typeparam>
    /// <returns>The removed operand.</returns>
    public T PopOfType<T>() where T : PostScriptToken
    {
        PostScriptToken token = Pop();
        if (token is not T typedToken)
        {
            throw CreateTypeMismatch(typeof(T), token);
        }

        return typedToken;
    }

    /// <summary>
    /// Removes and returns the top operand, which must be of the specified type and allow reading.
    /// </summary>
    /// <typeparam name="T">Type of the operand.</typeparam>
    /// <returns>The removed operand.</returns>
    public T PopReadable<T>() where T : PostScriptToken
    {
        T operand = PopOfType<T>();
        operand.EnsureAccess(PostScriptAccessOperation.Read);

        return operand;
    }

    /// <summary>
    /// Removes the top operand, which must be a number, and returns its value as a real number.
    /// </summary>
    /// <returns>The value of the removed number.</returns>
    public float PopNumber() => PopOfType<PostScriptNumber>().Number;

    /// <summary>
    /// Removes the top operand, which must be an integer, and returns its value.
    /// </summary>
    /// <returns>The value of the removed integer.</returns>
    public int PopInteger() => PopOfType<PostScriptInteger>().IntegerValue;

    /// <summary>
    /// Removes the top operand, which must be an integer that is not negative, and returns its value.
    /// </summary>
    /// <returns>The value of the removed integer.</returns>
    public int PopNonNegativeInteger()
    {
        int value = PopInteger();
        if (value < 0)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "operand is negative");
        }

        return value;
    }

    /// <summary>
    /// Pushes the top operand again.
    /// </summary>
    public void Duplicate() => Push(Peek());

    /// <summary>
    /// Exchanges the two top operands.
    /// </summary>
    public void Exchange()
    {
        Ensure(2);

        Entry top =Entries[Count - 1];
        Entries[Count - 1] = Entries[Count - 2];
        Entries[Count - 2] = top;
    }

    /// <summary>
    /// Pushes the operand at the specified depth again.
    /// </summary>
    /// <param name="depth">Depth of the operand, 0 being the top of the stack.</param>
    public void Index(int depth)
    {
        if (depth < 0 || depth >= Count)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "index operand out of range");
        }

        Push(Entries[Count - 1 - depth].Token);
    }

    /// <summary>
    /// Pushes the top operands again, in the same order.
    /// </summary>
    /// <param name="count">Number of operands to copy.</param>
    public void Copy(int count)
    {
        if (count < 0 || count > Count)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "copy count out of range");
        }

        int start = Count - count;
        for (int i = 0; i < count; i++)
        {
            Push(Entries[start + i].Token);
        }
    }

    /// <summary>
    /// Rotates the top operands of the stack. A positive shift moves operands toward the top.
    /// </summary>
    /// <param name="count">Number of operands to rotate.</param>
    /// <param name="shift">Number of positions to move them by.</param>
    public void Roll(int count, int shift)
    {
        if (count < 0 || count > Count)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "roll segment count out of range");
        }

        if (count == 0)
        {
            return;
        }

        int start = Count - count;
        int normalized = ((shift % count) + count) % count;

        Array.Reverse(Entries, start, count);
        Array.Reverse(Entries, start, normalized);
        Array.Reverse(Entries, start + normalized, count - normalized);
    }

    /// <summary>
    /// Returns the number of operands above the topmost mark.
    /// </summary>
    /// <returns>The number of operands above the mark.</returns>
    public int CountToMark()
    {
        int top = Count - 1;
        for (int i = top; i >= 0; i--)
        {
            if (Entries[i].Token is PostScriptMark)
            {
                return top - i;
            }
        }

        throw new PostScriptException(PostScriptError.UnmatchedMark, "no mark on the stack");
    }

    /// <summary>
    /// Removes the operands above the topmost mark, and the mark.
    /// </summary>
    /// <returns>The removed operands above the mark, the lowest one first.</returns>
    public PostScriptToken[] PopToMark()
    {
        PostScriptToken[] operands = Pop(CountToMark());
        Pop();

        return operands;
    }

    /// <summary>
    /// Removes the operands above the topmost mark, and the mark.
    /// </summary>
    public void ClearToMark()
    {
        while (Count > 0)
        {
            if (Pop() is PostScriptMark)
            {
                return;
            }
        }

        throw new PostScriptException(PostScriptError.UnmatchedMark, "no mark on the stack");
    }

    /// <summary>
    /// Removes all operands.
    /// </summary>
    public void Clear() => Count = 0;

    /// <summary>
    /// Brings back the operands an operator has removed before it failed.
    /// Only valid when the operator has not pushed anything in their place.
    /// </summary>
    /// <param name="count">Number of operands before the operator was executed.</param>
    public void Restore(int count) => Count = count;

    private static PostScriptException CreateTypeMismatch(Type expected, PostScriptToken token)
        => new(PostScriptError.TypeCheck, "expected " + expected.Name + ", got " + token);
}
