using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Functions;

/// <summary>
/// Fast approximation of x^alpha for finite floats. Construct once per alpha and reuse.
/// For negative x, preserves sign if alpha is an odd integer; otherwise returns the principal value (positive result).
/// </summary>
public sealed class FastPow
{
    private readonly float[] _table;

    /// <summary>
    /// Initializes the approximation for the given alpha.
    /// </summary>
    /// <param name="alpha">Exponent for x^alpha.</param>
    public FastPow(float alpha) => _table = PowTable.Create(alpha);

    /// <summary>
    /// Evaluates x^alpha.
    /// </summary>
    /// <param name="x">Input value, finite.</param>
    /// <returns>Approximation of x^alpha.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float Evaluate(float x) => PowTable.Evaluate(x, ref MemoryMarshal.GetReference(_table.AsSpan()));
}
