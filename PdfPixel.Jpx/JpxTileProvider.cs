using PdfPixel.Jpx.Decoding;
using PdfPixel.Jpx.Packets;
using PdfPixel.Jpx.Parsing;
using System;
using System.Collections.Generic;
using System.IO;

namespace PdfPixel.Jpx;

/// <summary>
/// Provides on-demand decoding of individual JPX tiles. Tile extraction (Phase 1)
/// is performed eagerly in the constructor; actual tile decoding is deferred until
/// <see cref="DecodeTile"/> is called.
/// </summary>
public readonly struct JpxTileProvider
{
    private readonly JpxExtractedTileContent[] _extractedTiles;
    private readonly JpxTileDecoder _tileDecoder;
    private readonly JpxHeader _header;
    private readonly int _levelsToSkip;
    private readonly IJpxMemoryAllocator _allocator;

    /// <summary>
    /// Initializes a new <see cref="JpxTileProvider"/> by extracting tile contents from the codestream.
    /// </summary>
    /// <param name="header">Parsed JPX header containing image and tile grid metadata.</param>
    /// <param name="codestream">Raw codestream data starting from the first SOT marker.</param>
    /// <param name="allocator">Allocator of the working memory of each tile decoding and of the tiles' samples.</param>
    /// <param name="decodingParameters">Parameters controlling decoding resolution.</param>
    public JpxTileProvider(
        JpxHeader header,
        in ReadOnlyMemory<byte> codestream,
        IJpxMemoryAllocator allocator,
        in JpxDecodingParameters decodingParameters = default)
    {
        _header = header ?? throw new ArgumentNullException(nameof(header));
        _allocator = allocator ?? throw new ArgumentNullException(nameof(allocator));
        JpxDecodingParameters parameters = (decodingParameters.DescaleFactor >= 1) ? decodingParameters : JpxDecodingParameters.Default;
        JpxTilePartExtractor tileContentExtractor = new();

        if (header.CodingStyle == null)
        {
            throw new NotImplementedException("JPX images without coding style information are not supported.");
        }

        _levelsToSkip = JpxBandGeometry.GetLevelsToSkip(header, parameters);
        ComponentSelection = ResolveComponentSelection(header, parameters);
        _tileDecoder = new JpxTileDecoder(header, ComponentSelection, allocator);

        TilesHorizontal = JpxBandGeometry.GetTilesHorizontal(header);
        TilesVertical = JpxBandGeometry.GetTilesVertical(header);
        TotalTiles = TilesHorizontal * TilesVertical;

        _extractedTiles = tileContentExtractor.ExtractTileContents(header, codestream);
    }

    /// <summary>
    /// Gets the number of tiles horizontally in the tile grid.
    /// </summary>
    public int TilesHorizontal { get; }

    /// <summary>
    /// Gets the number of tiles vertically in the tile grid.
    /// </summary>
    public int TilesVertical { get; }

    /// <summary>
    /// Gets the total number of tiles in the image.
    /// </summary>
    public int TotalTiles { get; }

    /// <summary>
    /// Gets the indices of the components reconstructed by this provider, in codestream order.
    /// </summary>
    public IReadOnlyList<int> ComponentSelection { get; }

    /// <summary>
    /// Decodes a single tile by its index into <paramref name="destination"/>, which is
    /// re-targeted at that tile. Produces a zeroed tile when no data is present in the
    /// codestream for the requested index.
    /// </summary>
    /// <param name="tileIndex">Zero-based tile index in raster order.</param>
    /// <param name="destination">Tile storage to decode into.</param>
    /// <param name="observer">Observer notified as decoding progresses.</param>
    /// <exception cref="InvalidDataException">Thrown when tile decoding fails.</exception>
    public void DecodeTile(int tileIndex, JpxTile destination, IJpxExecutionObserver? observer = default)
    {
        if (destination == null)
        {
            throw new ArgumentNullException(nameof(destination));
        }

        JpxExtractedTileContent extracted = _extractedTiles[tileIndex];

        if (extracted.TileHeader == null)
        {
            ResetToEmptyTile(tileIndex, destination);
            return;
        }

        JpxHeader headerForTile = _header.GetHeaderForTile(tileIndex);
        JpxTileDecoder tileDecoder = (headerForTile == _header)
            ? _tileDecoder
            : new JpxTileDecoder(headerForTile, ComponentSelection, _allocator);

        tileDecoder.DecodeTile(
            extracted.TileHeader,
            extracted.Data.Span,
            _header.PacketHeadersByTile?[tileIndex],
            _levelsToSkip,
            destination,
            observer);
    }

    /// <summary>
    /// Creates tile storage for this image's selected components, its samples rented from the provider's allocator
    /// and given back when disposed, suitable for passing to <see cref="DecodeTile"/> and reusing across tiles.
    /// </summary>
    public JpxTile CreateTile() => new(_header, ComponentSelection, _allocator);

    private void ResetToEmptyTile(int tileIndex, JpxTile destination)
    {
        JpxTileHeader tileHeader = new()
        {
            TileIndex = (ushort)tileIndex,
            TilePartLength = 0,
            TilePartIndex = 0,
            TilePartCount = 1,
            TilesHorizontal = TilesHorizontal,
            TilesVertical = TilesVertical
        };

        JpxRectangle tileBounds = JpxBandGeometry.GetTileBounds(_header, tileHeader.TileX, tileHeader.TileY);

        // Reset zeroes the component data, which is the whole content of an absent tile
        destination.Reset(tileHeader, tileBounds, _levelsToSkip);
    }

    /// <summary>
    /// Resolves which components are reconstructed: the parameters' selection, or every component with the cdef
    /// opacity component last. A selection holding a component more than once, or some but not all of the components
    /// the multiple component transform combines (ITU-T T.800 Annex G), is rejected.
    /// </summary>
    internal static int[] ResolveComponentSelection(JpxHeader header, in JpxDecodingParameters decodingParameters)
    {
        IReadOnlyList<int>? requestedSelection = decodingParameters.ComponentSelection;

        if (requestedSelection == null)
        {
            return CreateDefaultComponentSelection(header);
        }

        var selection = new int[requestedSelection.Count];
        int transformedCount = 0;

        for (int index = 0; index < selection.Length; index++)
        {
            int component = requestedSelection[index];

            if (component < 0 || component >= header.ComponentCount)
            {
                throw new ArgumentOutOfRangeException(nameof(decodingParameters), $"Component {component} is outside the {header.ComponentCount} components of the codestream.");
            }

            if (Array.IndexOf(selection, component, 0, index) >= 0)
            {
                throw new ArgumentException($"Component {component} is selected more than once.", nameof(decodingParameters));
            }

            if (component < 3)
            {
                transformedCount++;
            }

            selection[index] = component;
        }

        if (transformedCount != 0 && transformedCount != 3 && header.HasComponentTransform())
        {
            throw new ArgumentException("A component selection takes all or none of the first three components when the multiple component transform is on.", nameof(decodingParameters));
        }

        return selection;
    }

    private static int[] CreateDefaultComponentSelection(JpxHeader header)
    {
        int opacityComponentIndex = header.OpacityComponentIndex;
        var selection = new int[header.ComponentCount];
        int selectionIndex = 0;

        for (int component = 0; component < header.ComponentCount; component++)
        {
            if (component != opacityComponentIndex)
            {
                selection[selectionIndex++] = component;
            }
        }

        if (opacityComponentIndex >= 0)
        {
            selection[selectionIndex] = opacityComponentIndex;
        }

        return selection;
    }
}
