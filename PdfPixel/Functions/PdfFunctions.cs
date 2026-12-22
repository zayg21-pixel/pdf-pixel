using PdfPixel.Objects;
using PdfPixel.Text;

namespace PdfPixel.Functions;

/// <summary>
/// Reads PDF functions from the objects that hold them.
/// </summary>
internal static class PdfFunctions
{
    /// <summary>
    /// Returns a parsed PdfFunction instance for the function held by <paramref name="key"/> of <paramref name="dictionary"/>, using the cache if available.
    /// </summary>
    /// <param name="dictionary">Dictionary holding the function entry.</param>
    /// <param name="key">Key of the function entry.</param>
    /// <returns>PdfFunction instance, or null if absent, unsupported or invalid.</returns>
    public static PdfFunction? GetFunction(PdfDictionary dictionary, in PdfString key)
        => dictionary.Document.ObjectCache.GetOrCreate(dictionary, key, FromObject);

    /// <summary>
    /// Returns a parsed PdfFunction instance for the function at <paramref name="index"/> of <paramref name="array"/>, using the cache if available.
    /// </summary>
    /// <param name="array">Array holding the function entry.</param>
    /// <param name="index">Index of the function entry.</param>
    /// <returns>PdfFunction instance, or null if absent, unsupported or invalid.</returns>
    public static PdfFunction? GetFunction(PdfArray array, int index)
        => array.Document.ObjectCache.GetOrCreate(array, index, FromObject);

    /// <summary>
    /// Parses a PdfFunction instance from the given function object.
    /// </summary>
    /// <param name="functionObject">PDF function object.</param>
    /// <returns>PdfFunction instance, or null if type is unsupported or invalid.</returns>
    public static PdfFunction? FromObject(PdfObject functionObject)
    {
        PdfFunctionType functionType = PdfFunction.GetFunctionType(functionObject);

        switch (functionType)
        {
            case PdfFunctionType.Sampled:
                {
                    return SampledPdfFunction.FromObject(functionObject);
                }
            case PdfFunctionType.Exponential:
                {
                    return ExponentialPdfFunction.FromObject(functionObject);
                }
            case PdfFunctionType.Stitching:
                {
                    return StitchingPdfFunction.FromObject(functionObject);
                }
            case PdfFunctionType.PostScript:
                {
                    return PostScriptPdfFunction.FromObject(functionObject);
                }
            default:
                return null;
        }
    }
}
