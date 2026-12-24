using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokenization;
using PdfPixel.PostScript.Tokens;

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
                if (PostScriptBinaryBlockReader.IsBlockOperator(token))
                {
                    ReadBinaryBlock(file.Value, state);
                }
                else
                {
                    EvaluateReadObject(token, state);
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
    /// Replaces the length on the stack by the binary data of a charstring or a subroutine, and stores
    /// the data when the program does not do that itself.
    /// </summary>
    private void ReadBinaryBlock(PostScriptFileValue file, PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;

        if (stack.Count == 0 || stack.Peek() is not PostScriptInteger length)
        {
            _logger.LogWarning("Binary block encountered without preceding length number.");
            return;
        }

        byte[]? data = _binaryBlockReader.Read(file, length.IntegerValue);

        if (data == null)
        {
            return;
        }

        stack.Pop();
        PostScriptToken? key = (stack.Count > 0) ? stack.Peek() : null;
        stack.Push(state.Allocate(new PostScriptBinaryString(data)));

        if (PostScriptBinaryBlockReader.IsStoreOperatorMissing(file))
        {
            // The key of a charstring is a glyph name, that of a subroutine an index into an array.
            if (key is PostScriptLiteralName)
            {
                ExecuteName(new PostScriptExecutableName("def"), state);
            }
            else if (key is PostScriptInteger)
            {
                ExecuteName(new PostScriptExecutableName("put"), state);
            }
        }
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

    // The encrypted part is evaluated as a program of its own.
    private void EexecOperator(PostScriptOperandStack stack)
    {
        PostScriptToken source = stack.Pop();

        if (source is not PostScriptFile && source is not PostScriptString)
        {
            EnsureUnsupportedResult(source);
        }
    }
}
