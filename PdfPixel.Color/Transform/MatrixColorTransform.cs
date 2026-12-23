using PdfPixel.Color.Icc;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Implements <see cref="IColorTransform"/> using a 4x4 matrix for color space transformations.
/// Supports initialization from various matrix and color component representations.
/// </summary>
public sealed class MatrixColorTransform : IColorTransform
{
    private readonly Vector4 _col1;
    private readonly Vector4 _col2;
    private readonly Vector4 _col3;
    private readonly Vector4 _col4;

    /// <summary>
    /// Initializes a new instance of the <see cref="MatrixColorTransform"/> class with a specified 4x4 matrix, or
    /// with its inverse. A matrix that cannot be inverted gives the identity.
    /// </summary>
    /// <param name="matrix">The transformation matrix.</param>
    /// <param name="inverse">Whether the transform maps through the inverse of the matrix.</param>
    public MatrixColorTransform(Matrix4x4 matrix, bool inverse = false)
    {
        if (inverse && !Matrix4x4.Invert(matrix, out matrix))
        {
            matrix = Matrix4x4.Identity;
        }

        Matrix = matrix;
        IsIdentity = Matrix.IsIdentity;
        (_col1, _col2, _col3, _col4) = DecomposeColumns(Matrix);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MatrixColorTransform"/> class from a 3x3 matrix, optional offset, and transpose flag.
    /// </summary>
    /// <param name="matrix3x3">A 3x3 matrix as a two-dimensional float array.</param>
    /// <param name="offset">Optional offset vector (applied to translation components).</param>
    /// <param name="transpose">Whether to transpose the matrix (default: true).</param>
    public MatrixColorTransform(float[,] matrix3x3, float[]? offset = default, bool transpose = true)
    {
        Matrix4x4 matrix4X4 = ColorVectorUtilities.ToMatrix4x4(matrix3x3);

        if (transpose)
        {
            matrix4X4 = Matrix4x4.Transpose(matrix4X4);
        }

        if (offset?.Length >= 3)
        {
            matrix4X4.M41 = offset[0];
            matrix4X4.M42 = offset[1];
            matrix4X4.M43 = offset[2];
        }

        Matrix = matrix4X4;
        IsIdentity = Matrix.IsIdentity;
        (_col1, _col2, _col3, _col4) = DecomposeColumns(Matrix);
    }

    /// <inheritdoc/>
    public bool IsIdentity { get; }

    /// <summary>
    /// Gets the matrix a color is multiplied by, the color being its row vector.
    /// </summary>
    internal Matrix4x4 Matrix { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="MatrixColorTransform"/> class from an array of ICC XYZ components,
    /// or from the inverse of the matrix they form. A matrix that cannot be inverted gives the identity.
    /// </summary>
    /// <param name="components">Array of ICC XYZ color components.</param>
    /// <param name="inverse">Whether the transform maps through the inverse of the matrix.</param>
    /// <exception cref="NotSupportedException">Thrown if more than 4 components are provided.</exception>
    public MatrixColorTransform(IccXyz[] components, bool inverse = false)
    {
        if (components == null)
        {
            throw new ArgumentNullException(nameof(components));
        }

        if (components.Length > 4)
        {
            throw new NotSupportedException($"Invalid number of components {components.Length} for matrix transform");
        }

        float m11;
        float m12;
        float m13;
        float m14;

        if (components.Length >= 1)
        {
            m11 = components[0].X;
            m12 = components[0].Y;
            m13 = components[0].Z;
            m14 = 0;
        }
        else
        {
            m11 = 0;
            m12 = 0;
            m13 = 0;
            m14 = 1;
        }

        float m21;
        float m22;
        float m23;
        float m24;

        if (components.Length >= 2)
        {
            m21 = components[1].X;
            m22 = components[1].Y;
            m23 = components[1].Z;
            m24 = 0;
        }
        else
        {
            m21 = 0;
            m22 = 0;
            m23 = 0;
            m24 = 1;
        }

        float m31;
        float m32;
        float m33;
        float m34;

        if (components.Length >= 3)
        {
            m31 = components[2].X;
            m32 = components[2].Y;
            m33 = components[2].Z;
            m34 = 0;
        }
        else
        {
            m31 = 0;
            m32 = 0;
            m33 = 0;
            m34 = 1;
        }

        float m41;
        float m42;
        float m43;
        float m44;

        if (components.Length >= 4)
        {
            m41 = components[3].X;
            m42 = components[3].Y;
            m43 = components[3].Z;
            m44 = 0;
        }
        else
        {
            m41 = 0;
            m42 = 0;
            m43 = 0;
            m44 = 1;
        }

        Matrix4x4 matrix = new(m11, m12, m13, m14, m21, m22, m23, m24, m31, m32, m33, m34, m41, m42, m43, m44);

        if (inverse && !Matrix4x4.Invert(matrix, out matrix))
        {
            matrix = Matrix4x4.Identity;
        }

        Matrix = matrix;
        IsIdentity = Matrix.IsIdentity;
        (_col1, _col2, _col3, _col4) = DecomposeColumns(Matrix);
    }

    /// <summary>
    /// Multiplies each color vector by the transformation matrix.
    /// </summary>
    /// <param name="colors">The color vectors to transform.</param>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void Transform(Span<Vector4> colors)
    {
        if (IsIdentity)
        {
            return;
        }

        // Using precomputed column vectors for efficient matrix-vector multiplication.
        Vector4 col1 = _col1;
        Vector4 col2 = _col2;
        Vector4 col3 = _col3;
        Vector4 col4 = _col4;

        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        for (int index = 0; index < colors.Length; index++)
        {
            Vector4 vx = new(color.X);
            Vector4 vy = new(color.Y);
            Vector4 vz = new(color.Z);
            Vector4 vw = new(color.W);

            color = (vx * col1) + (vy * col2) + (vz * col3) + (vw * col4);
            color = ref Unsafe.Add(ref color, 1);
        }
    }

    /// <summary>
    /// Decomposes a Matrix4x4 into its column vectors.
    /// </summary>
    /// <param name="matrix">Source matrix.</param>
    /// <returns>Tuple of four columns (c1, c2, c3, c4).</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (Vector4 c1, Vector4 c2, Vector4 c3, Vector4 c4) DecomposeColumns(Matrix4x4 matrix)
    {
        Vector4 c1 = new(matrix.M11, matrix.M12, matrix.M13, matrix.M14);
        Vector4 c2 = new(matrix.M21, matrix.M22, matrix.M23, matrix.M24);
        Vector4 c3 = new(matrix.M31, matrix.M32, matrix.M33, matrix.M34);
        Vector4 c4 = new(matrix.M41, matrix.M42, matrix.M43, matrix.M44);
        return (c1, c2, c3, c4);
    }
}
