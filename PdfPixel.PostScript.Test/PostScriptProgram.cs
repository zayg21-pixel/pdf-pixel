using Microsoft.Extensions.Logging.Abstractions;
using PdfPixel.PostScript.Compiler;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PdfPixel.PostScript.Test;

internal static class PostScriptProgram
{
    public const string NotImplemented = "Not implemented";
    public const string UnknownNamesAccepted = "Unknown names are accepted on purpose";

    private const float MaximumExactReal = 1e10f;

    public static string Run(string program)
    {
        PostScriptOperandStack stack = new();
        CreateEvaluator(program, appendExec: false).EvaluateTokens(stack);

        return FormatAll(Enumerable.Range(0, stack.Count).Select(index => stack[index]));
    }

    public static float? RunFunction(string program, float input)
    {
        PostScriptInstructionEvaluator? function = CreateEvaluator("{" + program + "}", appendExec: true).Compile(1, 1);

        if (function == null)
        {
            return null;
        }

        float output = 0;
        function.Evaluate(ref input, ref output);
        return output;
    }

    private static PostScriptEvaluator CreateEvaluator(string program, bool appendExec)
        => new(Encoding.Latin1.GetBytes(program), appendExec, NullLogger<PostScriptEvaluator>.Instance);

    private static string FormatAll(IEnumerable<PostScriptToken> tokens) => string.Join(" ", tokens.Select(Format));

    private static string Format(PostScriptToken token)
    {
        return token switch
        {
            PostScriptInteger integer => integer.IntegerValue.ToString(CultureInfo.InvariantCulture),
            PostScriptReal real => FormatReal(real.Number),
            PostScriptBoolean boolean => (boolean.BooleanValue) ? "true" : "false",
            PostScriptString text => "(" + text.ToText().Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)") + ")",
            PostScriptLiteralName name => "/" + name.Name,
            PostScriptExecutableName name => name.Name.Text,
            PostScriptBuiltInOperator builtIn => "--" + builtIn.Name.Text + "--",
            PostScriptArray array => "[" + FormatAll(array.Elements.ToArray()) + "]",
            PostScriptProcedure procedure => "{" + FormatAll(procedure.Elements.ToArray()) + "}",
            PostScriptMark => "mark",
            PostScriptNull => "null",
            _ => token.GetType().Name
        };
    }

    private static string FormatReal(float value)
    {
        if (value == 0)
        {
            return "0.0";
        }

        bool isExact = MathF.Abs(value) < MaximumExactReal && value == MathF.Truncate(value);
        string text = value.ToString((isExact) ? "F0" : "G6", CultureInfo.InvariantCulture);
        return (text.Contains('.') || text.Contains('E')) ? text : text + ".0";
    }
}
