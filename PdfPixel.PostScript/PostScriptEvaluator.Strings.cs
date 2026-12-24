using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokenization;
using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private static void GetIntervalOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(3);
        int count = stack.PopInteger();
        int index = stack.PopInteger();
        PostScriptSequence source = stack.PopOfType<PostScriptSequence>();

        stack.Push(source.GetInterval(index, count));
    }

    private static void PutIntervalOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(3);
        PostScriptSequence source = stack.PopOfType<PostScriptSequence>();
        int index = stack.PopInteger();
        PostScriptSequence destination = stack.PopOfType<PostScriptSequence>();

        destination.PutInterval(index, source);
    }

    private static void SearchOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptString pattern = stack.PopReadable<PostScriptString>();
        PostScriptString text = stack.PopReadable<PostScriptString>();
        int matchStart = text.Data.IndexOf(pattern.Data);

        if (matchStart >= 0)
        {
            PushMatch(stack, text, matchStart, pattern.Length);
            stack.Push(text.GetInterval(0, matchStart));
        }
        else
        {
            stack.Push(text);
        }

        stack.Push(new PostScriptBoolean(matchStart >= 0));
    }

    private static void AnchorSearchOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptString pattern = stack.PopReadable<PostScriptString>();
        PostScriptString text = stack.PopReadable<PostScriptString>();
        bool isMatch = text.Data.StartsWith(pattern.Data);

        if (isMatch)
        {
            PushMatch(stack, text, 0, pattern.Length);
        }
        else
        {
            stack.Push(text);
        }

        stack.Push(new PostScriptBoolean(isMatch));
    }

    /// <summary>
    /// Pushes the part of a string after a match, then the match.
    /// </summary>
    private static void PushMatch(PostScriptOperandStack stack, PostScriptString text, int start, int length)
    {
        int end = start + length;

        stack.Push(text.GetInterval(end, text.Length - end));
        stack.Push(text.GetInterval(start, length));
    }

    private void TokenOperator(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        PostScriptToken source = stack.PopReadable<PostScriptToken>();
        PostScriptTokenizer tokenizer = new(_logger);
        PostScriptToken? token;
        PostScriptSequence? remainingText = null;

        switch (source)
        {
            case PostScriptFile file:
            {
                token = ReadObject(tokenizer, file.Value);
                break;
            }
            case PostScriptString text:
            {
                int position = 0;
                token = tokenizer.ReadObject(text.Data, ref position);
                remainingText = text.GetInterval(position, text.Length - position);
                break;
            }
            default:
            {
                throw new PostScriptException(PostScriptError.TypeCheck, "operand is neither a file nor a string: " + source);
            }
        }

        if (tokenizer.Error != null && tokenizer.ErrorMessage != null)
        {
            throw new PostScriptException(tokenizer.Error.Value, tokenizer.ErrorMessage);
        }

        if (token != null)
        {
            PostScriptToken completedToken = CompleteReadObject(token, state);

            if (remainingText != null)
            {
                stack.Push(remainingText);
            }

            stack.Push(completedToken);
        }

        stack.Push(new PostScriptBoolean(token != null));
    }
}
