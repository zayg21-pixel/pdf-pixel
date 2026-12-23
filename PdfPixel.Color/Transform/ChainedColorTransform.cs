using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Represents a composite color transform that applies a sequence of <see cref="IColorTransform"/> operations in order.
/// </summary>
public sealed class ChainedColorTransform : IColorTransform
{
    private readonly IColorTransform[] _transforms;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChainedColorTransform"/> class with the specified transforms.
    /// Flattens any nested <see cref="ChainedColorTransform"/> instances and merges neighboring matrices for efficiency.
    /// </summary>
    /// <param name="transforms">The color transforms to chain together.</param>
    public ChainedColorTransform(
        params IColorTransform?[] transforms)
    {
        transforms ??= Array.Empty<IColorTransform>();
        List<IColorTransform> chain = [];

        foreach (IColorTransform? transform in transforms)
        {
            // Flatten nested chains to avoid unnecessary nesting and improve performance.
            if (transform is ChainedColorTransform chainedTransform)
            {
                foreach (IColorTransform nestedTransform in chainedTransform._transforms)
                {
                    Append(chain, nestedTransform);
                }
            }
            else if (transform != null)
            {
                Append(chain, transform);
            }
        }

        _transforms = chain.ToArray();
        IsIdentity = _transforms.Length == 0;
    }

    /// <inheritdoc />
    public bool IsIdentity { get; }

    /// <summary>
    /// Applies the chained color transforms to the specified color vector in sequence.
    /// </summary>
    /// <param name="color">The input color as a <see cref="Vector4"/>.</param>
    /// <returns>The transformed color as a <see cref="Vector4"/> after all chained transforms are applied.</returns>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public Vector4 Transform(Vector4 color)
    {
        if (IsIdentity)
        {
            return color;
        }

        for (int i = 0; i < _transforms.Length; i++)
        {
            color = _transforms[i].Transform(color);
        }

        return color;
    }

    private static void Append(List<IColorTransform> chain, IColorTransform transform)
    {
        int lastIndex = chain.Count - 1;

        if (transform is MatrixColorTransform matrix
            && lastIndex >= 0
            && chain[lastIndex] is MatrixColorTransform previousMatrix)
        {
            chain[lastIndex] = new MatrixColorTransform(previousMatrix.Matrix * matrix.Matrix);
        }
        else if (!transform.IsIdentity)
        {
            chain.Add(transform);
        }
    }
}
