using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Painting;

/// <summary>
/// Values of a run of pixels: one set per pixel, or one set for the whole run.
/// </summary>
internal readonly ref struct SnapRowValues
{
    private static readonly float[] _one = [1f];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public SnapRowValues(scoped in ReadOnlySpan<float> values, bool isConstant)
    {
        Values = values;
        IsConstant = isConstant;
    }

    /// <summary>
    /// Gets the value 1 for every pixel of a run.
    /// </summary>
    public static SnapRowValues One
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => new(_one, true);
    }

    public ReadOnlySpan<float> Values { get; }

    /// <summary>
    /// Gets whether every pixel has the first pixel's values.
    /// </summary>
    public bool IsConstant { get; }

    /// <summary>
    /// Gets whether every pixel has the value 1.
    /// </summary>
    public bool IsOne
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => IsConstant && Values[0] == 1f;
    }

    /// <summary>
    /// Gets how far a reference into <see cref="Values"/> moves per pixel: 0 for constant values, 1 otherwise.
    /// </summary>
    public int Step
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => IsConstant ? 0 : 1;
    }

    /// <summary>
    /// Returns the values of the <paramref name="count"/> pixels from <paramref name="offset"/>: these values when
    /// constant.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public SnapRowValues Slice(int offset, int count)
    {
        if (IsConstant)
        {
            return this;
        }
        else
        {
            return new SnapRowValues(Values.Slice(offset, count), false);
        }
    }
}
