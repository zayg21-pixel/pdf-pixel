using PdfPixel.PostScript.Tokenization;
using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    // Limit of the PostScript Language Reference, Table B.1.
    private const int MaximumStringLength = 65535;

    private const int DecimalRadix = 10;

    private static void StringOperator(PostScriptOperandStack stack)
    {
        int length = stack.PopNonNegativeInteger();
        if (length > MaximumStringLength)
        {
            throw new InvalidOperationException("limitcheck: string too long");
        }

        stack.Push(new PostScriptString(new byte[length]));
    }

    private static void TypeOperator(PostScriptOperandStack stack)
    {
        PostScriptToken operand = stack.Pop();

        string typeName = operand switch
        {
            PostScriptInteger => "integertype",
            PostScriptReal => "realtype",
            PostScriptBoolean => "booleantype",
            PostScriptCollection => "arraytype",
            PostScriptString or PostScriptBinaryString => "stringtype",
            PostScriptDictionary => "dicttype",
            PostScriptLiteralName or PostScriptExecutableName => "nametype",
            PostScriptBuiltInOperator => "operatortype",
            PostScriptFile => "filetype",
            PostScriptMark => "marktype",
            PostScriptNull => "nulltype",
            PostScriptSave => "savetype",
            _ => throw new InvalidOperationException("typecheck: object of an unknown type: " + operand.GetType().Name)
        };

        stack.Push(new PostScriptExecutableName(typeName));
    }

    private static void ReadCheckOperator(PostScriptOperandStack stack)
    {
        PostScriptAccess access = PopAccessLevel(stack);
        stack.Push(new PostScriptBoolean(access == PostScriptAccess.Normal || access == PostScriptAccess.ReadOnly));
    }

    private static void WriteCheckOperator(PostScriptOperandStack stack)
    {
        PostScriptAccess access = PopAccessLevel(stack);
        stack.Push(new PostScriptBoolean(access == PostScriptAccess.Normal));
    }

    private static PostScriptAccess PopAccessLevel(PostScriptOperandStack stack)
    {
        PostScriptToken operand = stack.Pop();

        if (operand is not PostScriptComposite && operand is not PostScriptFile)
        {
            throw new InvalidOperationException("typecheck: operand has no access: " + operand.GetType().Name);
        }

        return operand.AccessLevel;
    }

    private static void ConvertToNameOperator(PostScriptOperandStack stack)
    {
        PostScriptString text = stack.PopOfType<PostScriptString>();
        text.EnsureAccess(PostScriptAccessOperation.Read);

        stack.Push(new PostScriptLiteralName(text.ToText()).WithExecutable(text.IsExecutable));
    }

    private static void ConvertToStringOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);
        PostScriptString destination = stack.PopOfType<PostScriptString>();
        PostScriptString text = GetTextRepresentation(stack.Pop());

        stack.Push(destination.CopyFrom(text));
    }

    private static void ConvertToRadixStringOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(3);
        PostScriptString destination = stack.PopOfType<PostScriptString>();
        int radix = stack.PopInteger();
        PostScriptNumber number = stack.PopOfType<PostScriptNumber>();

        if (radix < PostScriptNumberParser.MinimumRadix || radix > PostScriptNumberParser.MaximumRadix)
        {
            throw new InvalidOperationException("rangecheck: radix out of range");
        }

        string text = (radix == DecimalRadix)
            ? PostScriptNumberFormatter.Format(number)
            : PostScriptNumberFormatter.FormatRadix((int)number, radix);

        stack.Push(destination.CopyFrom(PostScriptString.FromText(text)));
    }

    private static PostScriptString GetTextRepresentation(PostScriptToken operand)
    {
        switch (operand)
        {
            case PostScriptString text:
            {
                text.EnsureAccess(PostScriptAccessOperation.Read);
                return text;
            }
            case PostScriptBinaryString binaryString:
            {
                binaryString.EnsureAccess(PostScriptAccessOperation.Read);
                return new PostScriptString(binaryString.Data);
            }
            case PostScriptNumber number:
            {
                return PostScriptString.FromText(PostScriptNumberFormatter.Format(number));
            }
            case PostScriptBoolean boolean:
            {
                return PostScriptString.FromText((boolean.BooleanValue) ? "true" : "false");
            }
            case PostScriptLiteralName literalName:
            {
                return PostScriptString.FromText(literalName.Name);
            }
            case PostScriptExecutableName executableName:
            {
                return PostScriptString.FromText(executableName.Name.Text);
            }
            case PostScriptBuiltInOperator builtIn:
            {
                return PostScriptString.FromText(builtIn.Name.Text);
            }
            default:
            {
                return PostScriptString.FromText("--nostringval--");
            }
        }
    }
}
