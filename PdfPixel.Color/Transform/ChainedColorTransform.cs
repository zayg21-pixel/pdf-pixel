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
    /// Applies the chained color transforms to the specified color vectors in sequence.
    /// </summary>
    /// <param name="colors">The color vectors to replace by the ones all chained transforms were applied to.</param>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void Transform(Span<Vector4> colors)
    {
        for (int i = 0; i < _transforms.Length; i++)
        {
            _transforms[i].Transform(colors);
        }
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
