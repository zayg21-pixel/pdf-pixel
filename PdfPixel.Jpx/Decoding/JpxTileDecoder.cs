using PdfPixel.Jpx.Packets;
using PdfPixel.Jpx.Parsing;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PdfPixel.Jpx.Decoding;

/// <summary>
/// General JPEG2000 tile decoder implementing the complete decoding pipeline.
/// Handles the standard JPEG2000 decoding stages:
/// 1. Packet Parsing (progression order → packets → code-blocks)
/// 2. Entropy Decoding (MQ arithmetic decoder)
/// 3. Coefficient Assembly (code-blocks → subbands)
/// 4. Inverse Quantization (integrated into DWT for both 5-3 and 9-7)
/// 5. Inverse Wavelet Transform (5-3 reversible or 9-7 irreversible)
/// 6. Inverse MCT, Level Shifting, and Clamping
/// </summary>
internal sealed class JpxTileDecoder
{
    private readonly JpxHeader _header;
    private readonly IJpxPacketParser _packetParser;
    private readonly JpxInverseMct _inverseMct;
    private readonly IReadOnlyList<int> _componentSelection;
    private readonly IJpxMemoryAllocator _allocator;
    private readonly JpxCodingStyle[] _codingStyleByComponent;
    private readonly JpxSubbandData[] _subbandsByComponent;
    private readonly IJpxInverseDwt[] _inverseDwtByComponent;

    /// <summary>
    /// Initializes a decoder of the tiles of <paramref name="header"/>'s codestream, reconstructing the components of
    /// <paramref name="componentSelection"/>, the working memory of each tile rented from <paramref name="allocator"/>.
    /// </summary>
    public JpxTileDecoder(JpxHeader header, IJpxPacketParser packetParser, IReadOnlyList<int> componentSelection, IJpxMemoryAllocator allocator)
    {
        _header = header ?? throw new ArgumentNullException(nameof(header));
        _packetParser = packetParser ?? throw new ArgumentNullException(nameof(packetParser));
        _componentSelection = componentSelection ?? throw new ArgumentNullException(nameof(componentSelection));
        _allocator = allocator ?? throw new ArgumentNullException(nameof(allocator));

        if (_header.CodingStyle == null)
        {
            throw new ArgumentException("Header must contain coding style information.", nameof(header));
        }

        _inverseMct = new JpxInverseMct(_header);

        _codingStyleByComponent = new JpxCodingStyle[_header.ComponentCount];
        _subbandsByComponent = new JpxSubbandData[_header.ComponentCount];
        _inverseDwtByComponent = new IJpxInverseDwt[_header.ComponentCount];
        for (int component = 0; component < _header.ComponentCount; component++)
        {
            JpxCodingStyle codingStyle = _header.GetComponentCodingStyle(component);
            _codingStyleByComponent[component] = codingStyle;
            _subbandsByComponent[component] = new JpxSubbandData(codingStyle.DecompositionLevels);
            _inverseDwtByComponent[component] = JpxInverseDwtFactory.Create(_header, component);
        }
    }

    /// <summary>
    /// Decodes a tile-part's codestream into <paramref name="destination"/>, which is
    /// re-targeted at the tile and fully overwritten. <paramref name="observer"/> is notified
    /// as each stage progresses so a long decode can be cancelled promptly. The working memory
    /// is given back when the tile is decoded.
    /// </summary>
    public void DecodeTile(
        JpxTileHeader tileHeader,
        in ReadOnlySpan<byte> tileData,
        in JpxDecodingParameters decodingParameters,
        JpxTile destination,
        IJpxExecutionObserver? observer = default)
    {
        if (tileHeader == null)
        {
            throw new ArgumentNullException(nameof(tileHeader));
        }

        if (destination == null)
        {
            throw new ArgumentNullException(nameof(destination));
        }

        int levelsToSkip = JpxBandGeometry.GetLevelsToSkip(_header, decodingParameters);

        // Tile bounds on the reference grid. Subband and code-block partitions are anchored
        // there, so the tile's position matters and not only its size.
        JpxRectangle tileBounds = JpxBandGeometry.GetTileBounds(_header, tileHeader.TileX, tileHeader.TileY);

        // Target the output tile at the reduced dimensions
        destination.Reset(tileHeader, tileBounds, decodingParameters);

        // Stage 1: Parse packets according to progression order. Each code-block is
        // returned once, carrying the data accumulated across every layer it appears in.
        IReadOnlyList<JpxCodeBlock> codeBlocks = _packetParser.ParseCodeBlocks(JpxTilePartExtractor.SkipToTileData(tileData), tileHeader);
        observer?.Notify();

        using JpxScratchBuffer transformScratch = new(_allocator);
        using JpxScratchBuffer codeBlockCoefficients = new(_allocator);
        using JpxScratchBuffer codeBlockState = new(_allocator);

        for (int index = 0; index < _componentSelection.Count; index++)
        {
            int component = _componentSelection[index];
            JpxRectangle tileComponentBounds = JpxBandGeometry.GetTileComponentBounds(tileBounds, _header.Components[component]);
            JpxSubbandData subbands = _subbandsByComponent[component];
            subbands.Reset(tileComponentBounds, destination.GetComponentBuffer(component), levelsToSkip);

            // Reconstructing only down to levelsToSkip leaves the finest resolutions unused, so
            // their code-blocks are never entropy decoded. Resolution r lands on DWT level
            // (levels - r), and the transform reads levels down to levelsToSkip.
            int highestNeededResolution = subbands.Levels - levelsToSkip;

            // Stages 2-3: Entropy decode each of this component's code-blocks and place
            // its coefficients into the subband it belongs to.
            bool hasCoefficients = TryDecodeComponentCoefficients(codeBlocks, component, highestNeededResolution, codeBlockCoefficients, codeBlockState, observer);

            // Stages 4-5: Inverse Quantization + Inverse DWT
            // Dequantization is integrated into both the 5-3 (reversible) and
            // 9-7 (irreversible) transforms.
            // Transforming all-zero subbands only ever produces zeros, which the tile already
            // holds, so a component no code-block contributed to is left as it is.
            if (hasCoefficients)
            {
                _inverseDwtByComponent[component].Transform(subbands, transformScratch, levelsToSkip);
            }

            observer?.Notify();
        }

        // Stage 6a: Inverse multi-component transform
        _inverseMct.Apply(destination);
        observer?.Notify();

        // Stage 6b: DC level shift and clamp for each component
        for (int index = 0; index < _componentSelection.Count; index++)
        {
            int component = _componentSelection[index];
            ApplyDcLevelShift(destination.GetComponentData(component), _header.Components[component]);
            observer?.Notify();
        }
    }

    /// <summary>
    /// Entropy decodes the code-blocks belonging to <paramref name="component"/> that the
    /// inverse transform will read, and places their coefficients into the subbands. Each
    /// block is decoded into shared scratch that the assembler copies out of before the
    /// next block reuses it.
    /// </summary>
    /// <param name="codeBlocks">Every code-block in the tile.</param>
    /// <param name="component">Component whose code-blocks are decoded.</param>
    /// <param name="highestNeededResolution">
    /// Resolutions above this are not reconstructed, so decoding them would be wasted work.
    /// </param>
    /// <param name="codeBlockCoefficients">Scratch each code-block's coefficients are decoded into.</param>
    /// <param name="codeBlockState">Scratch holding each code-block's coding state.</param>
    /// <param name="observer">Observer notified after each code-block is decoded.</param>
    /// <returns>Whether any code-block contributed coefficients to the component.</returns>
    private bool TryDecodeComponentCoefficients(
        IReadOnlyList<JpxCodeBlock> codeBlocks,
        int component,
        int highestNeededResolution,
        JpxScratchBuffer codeBlockCoefficients,
        JpxScratchBuffer codeBlockState,
        IJpxExecutionObserver? observer)
    {
        JpxCodingStyle codingStyle = _codingStyleByComponent[component];
        JpxSubbandData subbands = _subbandsByComponent[component];
        var placedAnyCoefficients = false;

        for (int i = 0; i < codeBlocks.Count; i++)
        {
            JpxCodeBlock codeBlock = codeBlocks[i];

            if (codeBlock.Component != component || codeBlock.DataOffset == 0)
            {
                continue;
            }

            if (codeBlock.ResolutionLevel > highestNeededResolution)
            {
                continue;
            }

            int sampleCount = codeBlock.Width * codeBlock.Height;
            if (sampleCount <= 0)
            {
                continue;
            }

            int stateLength = JpxTier1Decoder.GetRequiredStateLength(codeBlock.Width, codeBlock.Height);
            Span<int> coefficients = codeBlockCoefficients.Get<int>(sampleCount);
            Span<uint> state = codeBlockState.Get<uint>(stateLength);
            coefficients.Clear();
            state.Clear();

            JpxTier1Decoder tier1Decoder = new(codingStyle, codeBlock, coefficients, state);
            tier1Decoder.Decode();

            JpxSubbandAssembler.Place(codeBlock, coefficients, subbands);
            placedAnyCoefficients = true;

            observer?.Notify();
        }

        return placedAnyCoefficients;
    }

    /// <summary>
    /// Applies the DC level shift to a component and clamps samples to its nominal range.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ApplyDcLevelShift(in Span<int> data, JpxComponent componentInfo)
    {
        int tileBitDepth = componentInfo.PrecisionBits;
        bool isSigned = componentInfo.IsSigned;
        int maxValue = (1 << tileBitDepth) - 1;
        int minValue = isSigned ? -(1 << (tileBitDepth - 1)) : 0;
        int dcOffset = isSigned ? 0 : (1 << (tileBitDepth - 1));

        for (int i = 0; i < data.Length; i++)
        {
            int value = data[i] + dcOffset;
            if (value < minValue)
            {
                data[i] = minValue;
            }
            else if (value > maxValue)
            {
                data[i] = maxValue;
            }
            else
            {
                data[i] = value;
            }
        }
    }
}
