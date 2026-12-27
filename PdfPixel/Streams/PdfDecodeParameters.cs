using PdfPixel.Objects;
using PdfPixel.Parsing;

namespace PdfPixel.Streams;

/// <summary>
/// Base class for the parsed /DecodeParms entry of one filter in a stream's filter chain.
/// The derived type is decided by the filter the entry belongs to.
/// </summary>
public abstract class PdfDecodeParameters
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfDecodeParameters"/> class.
    /// </summary>
    private protected PdfDecodeParameters()
    {
    }

    /// <summary>
    /// Parses the /DecodeParms dictionary of <paramref name="filter"/> into the parameters type of that filter.
    /// </summary>
    /// <param name="filter">Filter the dictionary belongs to.</param>
    /// <param name="dictionary">The /DecodeParms dictionary, or null when absent.</param>
    /// <returns>The parameters, or null when the dictionary is absent or the filter takes no parameters.</returns>
    internal static PdfDecodeParameters? FromDictionary(PdfFilterType filter, PdfDictionary? dictionary)
    {
        if (dictionary == null)
        {
            return null;
        }

        return filter switch
        {
            PdfFilterType.FlateDecode => ReadFlateParameters(dictionary),
            PdfFilterType.LZWDecode => ReadLzwParameters(dictionary),
            PdfFilterType.CCITTFaxDecode => ReadCcittFaxParameters(dictionary),
            PdfFilterType.JBIG2Decode => new PdfJbig2DecodeParameters(ReadJbig2Globals(dictionary)),
            PdfFilterType.DCTDecode => new PdfDctDecodeParameters(ReadColorTransform(dictionary)),
            PdfFilterType.Crypt => new PdfCryptDecodeParameters(dictionary.GetName(PdfTokens.TypeKey), dictionary.GetName(PdfTokens.NameKey)),
            _ => null
        };
    }

    private static PdfFlateDecodeParameters ReadFlateParameters(PdfDictionary dictionary)
    {
        return new(
            dictionary.GetInteger(PdfTokens.PredictorKey),
            dictionary.GetInteger(PdfTokens.ColorsKey),
            dictionary.GetInteger(PdfTokens.BitsPerComponentKey),
            dictionary.GetInteger(PdfTokens.ColumnsKey));
    }

    private static PdfLzwDecodeParameters ReadLzwParameters(PdfDictionary dictionary)
    {
        int? earlyChange = dictionary.GetInteger(PdfTokens.EarlyChangeKey);

        return new PdfLzwDecodeParameters(
            dictionary.GetInteger(PdfTokens.PredictorKey),
            dictionary.GetInteger(PdfTokens.ColorsKey),
            dictionary.GetInteger(PdfTokens.BitsPerComponentKey),
            dictionary.GetInteger(PdfTokens.ColumnsKey),
            (earlyChange == null) ? null : earlyChange != 0);
    }

    private static PdfCcittFaxDecodeParameters ReadCcittFaxParameters(PdfDictionary dictionary)
    {
        return new(
            ReadCompressionScheme(dictionary),
            dictionary.GetBoolean(PdfTokens.EndOfLineKey),
            dictionary.GetBoolean(PdfTokens.EncodedByteAlignKey),
            dictionary.GetInteger(PdfTokens.ColumnsKey),
            dictionary.GetInteger(PdfTokens.RowsKey),
            dictionary.GetBoolean(PdfTokens.EndOfBlockKey),
            dictionary.GetBoolean(PdfTokens.BlackIs1Key),
            dictionary.GetInteger(PdfTokens.DamagedRowsBeforeErrorKey));
    }

    private static PdfCcittCompressionScheme? ReadCompressionScheme(PdfDictionary dictionary)
    {
        return dictionary.GetInteger(PdfTokens.KKey) switch
        {
            null => null,
            0 => PdfCcittCompressionScheme.Group3OneDimensional,
            > 0 => PdfCcittCompressionScheme.Group3TwoDimensional,
            _ => PdfCcittCompressionScheme.Group4
        };
    }

    private static PdfDctColorTransform? ReadColorTransform(PdfDictionary dictionary)
    {
        return dictionary.GetInteger(PdfTokens.ColorTransformKey) switch
        {
            null => null,
            0 => PdfDctColorTransform.None,
            _ => PdfDctColorTransform.Ycc
        };
    }

    private static PdfJbig2Globals? ReadJbig2Globals(PdfDictionary dictionary)
    {
        return dictionary.Document.ObjectCache.GetOrCreate(
            dictionary,
            PdfTokens.Jbig2GlobalsKey,
            globalsObject => new PdfJbig2Globals(globalsObject.Stream),
            requiresStream: true);
    }
}
