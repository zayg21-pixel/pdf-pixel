using System;
using System.Globalization;
using PdfPixel.Objects;

namespace PdfPixel.Parsing;

/// <summary>
/// Utility class for parsing PDF dates from PdfString values.
/// </summary>
internal static class PdfDateParser
{
    // Year, month, day, hour, minute and second used for the missing ones.
    private const string DefaultComponents = "00010101000000";
    private const int YearLength = 4;
    private const string UtcOffset = "+00:00";

    /// <summary>
    /// Parses a PDF date string into a DateTime object.
    /// </summary>
    /// <param name="pdfString">The PDF string containing the date.</param>
    /// <returns>The parsed DateTime, or null if parsing fails or the string is absent or empty.</returns>
    /// <remarks>
    /// <para>
    /// PDF dates follow the format: D:YYYYMMDDHHmmSSOHH'mm
    /// Where:
    /// - YYYY is the year
    /// - MM is the month (01-12)
    /// - DD is the day (01-31)
    /// - HH is the hour (00-23)
    /// - mm is the minute (00-59)
    /// - SS is the second (00-59)
    /// - O is '+', '-', or 'Z' for timezone offset
    /// - HH'mm is the timezone offset hours and minutes
    /// </para>
    /// <para>Trailing components may be omitted, e.g., D:2023 or D:20231225</para>
    /// </remarks>
    public static DateTime? ParsePdfDate(PdfString? pdfString)
    {
        if (pdfString == null)
        {
            return null;
        }

        string dateString = pdfString.Value.ToString();

        // Must start with "D:"
        if (!dateString.StartsWith("D:", StringComparison.Ordinal))
        {
            return null;
        }

        string dateContent = dateString.Substring(2); // Remove "D:" prefix

        int digitCount = 0;
        while (digitCount < DefaultComponents.Length && digitCount < dateContent.Length && IsDigit(dateContent[digitCount]))
        {
            digitCount++;
        }

        if (digitCount < YearLength)
        {
            return null;
        }

        string dateTimePart = DefaultComponents.Remove(0, digitCount).Insert(0, dateContent.Substring(0, digitCount));
        string offsetPart = NormalizeOffset(dateContent.Substring(digitCount));

        // An invalid offset is ignored, the date is then taken as UTC.
        return ParseNormalizedDate(dateTimePart + offsetPart) ?? ParseNormalizedDate(dateTimePart + UtcOffset);
    }

    /// <summary>
    /// Converts a PDF offset (+05'30', +05'30, +05 or Z) to the form +05:30.
    /// </summary>
    private static string NormalizeOffset(string offset)
    {
        string compactOffset = offset.Replace("'", string.Empty);
        if (compactOffset.Length < 3 || (compactOffset[0] != '+' && compactOffset[0] != '-'))
        {
            return UtcOffset;
        }

        string hours = compactOffset.Substring(0, 3);
        string minutes = (compactOffset.Length >= 5) ? compactOffset.Substring(3, 2) : "00";
        return $"{hours}:{minutes}";
    }

    private static DateTime? ParseNormalizedDate(string date)
    {
        if (DateTime.TryParseExact(date, "yyyyMMddHHmmsszzz", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out DateTime result))
        {
            return result;
        }

        return null;
    }

    private static bool IsDigit(char character) => character >= '0' && character <= '9';
}
