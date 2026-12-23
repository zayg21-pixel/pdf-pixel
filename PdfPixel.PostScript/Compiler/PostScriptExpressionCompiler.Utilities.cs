using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript.Compiler;

public sealed partial class PostScriptExpressionCompiler
{
    private delegate float ReadValue(ref float values, int index);

    private delegate void WriteValue(ref float values, int index, float value);

    private static readonly MethodInfo ReadMethod = ((ReadValue)Read).Method;
    private static readonly MethodInfo WriteMethod = ((WriteValue)Write).Method;

    // The operators of Type 4 functions (ISO 32000-2, Table 42).
    private static readonly HashSet<string> FunctionOperators =
    [
        "abs", "add", "atan", "ceiling", "cos", "cvi", "cvr", "div", "exp", "floor", "idiv", "ln", "log", "mod", "mul", "neg",
        "round", "sin", "sqrt", "sub", "truncate",
        "and", "bitshift", "eq", "false", "ge", "gt", "le", "lt", "ne", "not", "or", "true", "xor",
        "if", "ifelse",
        "copy", "dup", "exch", "index", "pop", "roll"
    ];

    private static bool HasOnlyFunctionOperators(PostScriptProcedure procedure)
    {
        foreach (PostScriptToken token in procedure.Tokens)
        {
            if (token is PostScriptExecutableName operatorName && !FunctionOperators.Contains(operatorName.Name.Text))
            {
                return false;
            }

            if (token is PostScriptProcedure innerProcedure && !HasOnlyFunctionOperators(innerProcedure))
            {
                return false;
            }
        }

        return true;
    }

    private static int IndexOf(IReadOnlyList<string> names, string name)
    {
        for (int i = 0; i < names.Count; i++)
        {
            if (string.Equals(names[i], name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static MethodCallExpression ReadInput(ParameterExpression input, int index)
        => Expression.Call(ReadMethod, input, Expression.Constant(index));

    private static MethodCallExpression WriteOutput(ParameterExpression output, int index, Expression value)
        => Expression.Call(WriteMethod, output, Expression.Constant(index), value);

    private static float Read(ref float values, int index) => Unsafe.Add(ref values, index);

    private static void Write(ref float values, int index, float value) => Unsafe.Add(ref values, index) = value;

    private static bool IsProcedure(Expression expr) => expr.Type == typeof(PostScriptProcedure);

    private static Expression EnsureFloat(Expression expr)
    {
        if (expr.Type == typeof(float))
        {
            return expr;
        }

        if (expr.Type == typeof(double))
        {
            return Expression.Convert(expr, typeof(float));
        }

        if (expr.Type == typeof(bool))
        {
            return Expression.Condition(expr, Expression.Constant(1f), Expression.Constant(0f));
        }

        throw new InvalidOperationException("Unsupported expression type for numeric result: " + expr.Type);
    }

    private static Expression EnsureBool(Expression expr)
    {
        if (expr.Type == typeof(bool))
        {
            return expr;
        }

        return Expression.NotEqual(EnsureFloat(expr), Expression.Constant(0f));
    }
}
