using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript.Compiler;

public sealed partial class PostScriptExpressionCompiler
{
    private static PostScriptCompilationStatus BuildOperatorFlow(string name, Stack<Expression> stack, ParameterExpression argsParam, IReadOnlyList<string> parameterNames)
    {
        switch (name)
        {
            case "if":
            {
                if (stack.Count < 2)
                {
                    return PostScriptCompilationStatus.Invalid;
                }

                Expression procExpr = stack.Pop();
                Expression condExpr = stack.Pop();
                if (procExpr is ConstantExpression ce && ce.Value is PostScriptProcedure proc && !IsProcedure(condExpr))
                {
                    Stack<Expression> blockStack = new(stack.Reverse());
                    PostScriptCompilationStatus status = CompileBlockStack(proc, blockStack, argsParam, parameterNames);
                    if (status != PostScriptCompilationStatus.Compiled)
                    {
                        return status;
                    }

                    return MergeTrueStack(EnsureBool(condExpr), blockStack, stack);
                }

                return PostScriptCompilationStatus.Invalid;
            }
            case "ifelse":
            {
                if (stack.Count < 3)
                {
                    return PostScriptCompilationStatus.Invalid;
                }

                Expression falseProcExpr = stack.Pop();
                Expression trueProcExpr = stack.Pop();
                Expression condExpr = stack.Pop();
                if (falseProcExpr is ConstantExpression cf
                    && cf.Value is PostScriptProcedure falseProc
                    && trueProcExpr is ConstantExpression ct
                    && ct.Value is PostScriptProcedure trueProc
                    && !IsProcedure(condExpr))
                {
                    Stack<Expression> trueStack = new(stack.Reverse());
                    PostScriptCompilationStatus trueStatus = CompileBlockStack(trueProc, trueStack, argsParam, parameterNames);
                    if (trueStatus != PostScriptCompilationStatus.Compiled)
                    {
                        return trueStatus;
                    }

                    PostScriptCompilationStatus falseStatus = CompileBlockStack(falseProc, stack, argsParam, parameterNames);
                    if (falseStatus != PostScriptCompilationStatus.Compiled)
                    {
                        return falseStatus;
                    }

                    return MergeTrueStack(EnsureBool(condExpr), trueStack, stack);
                }

                return PostScriptCompilationStatus.Invalid;
            }
        }

        return PostScriptCompilationStatus.Invalid;
    }

    // The stack holds the values used when the condition is false.
    private static PostScriptCompilationStatus MergeTrueStack(Expression condition, Stack<Expression> trueStack, Stack<Expression> stack)
    {
        if (trueStack.Count != stack.Count)
        {
            return PostScriptCompilationStatus.NotSupported;
        }

        var buffer = new Expression[stack.Count];
        for (int i = buffer.Length - 1; i >= 0; i--)
        {
            Expression trueValue = trueStack.Pop();
            Expression falseValue = stack.Pop();

            if (trueValue == falseValue)
            {
                buffer[i] = falseValue;
            }
            else if (IsProcedure(trueValue) || IsProcedure(falseValue))
            {
                return PostScriptCompilationStatus.Invalid;
            }
            else if (trueValue.Type == falseValue.Type)
            {
                buffer[i] = Expression.Condition(condition, trueValue, falseValue);
            }
            else
            {
                buffer[i] = Expression.Condition(condition, EnsureFloat(trueValue), EnsureFloat(falseValue));
            }
        }

        for (int i = 0; i < buffer.Length; i++)
        {
            stack.Push(buffer[i]);
        }

        return PostScriptCompilationStatus.Compiled;
    }

    private static PostScriptCompilationStatus CompileBlockStack(PostScriptProcedure proc, Stack<Expression> resultStack, ParameterExpression argsParam, IReadOnlyList<string> parameterNames)
    {
        foreach (PostScriptToken token in proc.Tokens)
        {
            if (token is PostScriptNumber n)
            {
                resultStack.Push(Expression.Constant(n.Number, typeof(float)));
                continue;
            }

            if (token is PostScriptBoolean b)
            {
                resultStack.Push(Expression.Constant(b.BooleanValue));
                continue;
            }

            if (token is PostScriptLiteralName ln)
            {
                int index = IndexOf(parameterNames, ln.Name);
                if (index < 0)
                {
                    return PostScriptCompilationStatus.Invalid;
                }

                resultStack.Push(ReadInput(argsParam, index));
                continue;
            }

            if (token is PostScriptProcedure innerProc)
            {
                // Push procedure block marker; consumed by flow-control operators (e.g., if/ifelse)
                resultStack.Push(Expression.Constant(innerProc, typeof(PostScriptProcedure)));
                continue;
            }

            if (token is PostScriptExecutableName ex)
            {
                PostScriptCompilationStatus status = BuildOperator(ex.Name.Text, resultStack, argsParam, parameterNames);
                if (status != PostScriptCompilationStatus.Compiled)
                {
                    return status;
                }

                continue;
            }

            return PostScriptCompilationStatus.Invalid;
        }

        return PostScriptCompilationStatus.Compiled;
    }
}

