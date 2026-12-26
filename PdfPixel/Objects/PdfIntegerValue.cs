using System;
using System.Globalization;

namespace PdfPixel.Objects;

/// <summary>
/// Represents a PDF integer number.
/// </summary>
public sealed class PdfIntegerValue : PdfValue
{
    /// <summary>
    /// Singleton instance of the integer 0.
    /// </summary>
    public static readonly PdfIntegerValue Zero = new(0);

    /// <summary>
    /// Singleton instance of the integer 1.
    /// </summary>
    public static readonly PdfIntegerValue One = new(1);

    private PdfIntegerValue(long value) => LongValue = value;

    /// <summary>
    /// Gets the underlying value, or the nearest <see cref="int"/> when it is outside that range.
    /// </summary>
    public int Value => ToInteger(LongValue);

    /// <summary>
    /// Gets the underlying value in full.
    /// </summary>
    public long LongValue { get; }

    /// <summary>
    /// Returns the <see cref="int"/> nearest to <paramref name="value"/>.
    /// </summary>
    internal static int ToInteger(long value) => (int)Math.Max(int.MinValue, Math.Min(value, int.MaxValue));

    /// <summary>
    /// Returns the shared instance for 0 and 1, or a new instance for any other value.
    /// </summary>
    /// <param name="value">The underlying value.</param>
    internal static PdfIntegerValue FromInteger(long value)
    {
        if (value == 0)
        {
            return Zero;
        }
        else if (value == 1)
        {
            return One;
        }

        return new PdfIntegerValue(value);
    }

    /// <inheritdoc/>
    public override string ToString() => LongValue.ToString(CultureInfo.InvariantCulture);
}
