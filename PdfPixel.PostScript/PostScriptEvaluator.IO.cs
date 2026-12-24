using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokenization;
using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

// File operators needed for font programs. The only files are the programs that are evaluated.
public partial class PostScriptEvaluator
{
    private void ExecuteFile(PostScriptFile file, PostScriptExecutionState state)
    {
        PostScriptTokenizer tokenizer = new(_logger);
        PostScriptToken? token;

        state.ExecutedObjects.Push(file);

        do
        {
            token = ReadObject(tokenizer, file.Value);

            if (token != null)
            {
                int position = file.Value.Position;
                EvaluateReadObject(token, state);

                if (file.Value.Position != position && state.Status == PostScriptExecutionStatus.Running)
                {
                    RecoverBinaryBlock(file.Value, state);
                }
            }
        }
        while (token != null && state.Status == PostScriptExecutionStatus.Running);

        HandleTokenizationError(tokenizer, file, state);

        state.ExecutedObjects.Pop();
    }

    private static PostScriptToken? ReadObject(PostScriptTokenizer tokenizer, PostScriptFileValue file)
    {
        if (file.IsClosed)
        {
            return null;
        }

        int position = file.Position;
        PostScriptToken? token = tokenizer.ReadObject(file.Data.Span, ref position);
        file.Position = position;

        return token;
    }

    /// <summary>
    /// Continues after the binary data of a charstring or a subroutine, which the program has read as a string
    /// above its key, when the font is invalid there.
    /// </summary>
    private void RecoverBinaryBlock(PostScriptFileValue file, PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;

        if (stack.Count < 2 || stack.Peek() is not PostScriptString)
        {
            return;
        }

        PostScriptToken block = stack.Pop();
        PostScriptToken key = stack.Peek();
        stack.Push(block);

        // The key of a charstring is a glyph name, that of a subroutine an index into an array.
        if (key is not PostScriptLiteralName && key is not PostScriptInteger)
        {
            return;
        }

        int skippedCount = PostScriptBinaryBlockRecovery.SkipLeftoverData(file);

        if (skippedCount > 0)
        {
            _logger.LogWarning("Binary block declared length falls {ByteCount} bytes short of its data.", skippedCount);
        }

        if (PostScriptBinaryBlockRecovery.IsStoreOperatorMissing(file))
        {
            PostScriptOperator storeOperator = (key is PostScriptLiteralName) ? PostScriptOperator.Def : PostScriptOperator.Put;
            ExecuteName(new PostScriptExecutableName(storeOperator), state);
        }
    }

    private static void ReadOperator(PostScriptOperandStack stack)
    {
        PostScriptFileValue file = stack.PopReadable<PostScriptFile>().Value;
        ReadOnlySpan<byte> data = file.GetRemainingData().Span;

        if (data.Length > 0)
        {
            file.Position++;
            stack.Push(new PostScriptInteger(data[0]));
        }

        stack.Push(new PostScriptBoolean(data.Length > 0));
    }

    private static void ReadStringOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptString buffer = PopWritableString(stack);
        PostScriptFileValue file = stack.PopReadable<PostScriptFile>().Value;

        if (buffer.Length == 0)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "string to read into is empty");
        }

        ReadOnlySpan<byte> data = file.GetRemainingData().Span;
        int count = Math.Min(data.Length, buffer.Length);
        data.Slice(0, count).CopyTo(buffer.Data);
        file.Position += count;

        PushReadPart(stack, buffer, count, isComplete: count == buffer.Length);
    }

    private static void ReadHexStringOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptString buffer = PopWritableString(stack);
        PostScriptFileValue file = stack.PopReadable<PostScriptFile>().Value;
        int position = 0;
        int count = PostScriptStringReader.ReadHexadecimalDigits(file.GetRemainingData().Span, ref position, buffer.Data);
        file.Position += position;

        PushReadPart(stack, buffer, count, isComplete: count == buffer.Length);
    }

    private static void ReadLineOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptString buffer = PopWritableString(stack);
        PostScriptFileValue file = stack.PopReadable<PostScriptFile>().Value;
        ReadOnlySpan<byte> data = file.GetRemainingData().Span;
        int count = PostScriptCharacters.FindLineEnd(data, 0);

        if (count > buffer.Length)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "line is longer than the string to read into");
        }

        data.Slice(0, count).CopyTo(buffer.Data);
        int position = count;
        bool isComplete = PostScriptCharacters.SkipLineEnd(data, ref position);
        file.Position += position;

        PushReadPart(stack, buffer, count, isComplete);
    }

    private static PostScriptString PopWritableString(PostScriptOperandStack stack)
    {
        PostScriptString text = stack.PopOfType<PostScriptString>();
        text.EnsureAccess(PostScriptAccessOperation.Modify);

        return text;
    }

    private static void PushReadPart(PostScriptOperandStack stack, PostScriptString buffer, int count, bool isComplete)
    {
        stack.Push(buffer.GetInterval(0, count));
        stack.Push(new PostScriptBoolean(isComplete));
    }

    private void CloseFileOperator(PostScriptOperandStack stack)
    {
        PostScriptToken operand = stack.Pop();

        if (operand is PostScriptFile file)
        {
            file.Value.IsClosed = true;
        }
        else
        {
            EnsureUnsupportedResult(operand);
        }
    }

    private void EexecOperator(PostScriptExecutionState state)
    {
        PostScriptToken source = state.Stack.PopReadable<PostScriptToken>();

        switch (source)
        {
            case PostScriptFile file:
            {
                PostScriptEncryptedProgram program = new(file.Value.GetRemainingData());
                PostScriptFile decryptedFile = program.Decrypt();
                ExecuteDecryptedFile(decryptedFile, state);

                // What follows the encrypted part is not encrypted.
                file.Value.Position += program.GetEncryptedLength(decryptedFile.Position);
                break;
            }
            case PostScriptString text:
            {
                PostScriptEncryptedProgram program = new(text.Data.ToArray());
                ExecuteDecryptedFile(program.Decrypt(), state);
                break;
            }
            default:
            {
                EnsureUnsupportedResult(source);
                break;
            }
        }
    }

    private void ExecuteDecryptedFile(PostScriptFile file, PostScriptExecutionState state)
    {
        PostScriptDictionaryStack dictionaries = state.Dictionaries;

        dictionaries.Push(_systemDict);
        ExecuteFile(file, state);

        // The program can have removed the dictionary itself.
        if (dictionaries.Peek() == _systemDict)
        {
            dictionaries.Pop();
        }
    }
}
