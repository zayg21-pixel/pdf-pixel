using PdfPixel.Color;
using PdfPixel.Color.Transform;
using PdfPixel.Geometry;
using PdfPixel.Shading.Decoding;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Shading.Builder;

/// <summary>
/// Provides static methods for evaluating tensor-product Bézier surfaces and interpolating corner colors for mesh patches.
/// </summary>
internal static class MeshEvaluator
{
    // One interpolation weight per lane of a Vector4.
    private const int MaxInterpolatedVertices = 4;

    // Spiral index mapping for Type 7 tensor patch control points
    private const int P00 = 0;   // (0,0)
    private const int P10 = 11;  // (1,0)
    private const int P20 = 10;  // (2,0)
    private const int P30 = 9;   // (3,0)
    private const int P01 = 1;   // (0,1)
    private const int P11 = 12;  // (1,1)
    private const int P21 = 15;  // (2,1)
    private const int P31 = 8;   // (3,1)
    private const int P02 = 2;   // (0,2)
    private const int P12 = 13;  // (1,2)
    private const int P22 = 14;  // (2,2)
    private const int P32 = 7;   // (3,2)
    private const int P03 = 3;   // (0,3)
    private const int P13 = 4;   // (1,3)
    private const int P23 = 5;   // (2,3)
    private const int P33 = 6;   // (3,3)

    private static readonly int[] ControlPointIndexColumnMap =
    [
        P00, P01, P02, P03,
        P10, P11, P12, P13,
        P20, P21, P22, P23,
        P30, P31, P32, P33
    ];

    private static readonly int[] BoundaryControlPointColumnMap =
    [
        P00, P03, P00, P30,
        P10, P13, P01, P31,
        P20, P23, P02, P32,
        P30, P33, P03, P33
    ];

    /// <summary>
    /// Returns the subdivisions per edge of each of <paramref name="triangleCount"/> Type 4/5 triangles: at most
    /// <paramref name="tessellation"/>, fewer when the barycentric grids of all triangles would not fit 16-bit indices.
    /// </summary>
    public static int GetTriangleSubdivisions(int tessellation, int triangleCount)
    {
        int vertexBudget = (ushort.MaxValue + 1) / triangleCount;
        var safeSubdivisions = (int)MathF.Floor((MathF.Sqrt((8f * vertexBudget) + 1f) - 3f) / 2f);

        return Math.Max(1, Math.Min(tessellation, safeSubdivisions));
    }

    /// <summary>
    /// Writes the positions, colors and triangle indices of Gouraud triangle <paramref name="triangleIndex"/> with
    /// <paramref name="subdivisions"/> subdivisions per edge, interpolated from its three corners and their values.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void TessellateTriangle(
        PdfPoint[] positions,
        float[] colors,
        ushort[] indices,
        int triangleIndex,
        int subdivisions,
        PdfPoint[] corners,
        float[] cornerValues,
        MeshColorResolver colorResolver,
        IPdfExecutionObserver? observer)
    {
        int verticesPerTriangle = (subdivisions + 1) * (subdivisions + 2) / 2;
        int indicesPerTriangle = subdivisions * subdivisions * 3;
        int firstVertex = triangleIndex * verticesPerTriangle;
        int componentCount = colorResolver.ComponentCount;
        PdfPoint corner0 = corners[0];
        PdfPoint corner1 = corners[1];
        PdfPoint corner2 = corners[2];
        ref PdfPoint position = ref MemoryMarshal.GetReference(positions.AsSpan(firstVertex, verticesPerTriangle));
        Span<float> triangleColors = colors.AsSpan(firstVertex * componentCount, verticesPerTriangle * componentCount);
        int vertexIndex = 0;

        for (int rowIndex = 0; rowIndex <= subdivisions; rowIndex++)
        {
            for (int columnIndex = 0; columnIndex <= rowIndex; columnIndex++)
            {
                float weightC = columnIndex / (float)subdivisions;
                float weightB = (rowIndex - columnIndex) / (float)subdivisions;
                float weightA = 1f - weightB - weightC;

                Unsafe.Add(ref position, vertexIndex) = new PdfPoint(
                    (corner0.X * weightA) + (corner1.X * weightB) + (corner2.X * weightC),
                    (corner0.Y * weightA) + (corner1.Y * weightB) + (corner2.Y * weightC));
                InterpolateVertexColors(
                    new Vector4(weightA, weightB, weightC, 0f),
                    cornerValues,
                    colorResolver,
                    triangleColors.Slice(vertexIndex * componentCount, componentCount));
                vertexIndex++;
            }

            observer?.Notify();
        }

        ref ushort index = ref MemoryMarshal.GetReference(indices.AsSpan(triangleIndex * indicesPerTriangle, indicesPerTriangle));

        for (int rowIndex = 1; rowIndex <= subdivisions; rowIndex++)
        {
            int upperRowStart = firstVertex + (rowIndex * (rowIndex - 1) / 2);
            int lowerRowStart = upperRowStart + rowIndex;

            for (int columnIndex = 0; columnIndex < rowIndex; columnIndex++)
            {
                var upper = (ushort)(upperRowStart + columnIndex);
                var lower = (ushort)(lowerRowStart + columnIndex);
                var nextLower = (ushort)(lower + 1);

                index = upper;
                Unsafe.Add(ref index, 1) = lower;
                Unsafe.Add(ref index, 2) = nextLower;

                if (columnIndex < (rowIndex - 1))
                {
                    Unsafe.Add(ref index, 3) = upper;
                    Unsafe.Add(ref index, 4) = nextLower;
                    Unsafe.Add(ref index, 5) = (ushort)(upper + 1);
                    index = ref Unsafe.Add(ref index, 6);
                }
                else
                {
                    index = ref Unsafe.Add(ref index, 3);
                }
            }
        }
    }

    /// <summary>
    /// Returns the subdivisions per axis of each of <paramref name="patchCount"/> Type 6/7 patches: at most
    /// <paramref name="tessellation"/>, fewer when the vertices of all patches would not fit 16-bit indices.
    /// </summary>
    public static int GetPatchTessellation(int tessellation, int patchCount)
    {
        var safeVertexCountPerPatch = (int)MathF.Floor(MathF.Sqrt(ushort.MaxValue / (float)patchCount));

        return Math.Max(1, Math.Min(tessellation, safeVertexCountPerPatch - 1));
    }

    /// <summary>
    /// Writes the positions, colors and triangle indices of patch <paramref name="patchIndex"/> of
    /// <paramref name="tessellation"/> subdivisions per axis, evaluated from its 12 (Type 6) or 16 (Type 7) control
    /// points and its four corners' values.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void TessellatePatch(
        PdfPoint[] positions,
        float[] colors,
        ushort[] indices,
        int patchIndex,
        int tessellation,
        PdfPoint[] points,
        float[] cornerValues,
        MeshColorResolver colorResolver,
        IPdfExecutionObserver? observer)
    {
        int vertexCountPerAxis = tessellation + 1;
        int verticesPerPatch = vertexCountPerAxis * vertexCountPerAxis;
        int indicesPerPatch = tessellation * tessellation * 6;
        int firstVertex = patchIndex * verticesPerPatch;
        int componentCount = colorResolver.ComponentCount;
        bool isTensor = points.Length == 16;
        PatchMatrices matrices = PatchMatrices.Create(points, isTensor ? ControlPointIndexColumnMap : BoundaryControlPointColumnMap);
        ref PdfPoint position = ref MemoryMarshal.GetReference(positions.AsSpan(firstVertex, verticesPerPatch));
        Span<float> patchColors = colors.AsSpan(firstVertex * componentCount, verticesPerPatch * componentCount);
        int vertexIndex = 0;

        for (int rowIndex = 0; rowIndex < vertexCountPerAxis; rowIndex++)
        {
            float v = (float)rowIndex / tessellation;
            Vector4 bv = ComputeVectorBezierCoefficients(v);

            for (int columnIndex = 0; columnIndex < vertexCountPerAxis; columnIndex++)
            {
                float u = (float)columnIndex / tessellation;
                Vector4 bu = ComputeVectorBezierCoefficients(u);

                if (isTensor)
                {
                    Unsafe.Add(ref position, vertexIndex) = EvalTensorBezier(matrices, bu, bv);
                }
                else
                {
                    Unsafe.Add(ref position, vertexIndex) = EvalCoons(u, v, matrices, bu, bv);
                }

                InterpolateCornerColors(u, v, cornerValues, colorResolver, patchColors.Slice(vertexIndex * componentCount, componentCount));
                vertexIndex++;
            }

            observer?.Notify();
        }

        ref ushort index = ref MemoryMarshal.GetReference(indices.AsSpan(patchIndex * indicesPerPatch, indicesPerPatch));

        for (int rowIndex = 0; rowIndex < tessellation; rowIndex++)
        {
            int rowVertex = firstVertex + (rowIndex * vertexCountPerAxis);

            for (int columnIndex = 0; columnIndex < tessellation; columnIndex++)
            {
                var topLeft = (ushort)(rowVertex + columnIndex);
                var topRight = (ushort)(topLeft + 1);
                var bottomLeft = (ushort)(topLeft + vertexCountPerAxis);
                var bottomRight = (ushort)(bottomLeft + 1);

                index = topLeft;
                Unsafe.Add(ref index, 1) = topRight;
                Unsafe.Add(ref index, 2) = bottomLeft;
                Unsafe.Add(ref index, 3) = topRight;
                Unsafe.Add(ref index, 4) = bottomRight;
                Unsafe.Add(ref index, 5) = bottomLeft;
                index = ref Unsafe.Add(ref index, 6);
            }
        }
    }

    /// <summary>
    /// Evaluates the tensor-product Bézier surface of a 4x4 patch at the parameters whose cubic Bézier coefficients are
    /// <paramref name="bu"/> and <paramref name="bv"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static PdfPoint EvalTensorBezier(in PatchMatrices matrices, Vector4 bu, Vector4 bv)
    {
        Vector4 vx = new(bu.X);
        Vector4 vy = new(bu.Y);
        Vector4 vz = new(bu.Z);
        Vector4 vw = new(bu.W);

        // Evaluate bu^T * M * bv using vectorized transform
        Vector4 dx = (matrices.X.Row0 * vx) + (matrices.X.Row1 * vy) + (matrices.X.Row2 * vz) + (matrices.X.Row3 * vw);
        Vector4 dy = (matrices.Y.Row0 * vx) + (matrices.Y.Row1 * vy) + (matrices.Y.Row2 * vz) + (matrices.Y.Row3 * vw);

        float x = ColorVectorUtilities.CustomDot(dx, bv);
        float y = ColorVectorUtilities.CustomDot(dy, bv);

        return new PdfPoint(x, y);
    }

    /// <summary>
    /// Evaluates a Coons patch (Type 6) from the boundary matrices of its 12 control points at (u, v), whose cubic
    /// Bézier coefficients are <paramref name="bu"/> and <paramref name="bv"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static PdfPoint EvalCoons(float u, float v, in PatchMatrices matrices, Vector4 bu, Vector4 bv)
    {
        ref readonly MatrixStruct boundaryX = ref matrices.X;
        ref readonly MatrixStruct boundaryY = ref matrices.Y;

        // Evaluate u-parametric edges (bottom/top) and v-parametric edges (left/right) via column-wise accumulations
        Vector4 buX = new(bu.X);
        Vector4 buY = new(bu.Y);
        Vector4 buZ = new(bu.Z);
        Vector4 buW = new(bu.W);

        Vector4 bvX = new(bv.X);
        Vector4 bvY = new(bv.Y);
        Vector4 bvZ = new(bv.Z);
        Vector4 bvW = new(bv.W);

        // Rows: Row0=Bottom(u), Row1=Top(u), Row2=Left(v), Row3=Right(v)
        Vector4 uX = (boundaryX.Row0 * buX) + (boundaryX.Row1 * buY) + (boundaryX.Row2 * buZ) + (boundaryX.Row3 * buW);
        Vector4 uY = (boundaryY.Row0 * buX) + (boundaryY.Row1 * buY) + (boundaryY.Row2 * buZ) + (boundaryY.Row3 * buW);

        Vector4 vX = (boundaryX.Row0 * bvX) + (boundaryX.Row1 * bvY) + (boundaryX.Row2 * bvZ) + (boundaryX.Row3 * bvW);
        Vector4 vY = (boundaryY.Row0 * bvX) + (boundaryY.Row1 * bvY) + (boundaryY.Row2 * bvZ) + (boundaryY.Row3 * bvW);

        float b0X = uX.X;
        float b1X = uX.Y;
        float b0Y = uY.X;
        float b1Y = uY.Y;

        float l0X = vX.Z;
        float l1X = vX.W;
        float l0Y = vY.Z;
        float l1Y = vY.W;

        // Vectorized corner bilinear interpolation: 2 dot products
        float oneMinusU = 1.0f - u;
        float oneMinusV = 1.0f - v;
        Vector4 bilinearWeights = new(
            oneMinusU * oneMinusV,
            u * oneMinusV,
            oneMinusU * v,
            u * v);

        float bilinearX = ColorVectorUtilities.CustomDot(matrices.CornerX, bilinearWeights);
        float bilinearY = ColorVectorUtilities.CustomDot(matrices.CornerY, bilinearWeights);

        // Final Coons blending: (1-v)*b0 + v*b1 + (1-u)*l0 + u*l1 - bilinear
        float finalX = (oneMinusV * b0X) + (v * b1X) + ((oneMinusU * l0X) + (u * l1X)) - bilinearX;
        float finalY = (oneMinusV * b0Y) + (v * b1Y) + ((oneMinusU * l0Y) + (u * l1Y)) - bilinearY;

        return new PdfPoint(finalX, finalY);
    }

    /// <summary>
    /// Bilinearly interpolates the four corners' color data for a patch at (u, v).
    /// </summary>
    /// <param name="u">Normalized horizontal coordinate (0..1).</param>
    /// <param name="v">Normalized vertical coordinate (0..1).</param>
    /// <param name="cornerValues">Values of the 4 corners, one after another (order: bottom-left, top-left, top-right, bottom-right).</param>
    /// <param name="colorResolver">Resolver for the color of an interpolated parametric value.</param>
    /// <param name="destination">Receives the interpolated color components.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void InterpolateCornerColors(float u, float v, float[] cornerValues, MeshColorResolver colorResolver, in Span<float> destination)
    {
        float oneMinusU = 1.0f - u;
        float oneMinusV = 1.0f - v;
        Vector4 weights = new(oneMinusU * oneMinusV, oneMinusU * v, u * v, u * oneMinusV);

        InterpolateVertexColors(weights, cornerValues, colorResolver, destination);
    }

    /// <summary>
    /// Interpolates the values of up to <see cref="MaxInterpolatedVertices"/> vertices, one weight per vertex,
    /// and writes the color components they resolve to into <paramref name="destination"/>. Lanes without a
    /// vertex keep a zero weight.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void InterpolateVertexColors(Vector4 weights, float[] vertexValues, MeshColorResolver colorResolver, in Span<float> destination)
    {
        int valueCount = colorResolver.ValueCount;
        int vertexCount = vertexValues.Length / valueCount;

        if (vertexCount > MaxInterpolatedVertices)
        {
            throw new ArgumentException($"At most {MaxInterpolatedVertices} vertices can be interpolated at once.");
        }

        if (colorResolver.IsParametric)
        {
            colorResolver.ResolveParameter(InterpolateValue(weights, vertexValues, vertexCount, valueCount, 0), destination);
        }
        else
        {
            for (int componentIndex = 0; componentIndex < destination.Length; componentIndex++)
            {
                destination[componentIndex] = InterpolateValue(weights, vertexValues, vertexCount, valueCount, componentIndex);
            }
        }
    }

    /// <summary>
    /// Interpolates value <paramref name="valueIndex"/> of up to <see cref="MaxInterpolatedVertices"/> vertices, one
    /// weight per vertex, each vertex holding <paramref name="valueCount"/> values.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float InterpolateValue(Vector4 weights, float[] vertexValues, int vertexCount, int valueCount, int valueIndex)
    {
        Vector4 values = default;
        ref float valuesRef = ref Unsafe.As<Vector4, float>(ref values);

        for (int vertexIndex = 0; vertexIndex < vertexCount; vertexIndex++)
        {
            Unsafe.Add(ref valuesRef, vertexIndex) = vertexValues[(vertexIndex * valueCount) + valueIndex];
        }

        return ColorVectorUtilities.CustomDot(values, weights);
    }

    /// <summary>
    /// Precomputes the cubic Bézier coefficients for a given parameter as a Vector4.
    /// </summary>
    /// <param name="t">Normalized parameter (0..1).</param>
    /// <returns>Vector4 of 4 coefficients.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector4 ComputeVectorBezierCoefficients(float t)
    {
        float oneMinusT = 1.0f - t;
        return new Vector4(
            oneMinusT * oneMinusT * oneMinusT,
            3.0f * t * oneMinusT * oneMinusT,
            3.0f * t * t * oneMinusT,
            t * t * t);
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct MatrixStruct
    {
        [FieldOffset(0)]
        public Vector4 Row0;

        [FieldOffset(16)]
        public Vector4 Row1;

        [FieldOffset(32)]
        public Vector4 Row2;

        [FieldOffset(48)]
        public Vector4 Row3;
    }

    /// <summary>
    /// The X and Y matrices of a patch's control points in the column order of a map, and the X and Y of its four
    /// corners, built once per patch.
    /// </summary>
    private readonly struct PatchMatrices
    {
        public readonly MatrixStruct X;
        public readonly MatrixStruct Y;
        public readonly Vector4 CornerX;
        public readonly Vector4 CornerY;

        private PatchMatrices(MatrixStruct x, MatrixStruct y, Vector4 cornerX, Vector4 cornerY)
        {
            X = x;
            Y = y;
            CornerX = cornerX;
            CornerY = cornerY;
        }

        /// <summary>
        /// Builds the matrices of <paramref name="controlPoints"/>, matrix entry n taking the control point
        /// <paramref name="columnMap"/> gives for n.
        /// </summary>
        public static PatchMatrices Create(PdfPoint[] controlPoints, int[] columnMap)
        {
            MatrixStruct x = default;
            MatrixStruct y = default;
            ref float xRef = ref Unsafe.As<MatrixStruct, float>(ref x);
            ref float yRef = ref Unsafe.As<MatrixStruct, float>(ref y);

            for (int matrixIndex = 0; matrixIndex < 16; matrixIndex++)
            {
                PdfPoint point = controlPoints[columnMap[matrixIndex]];
                Unsafe.Add(ref xRef, matrixIndex) = point.X;
                Unsafe.Add(ref yRef, matrixIndex) = point.Y;
            }

            Vector4 cornerX = new(controlPoints[P00].X, controlPoints[P30].X, controlPoints[P03].X, controlPoints[P33].X);
            Vector4 cornerY = new(controlPoints[P00].Y, controlPoints[P30].Y, controlPoints[P03].Y, controlPoints[P33].Y);

            return new PatchMatrices(x, y, cornerX, cornerY);
        }
    }
}
