using PdfPixel.Geometry;
using PdfPixel.PostScript.Graphics;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private const int MatrixLength = 6;

    private static void MatrixOperator(PostScriptExecutionState state)
    {
        PostScriptArray array = CreateArray(CreateMatrixElements(PdfMatrix.Identity), state);
        state.Stack.Push(array);
    }

    /// <summary>
    /// Replaces the elements of the matrix on the stack.
    /// </summary>
    private static void FillMatrixOperator(PostScriptOperandStack stack, in PdfMatrix matrix)
    {
        PostScriptCollection array = stack.PopOfType<PostScriptCollection>();
        PushMatrix(stack, array, matrix);
    }

    private static void ConcatMatrixOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(3);

        PostScriptCollection target = stack.PopOfType<PostScriptCollection>();
        PdfMatrix second = PopMatrix(stack);
        PdfMatrix first = PopMatrix(stack);

        PushMatrix(stack, target, first.PostConcat(second));
    }

    private static void InvertMatrixOperator(PostScriptOperandStack stack)
    {
        stack.Ensure(2);

        PostScriptCollection target = stack.PopOfType<PostScriptCollection>();
        PdfMatrix matrix = PopMatrix(stack);

        PushMatrix(stack, target, Invert(matrix));
    }

    private static void ConcatOperator(PostScriptExecutionState state) => Transform(state.Graphics.Current, PopMatrix(state.Stack));

    private static void TranslateOperator(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        PostScriptCollection? target = PopOptionalArray(stack);
        PdfPoint offset = PopPoint(stack);

        ApplyTransformation(state, target, PdfMatrix.CreateTranslation(offset.X, offset.Y));
    }

    private static void ScaleOperator(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        PostScriptCollection? target = PopOptionalArray(stack);
        PdfPoint scale = PopPoint(stack);

        ApplyTransformation(state, target, PdfMatrix.CreateScale(scale.X, scale.Y));
    }

    private static void RotateOperator(PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;
        PostScriptCollection? target = PopOptionalArray(stack);
        float angle = stack.PopNumber();

        ApplyTransformation(state, target, PdfMatrix.CreateRotationDegrees(angle));
    }

    /// <summary>
    /// Maps a point by the matrix on the stack, or by the current one when there is none.
    /// </summary>
    private static void TransformOperator(PostScriptExecutionState state, bool isInverse, bool isDistance)
    {
        PostScriptOperandStack stack = state.Stack;
        PostScriptCollection? array = PopOptionalArray(stack);
        PdfMatrix matrix = (array == null) ? state.Graphics.Current.Matrix : ReadMatrix(array);
        PdfPoint point = PopPoint(stack);

        if (isDistance)
        {
            matrix = new PdfMatrix(matrix.ScaleX, matrix.SkewX, 0, matrix.SkewY, matrix.ScaleY, 0);
        }

        if (isInverse)
        {
            matrix = Invert(matrix);
        }

        PdfPoint result = matrix.MapPoint(point);
        EnsureResult(result.X);
        EnsureResult(result.Y);

        stack.Push(new PostScriptReal(result.X));
        stack.Push(new PostScriptReal(result.Y));
    }

    /// <summary>
    /// Stores a transformation into an array and pushes it, or without an array adds it to the current matrix.
    /// </summary>
    private static void ApplyTransformation(PostScriptExecutionState state, PostScriptCollection? target, in PdfMatrix transformation)
    {
        if (target == null)
        {
            Transform(state.Graphics.Current, transformation);
        }
        else
        {
            PushMatrix(state.Stack, target, transformation);
        }
    }

    private static void Transform(PostScriptGraphicsState graphicsState, in PdfMatrix transformation)
    {
        PdfMatrix matrix = graphicsState.Matrix.PreConcat(transformation);
        EnsureResult(matrix);

        graphicsState.Matrix = matrix;
    }

    private static PostScriptCollection? PopOptionalArray(PostScriptOperandStack stack)
        => (stack.Peek() is PostScriptCollection) ? stack.PopOfType<PostScriptCollection>() : null;

    private static PdfPoint PopPoint(PostScriptOperandStack stack)
    {
        stack.Ensure(2);

        float y = stack.PopNumber();
        float x = stack.PopNumber();

        return new PdfPoint(x, y);
    }

    private static PdfMatrix PopMatrix(PostScriptOperandStack stack) => ReadMatrix(stack.PopOfType<PostScriptCollection>());

    private static PdfMatrix ReadMatrix(PostScriptCollection array)
    {
        array.EnsureAccess(PostScriptAccessOperation.Read);
        EnsureMatrixLength(array);

        return new PdfMatrix(
            scaleX: ReadMatrixElement(array, 0),
            skewX: ReadMatrixElement(array, 2),
            translateX: ReadMatrixElement(array, 4),
            skewY: ReadMatrixElement(array, 1),
            scaleY: ReadMatrixElement(array, 3),
            translateY: ReadMatrixElement(array, 5));
    }

    private static float ReadMatrixElement(PostScriptCollection array, int index)
    {
        PostScriptToken element = array.Elements[index];

        if (element is not PostScriptNumber number)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "matrix element is not a number: " + element);
        }

        return number.Number;
    }

    /// <summary>
    /// Stores a matrix into an array and pushes the array.
    /// </summary>
    private static void PushMatrix(PostScriptOperandStack stack, PostScriptCollection target, in PdfMatrix matrix)
    {
        EnsureMatrixLength(target);
        EnsureResult(matrix);

        target.SetElements(CreateMatrixElements(matrix));
        stack.Push(target);
    }

    private static PostScriptToken[] CreateMatrixElements(in PdfMatrix matrix)
    {
        return
        [
            new PostScriptReal(matrix.ScaleX),
            new PostScriptReal(matrix.SkewY),
            new PostScriptReal(matrix.SkewX),
            new PostScriptReal(matrix.ScaleY),
            new PostScriptReal(matrix.TranslateX),
            new PostScriptReal(matrix.TranslateY)
        ];
    }

    private static PdfMatrix Invert(in PdfMatrix matrix)
    {
        if (matrix.Determinant == 0f)
        {
            throw new PostScriptException(PostScriptError.UndefinedResult, "matrix has no inverse: " + matrix);
        }

        return matrix.Invert();
    }

    private static void EnsureMatrixLength(PostScriptCollection array)
    {
        if (array.Length != MatrixLength)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "matrix does not have six elements: " + array.Length);
        }
    }

    private static void EnsureResult(in PdfMatrix matrix)
    {
        EnsureResult(matrix.ScaleX);
        EnsureResult(matrix.SkewY);
        EnsureResult(matrix.SkewX);
        EnsureResult(matrix.ScaleY);
        EnsureResult(matrix.TranslateX);
        EnsureResult(matrix.TranslateY);
    }
}
