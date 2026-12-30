using Microsoft.Extensions.Logging;
using PdfPixel.Fonts.EmbeddedData;
using System;
using System.Collections.Concurrent;

namespace PdfPixel.Fonts.Mapping;

/// <summary>
/// Loads the predefined CMaps by name and keeps them for reuse. Can be used from several threads.
/// </summary>
public sealed class PdfCMapCache
{
    /// <summary>
    /// Global cache for parsed CMaps by name.
    /// </summary>
    private static readonly ConcurrentDictionary<PdfFontString, PdfCMap> GlobalCMaps = [];

    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PdfCMapCache"/> class.
    /// </summary>
    /// <param name="logger">Logger CMaps that fail to load are reported to.</param>
    public PdfCMapCache(ILogger logger) => _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>
    /// Gets a CMap by name, loading and caching it if necessary. The CMap is shared, so it must not be changed.
    /// </summary>
    /// <param name="name">The CMap name.</param>
    /// <returns>The loaded <see cref="PdfCMap"/> or null if not found.</returns>
    public PdfCMap? GetCmap(PdfFontString name)
    {
        if (GlobalCMaps.TryGetValue(name, out PdfCMap? existing))
        {
            return existing;
        }

        try
        {
            byte[] cmapBytes = FontResourceLoader.GetResource($"External.CMaps.{name}.bin");
            PdfCMap cmap = PdfCmapBinary.ParseCMapBinary(cmapBytes, GetCmap);

            return GlobalCMaps.GetOrAdd(name, cmap);
        }
#pragma warning disable CA1031
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load CMap '{CMapName}'", name.ToString());
            return null;
        }
#pragma warning restore CA1031
    }
}
