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

    public static string Run(params string[] programs)
    {
        PostScriptEvaluator evaluator = new(NullLogger<PostScriptEvaluator>.Instance);

        foreach (string program in programs)
        {
            evaluator.Evaluate(new PostScriptFile(Encoding.Latin1.GetBytes(program)));
        }

        return FormatAll(evaluator.OperandStack.ToArray());
    }

    public static string RunForOutput(string program)
    {
        PostScriptTestOutput output = new();
        PostScriptEvaluator evaluator = new(NullLogger<PostScriptEvaluator>.Instance, output);
        evaluator.Evaluate(new PostScriptFile(Encoding.Latin1.GetBytes(program)));

        return output.Text;
    }

    public static float? RunFunction(string program, float input)
    {
        byte[] code = Encoding.Latin1.GetBytes("{" + program + "}");
        PostScriptInstructionEvaluator? function = PostScriptEvaluator.Compile(code, 1, 1, NullLogger.Instance);

        if (function == null)
        {
            return null;
        }

        float output = 0;
        function.Evaluate(ref input, ref output);
        return output;
    }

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
