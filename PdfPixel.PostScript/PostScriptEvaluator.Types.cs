using PdfPixel.PostScript.Names;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokenization;
using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private const int DecimalRadix = 10;
    private const string NoTextRepresentation = "--nostringval--";

    private static PostScriptExecutableName GetTypeName(PostScriptToken operand)
    {
        string typeName = operand switch
        {
            PostScriptInteger => PostScriptTypeNames.Integer,
            PostScriptReal => PostScriptTypeNames.Real,
            PostScriptBoolean => PostScriptTypeNames.Boolean,
            PostScriptCollection { IsPacked: true } => PostScriptTypeNames.PackedArray,
            PostScriptCollection => PostScriptTypeNames.Array,
            PostScriptString => PostScriptTypeNames.String,
            PostScriptDictionary => PostScriptTypeNames.Dictionary,
            PostScriptLiteralName or PostScriptExecutableName => PostScriptTypeNames.Name,
            PostScriptBuiltInOperator => PostScriptTypeNames.Operator,
            PostScriptFile => PostScriptTypeNames.File,
            PostScriptMark => PostScriptTypeNames.Mark,
            PostScriptNull => PostScriptTypeNames.Null,
            PostScriptSave => PostScriptTypeNames.Save,
            _ => throw new InvalidOperationException("Unknown object type: " + operand.GetType().Name)
        };

        return new PostScriptExecutableName(typeName);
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
            throw new PostScriptException(PostScriptError.TypeCheck, "operand has no access: " + operand);
        }

        return operand.AccessLevel;
    }

    private static void ConvertToNameOperator(PostScriptOperandStack stack)
    {
        PostScriptString text = stack.PopReadable<PostScriptString>();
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
            throw new PostScriptException(PostScriptError.RangeCheck, "radix out of range");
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
                return PostScriptString.FromText(NoTextRepresentation);
            }
        }
    }
}
