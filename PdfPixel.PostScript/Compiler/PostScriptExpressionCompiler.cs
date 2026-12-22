using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
#if !NETSTANDARD2_0
using System.Runtime.CompilerServices;
#endif
using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript.Compiler;

/// <summary>
/// Compiles a math-only subset of PostScript procedures into expression tree delegates for PDF Functions.
/// Produces a <see cref="PostScriptFunction"/> reading the inputs in the order defined by <c>parameterNames</c>.
/// Only the operators of PDF Type 4 PostScript functions are implemented; any other makes the procedure invalid.
/// </summary>
public sealed partial class PostScriptExpressionCompiler
{
    /// <summary>
    /// Compiles a math-only PostScript procedure into a reusable vector delegate.
    /// Treats the input parameters as already pushed on the operand stack before executing tokens.
    /// The procedure is invalid when it does not leave <paramref name="outputCount"/> values.
    /// </summary>
    public PostScriptCompilationResult CompileMath(PostScriptProcedure procedure, IReadOnlyList<string> parameterNames, int outputCount)
    {
        if (procedure == null)
        {
            return new PostScriptCompilationResult(PostScriptCompilationStatus.Invalid);
        }

        if (parameterNames == null || parameterNames.Count == 0)
        {
            return new PostScriptCompilationResult(PostScriptCompilationStatus.Invalid);
        }

        ParameterExpression argsParam = Expression.Parameter(typeof(float).MakeByRefType(), "input");
        ParameterExpression bufferParam = Expression.Parameter(typeof(float).MakeByRefType(), "output");

        Stack<Expression> stack = [];

        for (int i = 0; i < parameterNames.Count; i++)
        {
            stack.Push(ReadInput(argsParam, i));
        }

        PostScriptCompilationStatus status = CompileBlockStack(procedure, stack, argsParam, parameterNames);
        if (status == PostScriptCompilationStatus.NotSupported && !HasOnlyFunctionOperators(procedure))
        {
            status = PostScriptCompilationStatus.Invalid;
        }

        if (status != PostScriptCompilationStatus.Compiled)
        {
            return new PostScriptCompilationResult(status);
        }

        if (stack.Count == 0 || stack.Count != outputCount || stack.Any(IsProcedure))
        {
            return new PostScriptCompilationResult(PostScriptCompilationStatus.Invalid);
        }

#if !NETSTANDARD2_0
        // Without dynamic code, expressions are interpreted and cannot read past a by-reference parameter.
        if (!RuntimeFeature.IsDynamicCodeSupported)
        {
            return new PostScriptCompilationResult(PostScriptCompilationStatus.NotSupported);
        }
#endif

        List<Expression> bodyExpressions = [];

        List<Expression> temp = new(outputCount);
        while (stack.Count > 0)
        {
            temp.Add(EnsureFloat(stack.Pop()));
        }

        for (int i = 0; i < temp.Count; i++)
        {
            int targetIndex = temp.Count - 1 - i;
            bodyExpressions.Add(WriteOutput(bufferParam, targetIndex, temp[i]));
        }

        BlockExpression block = Expression.Block(bodyExpressions);
        Expression<PostScriptFunction> lambda = Expression.Lambda<PostScriptFunction>(block, argsParam, bufferParam);
        return new PostScriptCompilationResult(lambda.Compile());
    }

    private static PostScriptCompilationStatus BuildOperator(string name, Stack<Expression> stack, ParameterExpression argsParam, IReadOnlyList<string> parameterNames)
    {
        if (HasComputedStackOperand(name, stack))
        {
            return PostScriptCompilationStatus.NotSupported;
        }

        // Route to category-specific handlers. Each returns true if the operator name was handled.
        if (TryBuildOperatorStack(name, stack))
        {
            return PostScriptCompilationStatus.Compiled;
        }

        if (TryBuildOperatorMath(name, stack))
        {
            return PostScriptCompilationStatus.Compiled;
        }

        if (TryBuildOperatorLogic(name, stack))
        {
            return PostScriptCompilationStatus.Compiled;
        }

        return BuildOperatorFlow(name, stack, argsParam, parameterNames);
    }
}
