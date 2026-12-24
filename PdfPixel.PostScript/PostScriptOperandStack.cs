using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

/// <summary>
/// Operand stack of a PostScript program. Operands are indexed from the bottom of the stack.
/// </summary>
public sealed class PostScriptOperandStack
{
    private const int InitialCapacity = 16;

    private Operand[] _operands = new Operand[InitialCapacity];

    /// <summary>
    /// Gets the number of operands on the stack.
    /// </summary>
    public int Count { get; private set; }

    /// <summary>
    /// Gets the operand at the specified index, 0 being the bottom of the stack.
    /// </summary>
    /// <param name="index">Index of the operand.</param>
    public PostScriptToken this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return _operands[index].Token;
        }
    }

    /// <summary>
    /// Pushes an operand onto the top of the stack.
    /// </summary>
    /// <param name="token">The operand to push.</param>
    public void Push(PostScriptToken token)
    {
        if (Count == _operands.Length)
        {
            Array.Resize(ref _operands, _operands.Length * 2);
        }

        _operands[Count] = new Operand(token);
        Count++;
    }

    /// <summary>
    /// Removes and returns the operand on the top of the stack.
    /// </summary>
    /// <returns>The removed operand.</returns>
    public PostScriptToken Pop()
    {
        PostScriptToken token = Peek();
        Count--;

        return token;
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
    /// Returns the operand on the top of the stack.
    /// </summary>
    /// <returns>The top operand.</returns>
    public PostScriptToken Peek()
    {
        Ensure(1);

        return _operands[Count - 1].Token;
    }

    /// <summary>
    /// Throws when the stack holds fewer operands than required.
    /// </summary>
    /// <param name="required">Number of operands required.</param>
    public void Ensure(int required)
    {
        if (Count < required)
        {
            throw new PostScriptException(PostScriptError.StackUnderflow, "too few operands");
        }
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

        Operand top = _operands[Count - 1];
        _operands[Count - 1] = _operands[Count - 2];
        _operands[Count - 2] = top;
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

        Push(_operands[Count - 1 - depth].Token);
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
            Push(_operands[start + i].Token);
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

        Array.Reverse(_operands, start, count);
        Array.Reverse(_operands, start, normalized);
        Array.Reverse(_operands, start + normalized, count - normalized);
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
            if (_operands[i].Token is PostScriptMark)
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

    // Arrays of a struct are written without the covariance check an array of tokens needs.
    private readonly struct Operand
    {
        public Operand(PostScriptToken token) => Token = token;

        public PostScriptToken Token { get; }
    }
}
