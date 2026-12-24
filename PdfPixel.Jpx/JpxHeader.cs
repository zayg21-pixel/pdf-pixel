using PdfPixel.Jpx.Parsing;
using System;
using System.Collections.Generic;

namespace PdfPixel.Jpx;

/// <summary>
/// Represents parsed JPEG 2000 (JPX) header metadata required for decoding and color handling.
/// Contains structural and metadata information from main and tile-part headers.
/// </summary>
public sealed class JpxHeader
{
    /// <summary>
    /// Gets or sets the image width in pixels (from SIZ marker segment).
    /// </summary>
    public uint Width { get; internal set; }

    /// <summary>
    /// Gets or sets the image height in pixels (from SIZ marker segment).
    /// </summary>
    public uint Height { get; internal set; }

    /// <summary>
    /// Gets or sets the number of image components (from SIZ marker segment).
    /// </summary>
    public ushort ComponentCount { get; internal set; }

    /// <summary>
    /// Gets the list of image components described in the SIZ segment.
    /// </summary>
    public JpxComponent[] Components { get; internal set; } = [];

    /// <summary>
    /// Gets or sets the reference grid origin X offset (XOsiz from SIZ marker segment).
    /// </summary>
    public uint OriginX { get; internal set; }

    /// <summary>
    /// Gets or sets the reference grid origin Y offset (YOsiz from SIZ marker segment).
    /// </summary>
    public uint OriginY { get; internal set; }

    /// <summary>
    /// Gets or sets the reference tile width (XTsiz from SIZ marker segment).
    /// </summary>
    public uint TileWidth { get; internal set; }

    /// <summary>
    /// Gets or sets the reference tile height (YTsiz from SIZ marker segment).
    /// </summary>
    public uint TileHeight { get; internal set; }

    /// <summary>
    /// Gets or sets the tile origin X offset (XTOsiz from SIZ marker segment).
    /// </summary>
    public uint TileOriginX { get; internal set; }

    /// <summary>
    /// Gets or sets the tile origin Y offset (YTOsiz from SIZ marker segment).
    /// </summary>
    public uint TileOriginY { get; internal set; }

    /// <summary>
    /// Gets or sets the JPEG 2000 profile/capabilities (Rsiz from SIZ marker segment).
    /// </summary>
    public ushort Profile { get; internal set; }

    /// <summary>
    /// Gets or sets the coding style parameters from the main header COD segment.
    /// </summary>
    public JpxCodingStyle? CodingStyle { get; internal set; }

    /// <summary>
    /// Gets or sets the quantization parameters from the main header QCD segment.
    /// </summary>
    public JpxQuantization? Quantization { get; internal set; }

    /// <summary>
    /// Gets the coding style of each component: its COC segment's, or the COD segment's.
    /// Null for a component the codestream defines none for.
    /// </summary>
    public JpxCodingStyle?[] ComponentCodingStyles { get; internal set; } = [];

    /// <summary>
    /// Gets the quantization of each component: its QCC segment's, or the QCD segment's.
    /// Null for a component the codestream defines none for.
    /// </summary>
    public JpxQuantization?[] ComponentQuantizations { get; internal set; } = [];

    /// <summary>
    /// Gets the progressions the packets follow each other in (POC marker segments), in place of the coding
    /// style's progression order. Empty when the codestream has no POC segment.
    /// </summary>
    public IReadOnlyList<JpxProgressionVolume> ProgressionOrderChanges { get; internal set; } = [];

    /// <summary>
    /// Gets or sets the header of each tile, by tile index: null for a tile coded with this header.
    /// </summary>
    internal JpxHeader?[] HeadersByTile { get; set; } = [];

    /// <summary>
    /// Gets whether <see cref="ProgressionOrderChanges"/> are those of a tile's own tile-part headers.
    /// </summary>
    internal bool HasTileProgressionOrderChanges { get; private set; }

    /// <summary>
    /// Gets or sets the PPM segments of a main header, or the PPT segments of a tile-part header, in the order of
    /// their indices. Null when the header has none.
    /// </summary>
    internal List<JpxPacketHeaderSegment>? PacketHeaderSegments { get; set; }

    /// <summary>
    /// Gets or sets the packed packet headers of each tile, by tile index: null for a tile whose packet headers
    /// are in its packet data. Null when those of every tile are.
    /// </summary>
    internal byte[]?[]? PacketHeadersByTile { get; set; }

    /// <summary>
    /// Gets the comments (COM marker segments) of the main header, then those of the tile-part headers,
    /// in codestream order.
    /// </summary>
    public IReadOnlyList<JpxComment> Comments { get; internal set; } = [];

    /// <summary>
    /// Gets the list of color specifications from colr boxes.
    /// </summary>
    public IReadOnlyList<JpxColorSpecification> ColorSpecifications { get; internal set; } = [];

    /// <summary>
    /// Gets how each channel of the image is made from the components of the codestream: as the pclr and cmap boxes
    /// declare, otherwise component i is channel i.
    /// </summary>
    public IReadOnlyList<JpxChannelMapping> ChannelMappings { get; internal set; } = [];

    /// <summary>
    /// Gets a value indicating whether any channel takes its values from a palette.
    /// </summary>
    public bool HasPalette
    {
        get
        {
            foreach (JpxChannelMapping mapping in ChannelMappings)
            {
                if (mapping.PaletteColumn != null)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Gets the channel definitions declared in the cdef box, if present.
    /// Each entry describes the role (color / alpha) of one channel.
    /// </summary>
    public IReadOnlyList<JpxChannelDefinition> ChannelDefinitions { get; internal set; } = [];

    /// <summary>
    /// Gets the zero-based index of the first opacity channel declared in the cdef box,
    /// or <c>-1</c> when no opacity channel is present.
    /// </summary>
    public int OpacityChannelIndex
    {
        get
        {
            foreach (JpxChannelDefinition definition in ChannelDefinitions)
            {
                if (definition.IsAlpha && definition.ChannelIndex < ChannelMappings.Count)
                {
                    return definition.ChannelIndex;
                }
            }

            return -1;
        }
    }

    /// <summary>
    /// Gets or sets the offset to the first tile-part header (start of actual codestream data).
    /// </summary>
    public int CodestreamOffset { get; internal set; } = -1;

    /// <summary>
    /// Gets or sets a value indicating whether this is a raw codestream (without JP2 wrapper).
    /// </summary>
    public bool IsRawCodestream { get; internal set; }

    /// <summary>
    /// Gets or sets the file type brand from the ftyp box (e.g., "jp2 ").
    /// </summary>
    public string? Brand { get; internal set; }

    /// <summary>
    /// Gets or sets the minor version from the ftyp box.
    /// </summary>
    public uint MinorVersion { get; internal set; }

    /// <summary>
    /// Gets the list of compatible brands from the ftyp box.
    /// </summary>
    public IReadOnlyList<string> CompatibleBrands { get; internal set; } = [];

    /// <summary>
    /// Gets the header the tile at <paramref name="tileIndex"/> is coded with: this header, with the COD, COC, QCD,
    /// QCC and POC segments of the tile's own tile-part headers applied over the main header's.
    /// </summary>
    /// <param name="tileIndex">Zero-based tile index in raster order.</param>
    public JpxHeader GetHeaderForTile(int tileIndex) => HeadersByTile[tileIndex] ?? this;

    /// <summary>
    /// Gets the coding style a component is coded with.
    /// </summary>
    /// <param name="componentIndex">Zero-based index of the component.</param>
    /// <exception cref="InvalidOperationException">The codestream defines no coding style for the component.</exception>
    public JpxCodingStyle GetComponentCodingStyle(int componentIndex)
        => ComponentCodingStyles[componentIndex] ?? throw new InvalidOperationException("Coding style is not defined.");

    /// <summary>
    /// Returns whether the first three components are combined by the multiple component transform, in any tile.
    /// </summary>
    public bool HasComponentTransform()
    {
        if (ComponentCount < 3)
        {
            return false;
        }

        if (CodingStyle != null && CodingStyle.MultiComponentTransform != JpxMultiComponentTransform.None)
        {
            return true;
        }

        foreach (JpxHeader? tileHeader in HeadersByTile)
        {
            if (tileHeader != null && tileHeader.HasComponentTransform())
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets the lowest number of decomposition levels of the components, in any tile.
    /// </summary>
    public int GetMinimumDecompositionLevels()
    {
        int minimumLevels = GetComponentCodingStyle(0).DecompositionLevels;

        for (int component = 1; component < ComponentCount; component++)
        {
            minimumLevels = Math.Min(minimumLevels, GetComponentCodingStyle(component).DecompositionLevels);
        }

        foreach (JpxHeader? tileHeader in HeadersByTile)
        {
            if (tileHeader != null)
            {
                minimumLevels = Math.Min(minimumLevels, tileHeader.GetMinimumDecompositionLevels());
            }
        }

        return minimumLevels;
    }

    /// <summary>
    /// Gets the highest number of decomposition levels of the components.
    /// </summary>
    public int GetMaximumDecompositionLevels()
    {
        int maximumLevels = GetComponentCodingStyle(0).DecompositionLevels;

        for (int component = 1; component < ComponentCount; component++)
        {
            maximumLevels = Math.Max(maximumLevels, GetComponentCodingStyle(component).DecompositionLevels);
        }

        return maximumLevels;
    }

    /// <summary>
    /// Returns the mappings that make each of <paramref name="componentCount"/> components the channel of its index.
    /// </summary>
    internal static JpxChannelMapping[] CreateDirectMappings(int componentCount)
    {
        var mappings = new JpxChannelMapping[componentCount];

        for (int component = 0; component < componentCount; component++)
        {
            mappings[component] = new JpxChannelMapping(component, paletteColumn: null);
        }

        return mappings;
    }

    /// <summary>
    /// Returns a copy of this header with the coding styles and quantizations of <paramref name="tilePartHeader"/>
    /// applied: a tile's COC precedes its COD, which precedes the main header's COC and COD, and alike for
    /// QCC and QCD (ITU-T T.800 A.6). A tile's progression order changes replace the main header's, and those of
    /// its later tile-parts continue them.
    /// </summary>
    internal JpxHeader WithTilePartHeader(JpxHeader tilePartHeader)
    {
        var tileHeader = (JpxHeader)MemberwiseClone();
        tileHeader.HasTileProgressionOrderChanges = HasTileProgressionOrderChanges || tilePartHeader.ProgressionOrderChanges.Count > 0;

        if (tilePartHeader.ProgressionOrderChanges.Count > 0)
        {
            tileHeader.ProgressionOrderChanges = HasTileProgressionOrderChanges
                ? [.. ProgressionOrderChanges, .. tilePartHeader.ProgressionOrderChanges]
                : tilePartHeader.ProgressionOrderChanges;
        }

        if (tilePartHeader.CodingStyle != null)
        {
            tileHeader.CodingStyle = tilePartHeader.CodingStyle;
        }

        if (tilePartHeader.Quantization != null)
        {
            tileHeader.Quantization = tilePartHeader.Quantization;
        }

        tileHeader.ComponentCodingStyles = new JpxCodingStyle?[ComponentCount];
        tileHeader.ComponentQuantizations = new JpxQuantization?[ComponentCount];

        for (int component = 0; component < ComponentCount; component++)
        {
            tileHeader.ComponentCodingStyles[component] = tilePartHeader.ComponentCodingStyles[component] ?? ComponentCodingStyles[component];
            tileHeader.ComponentQuantizations[component] = tilePartHeader.ComponentQuantizations[component] ?? ComponentQuantizations[component];
        }

        return tileHeader;
    }

    /// <summary>
    /// Sets the COD coding style and the QCD quantization for the components without a COC or QCC segment.
    /// </summary>
    internal void ApplyDefaultsToComponents()
    {
        for (int component = 0; component < ComponentCodingStyles.Length; component++)
        {
            ComponentCodingStyles[component] ??= CodingStyle;
            ComponentQuantizations[component] ??= Quantization;
        }
    }

    /// <summary>
    /// Returns whether the header has progression order changes, or a coding style or quantization for any component.
    /// </summary>
    internal bool HasCodingParameters()
    {
        if (ProgressionOrderChanges.Count > 0)
        {
            return true;
        }

        for (int component = 0; component < ComponentCodingStyles.Length; component++)
        {
            if (ComponentCodingStyles[component] != null || ComponentQuantizations[component] != null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Parses JPEG 2000 header from the provided data.
    /// Automatically detects JP2 wrapper vs raw codestream format.
    /// </summary>
    public static JpxHeader Parse(in ReadOnlySpan<byte> data) => JpxHeaderParser.Parse(data);
}
