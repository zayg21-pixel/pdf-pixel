using System;
using System.Collections.Generic;

namespace PdfPixel.Objects;

/// <summary>
/// Extension helpers for <see cref="PdfArray"/> providing strongly-typed
/// bulk conversions commonly needed by higher level PDF model code.
/// </summary>
internal static class PdfArrayExtensions
{
    /// <summary>
    /// Convert the contents of a <see cref="PdfArray"/> to a <see cref="float"/> array.
    /// Non-numeric entries are converted using the same numeric coercion rules as
    /// <see cref="PdfArray.GetFloatOrDefault(int)"/> (yielding 0 for incompatible types).
    /// Returns an empty array when <paramref name="array"/> is null or has no items.
    /// </summary>
    /// <param name="array">Source PDF array.</param>
    /// <returns>New float array (never null).</returns>
    public static float[] GetFloatArray(this PdfArray array)
    {
        if (array == null || array.Count == 0)
        {
            return Array.Empty<float>();
        }

        int count = array.Count;
        var result = new float[count];
        for (int index = 0; index < count; index++)
        {
            result[index] = array.GetFloatOrDefault(index);
        }

        return result;
    }

    /// <summary>
    /// Convert the contents of a <see cref="PdfArray"/> to an <see cref="int"/> array.
    /// Each element is obtained via <see cref="PdfArray.GetIntegerOrDefault(int)"/>, which coerces
    /// real numbers by truncation and yields 0 for incompatible types. The length of the
    /// returned array always matches the source array length. Returns an empty array when
    /// <paramref name="array"/> is null or empty.
    /// </summary>
    /// <param name="array">Source PDF array.</param>
    /// <returns>New int array (never null).</returns>
    public static int[] GetIntegerArray(this PdfArray array)
    {
        if (array == null || array.Count == 0)
        {
            return Array.Empty<int>();
        }

        int count = array.Count;
        var result = new int[count];
        for (int index = 0; index < count; index++)
        {
            result[index] = array.GetIntegerOrDefault(index);
        }

        return result;
    }

    /// <summary>
    /// Returns the names of a <see cref="PdfArray"/> in order, skipping entries that are not names.
    /// </summary>
    /// <param name="array">Source PDF array.</param>
    /// <returns>New name array (never null).</returns>
    public static PdfString[] GetNames(this PdfArray array)
    {
        List<PdfString> names = [];

        for (int index = 0; index < array.Count; index++)
        {
            PdfString? name = array.GetName(index);

            if (name != null)
            {
                names.Add(name.Value);
            }
        }

        return names.ToArray();
    }

    /// <summary>
    /// Returns the strings of a <see cref="PdfArray"/> in order, with an empty string for an entry that is not a string.
    /// </summary>
    /// <param name="array">Source PDF array.</param>
    /// <returns>New string array of the length of <paramref name="array"/>.</returns>
    public static PdfString[] GetStrings(this PdfArray array)
    {
        var strings = new PdfString[array.Count];
        for (int index = 0; index < strings.Length; index++)
        {
            strings[index] = array.GetStringOrDefault(index);
        }

        return strings;
    }
}
