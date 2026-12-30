using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;

namespace PdfPixel.Fonts.Mapping;

/// <summary>
/// Reads CMaps and CID system info from the objects of a document.
/// </summary>
internal static class PdfCMapLoader
{
    /// <summary>
    /// The longest /UseCMap chain followed when loading an embedded CMap stream.
    /// </summary>
    private const int MaxUseCMapDepth = 8;

    /// <summary>
    /// The CMap held by <paramref name="key"/> of <paramref name="dictionary"/>: the predefined CMap it names,
    /// or the embedded CMap stream it points at. Returns <see langword="null"/> when absent or not parsable.
    /// </summary>
    /// <param name="dictionary">Dictionary holding the CMap entry.</param>
    /// <param name="key">Key of the CMap entry.</param>
    /// <param name="useCMapDepth">The number of /UseCMap entries followed to reach this entry.</param>
    public static PdfCMap? GetCMap(PdfDictionary dictionary, in PdfString key, int useCMapDepth = 0)
    {
        PdfCMap? embeddedCMap = dictionary.Document.ObjectCache.GetOrCreate(dictionary, key, cmapObject => FromObject(cmapObject, useCMapDepth), requiresStream: true);
        if (embeddedCMap != null)
        {
            return embeddedCMap;
        }

        PdfString? predefinedName = dictionary.GetName(key);
        if (predefinedName == null)
        {
            return null;
        }

        return dictionary.Document.CMapCache.GetCmap(predefinedName.Value.ToPdfFontString());
    }

    /// <summary>
    /// The /CIDSystemInfo of <paramref name="dictionary"/>, or <see langword="null"/> when absent.
    /// </summary>
    /// <param name="dictionary">Dictionary of a CID font or of a CMap stream.</param>
    public static PdfCidSystemInfo? GetCidSystemInfo(PdfDictionary dictionary)
    {
        PdfDictionary? cidSystemInfo = dictionary.GetDictionary(PdfTokens.CidSystemInfoKey);
        if (cidSystemInfo == null)
        {
            return null;
        }

        return new PdfCidSystemInfo(
            cidSystemInfo.GetString(PdfTokens.RegistryKey)?.ToPdfFontString(),
            cidSystemInfo.GetString(PdfTokens.OrderingKey)?.ToPdfFontString(),
            cidSystemInfo.GetIntegerOrDefault(PdfTokens.SupplementKey));
    }

    /// <summary>
    /// Parses a CMap stream object into a <see cref="PdfCMap"/>, applying the CMap entries of its stream
    /// dictionary on top of the stream body.
    /// Returns <see langword="null"/> when the stream carries no data or does not parse.
    /// </summary>
    /// <param name="cmapObject">The CMap stream object to parse.</param>
    /// <param name="useCMapDepth">The number of /UseCMap entries followed to reach this stream.</param>
    private static PdfCMap? FromObject(PdfObject cmapObject, int useCMapDepth)
    {
        using PdfMemoryBlock dataBlock = cmapObject.Stream.DecodeAsMemory((int)PdfMemoryCategory.Resources);
        if (dataBlock.Length == 0)
        {
            return null;
        }

        PdfCMap result = PdfCMapScanner.Scan(dataBlock.Span, cmapObject.Document.CMapCache.GetCmap);

        ApplyStreamDictionary(result, cmapObject.Dictionary, useCMapDepth);

        return result;
    }

    /// <summary>
    /// Applies the /CMapName, /CIDSystemInfo, /WMode and /UseCMap entries of a CMap stream dictionary to the
    /// CMap parsed from the stream body. /CMapName replaces the parsed name; /CIDSystemInfo and /WMode fill in
    /// what the body left at its default; /UseCMap contributes the mappings and codespace ranges of the CMap it
    /// designates, which the body's own entries take precedence over.
    /// </summary>
    /// <param name="cmap">The CMap parsed from the stream body.</param>
    /// <param name="cmapDictionary">The stream dictionary of the CMap being loaded.</param>
    /// <param name="useCMapDepth">The number of /UseCMap entries followed to reach this dictionary.</param>
    private static void ApplyStreamDictionary(PdfCMap cmap, PdfDictionary cmapDictionary, int useCMapDepth)
    {
        if (useCMapDepth < MaxUseCMapDepth)
        {
            PdfCMap? baseCMap = GetCMap(cmapDictionary, PdfTokens.UseCMapKey, useCMapDepth + 1);
            if (baseCMap != null)
            {
                cmap.MergeFrom(baseCMap);
            }
        }

        PdfString? cmapName = cmapDictionary.GetName(PdfTokens.CMapNameKey);
        if (cmapName != null)
        {
            cmap.Name = cmapName.Value.ToPdfFontString();
        }

        if (cmap.CidSystemInfo == null)
        {
            cmap.CidSystemInfo = GetCidSystemInfo(cmapDictionary);
        }

        if (cmap.WritingMode == PdfCMapWritingMode.Horizontal)
        {
            int? writingMode = cmapDictionary.GetInteger(PdfTokens.WModeKey);
            if (writingMode != null)
            {
                cmap.WritingMode = (PdfCMapWritingMode)writingMode.Value;
            }
        }
    }
}
