using PdfPixel.Color.Icc;
using System.IO;

namespace PdfPixel.Color;

/// <summary>
/// Provides predefined profile resources.
/// </summary>
public static class ProfileResources
{
    // Printer profile built with ArgyllCMS colprof from the ANSI/CGATS TR 001-1995 (SWOP) characterization data:
    // a 9-point A2B and a 17-point B2A, 300% total ink limit.
    private const string Tr001Cmyk = "Tr001Cmyk.icc";
    private const string ResourcePrefix = $"{nameof(PdfPixel)}.{nameof(Color)}.EmbeddedData.";

    /// <summary>
    /// Returns predefined CMYK profile.
    /// </summary>
    /// <returns><see cref="IccProfile"/> instance.</returns>
    public static IccProfile GetCmykProfile()
    {
        using Stream? stream = typeof(ProfileResources).Assembly.GetManifestResourceStream($"{ResourcePrefix}{Tr001Cmyk}");

        if (stream == null)
        {
            throw new InvalidDataException("Tr001Cmyk is not defined");
        }

        using MemoryStream memoryStream = new();
        stream.CopyTo(memoryStream);

        return IccProfile.Parse(memoryStream.ToArray());
    }
}
