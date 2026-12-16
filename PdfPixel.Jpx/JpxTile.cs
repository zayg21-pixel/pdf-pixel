using PdfPixel.Jpx.Decoding;
using PdfPixel.Jpx.Packets;
using System;
using System.Collections.Generic;

namespace PdfPixel.Jpx;

/// <summary>
/// Holds one decoded JPX tile's component samples, in memory rented from an allocator and given back when disposed.
/// </summary>
public sealed class JpxTile : IDisposable
{
    private readonly JpxHeader _header;
    private readonly JpxScratchBuffer[] _components;
    private readonly JpxRectangle[] _componentBounds;

    /// <summary>
    /// Initializes a tile that can hold samples for the components in
    /// <paramref name="componentSelection"/>, renting their memory from <paramref name="allocator"/>. The tile has no
    /// dimensions until <see cref="Reset"/> is called.
    /// </summary>
    /// <param name="header">The JPX header containing component info.</param>
    /// <param name="componentSelection">Indices of the components this tile holds samples for.</param>
    /// <param name="allocator">Allocator of the component samples' memory.</param>
    public JpxTile(JpxHeader header, IReadOnlyList<int> componentSelection, IJpxMemoryAllocator allocator)
    {
        if (header == null)
        {
            throw new ArgumentNullException(nameof(header));
        }

        if (allocator == null)
        {
            throw new ArgumentNullException(nameof(allocator));
        }

        ComponentSelection = componentSelection ?? throw new ArgumentNullException(nameof(componentSelection));
        ComponentCount = header.ComponentCount;
        _header = header;
        _components = new JpxScratchBuffer[ComponentCount];
        _componentBounds = new JpxRectangle[ComponentCount];

        for (int component = 0; component < ComponentCount; component++)
        {
            _components[component] = new JpxScratchBuffer(allocator);
        }
    }

    /// <summary>
    /// Gets the tile header containing metadata for this tile.
    /// </summary>
    public JpxTileHeader? TileHeader { get; private set; }

    /// <summary>
    /// Gets the column of the tile's first pixel on the reference grid, at the decoded resolution.
    /// </summary>
    public int X { get; private set; }

    /// <summary>
    /// Gets the row of the tile's first pixel on the reference grid, at the decoded resolution.
    /// </summary>
    public int Y { get; private set; }

    /// <summary>
    /// Gets the tile width in pixels.
    /// </summary>
    public int Width { get; private set; }

    /// <summary>
    /// Gets the tile height in pixels.
    /// </summary>
    public int Height { get; private set; }

    /// <summary>
    /// Gets the number of components in this tile.
    /// </summary>
    public int ComponentCount { get; }

    /// <summary>
    /// Gets the indices of the components this tile holds samples for. Components outside the
    /// selection have no samples.
    /// </summary>
    public IReadOnlyList<int> ComponentSelection { get; }

    /// <summary>
    /// Gets the tile index (0-based).
    /// </summary>
    public int TileIndex => TileHeader?.TileIndex ?? 0;

    /// <summary>
    /// Gets the tile X coordinate in the tile grid.
    /// </summary>
    public int TileX => TileHeader?.TileX ?? 0;

    /// <summary>
    /// Gets the tile Y coordinate in the tile grid.
    /// </summary>
    public int TileY => TileHeader?.TileY ?? 0;

    /// <summary>
    /// Re-targets this tile at another tile of the grid, zeroing its samples.
    /// </summary>
    /// <param name="tileHeader">The tile header containing metadata.</param>
    /// <param name="tileBounds">Bounds of the tile on the reference grid.</param>
    /// <param name="decodingParameters">The resolution the tile is decoded at.</param>
    public void Reset(JpxTileHeader tileHeader, in JpxRectangle tileBounds, in JpxDecodingParameters decodingParameters)
    {
        TileHeader = tileHeader ?? throw new ArgumentNullException(nameof(tileHeader));

        int levelsToSkip = decodingParameters.LevelsToSkip;

        if (_header.CodingStyle != null)
        {
            levelsToSkip = Math.Min(levelsToSkip, _header.CodingStyle.DecompositionLevels);
        }

        X = JpxBandGeometry.GetResolutionCoordinate(tileBounds.X, levelsToSkip);
        Y = JpxBandGeometry.GetResolutionCoordinate(tileBounds.Y, levelsToSkip);
        Width = decodingParameters.ReduceDimension(tileBounds.Width);
        Height = decodingParameters.ReduceDimension(tileBounds.Height);

        for (int index = 0; index < ComponentSelection.Count; index++)
        {
            int component = ComponentSelection[index];
            JpxRectangle tileComponentBounds = JpxBandGeometry.GetTileComponentBounds(tileBounds, _header.Components[component]);
            int componentX = JpxBandGeometry.GetResolutionCoordinate(tileComponentBounds.X, levelsToSkip);
            int componentY = JpxBandGeometry.GetResolutionCoordinate(tileComponentBounds.Y, levelsToSkip);

            _componentBounds[component] = new JpxRectangle(
                componentX,
                componentY,
                JpxBandGeometry.GetResolutionCoordinate(tileComponentBounds.Right, levelsToSkip) - componentX,
                JpxBandGeometry.GetResolutionCoordinate(tileComponentBounds.Bottom, levelsToSkip) - componentY);

            GetComponentData(component).Clear();
        }
    }

    /// <summary>
    /// Returns the bounds of the samples of <paramref name="component"/> on the component's own sample grid, at the
    /// decoded resolution.
    /// </summary>
    /// <param name="component">Index of a component of <see cref="ComponentSelection"/>.</param>
    public JpxRectangle GetComponentBounds(int component) => _componentBounds[component];

    /// <summary>
    /// Returns the decoded samples of <paramref name="component"/>, indexed by [y * width + x] with the width of
    /// <see cref="GetComponentBounds"/>; empty for a component outside <see cref="ComponentSelection"/>.
    /// </summary>
    /// <param name="component">Index of the component.</param>
    public Span<int> GetComponentData(int component)
    {
        if (!IsComponentDecoded(component))
        {
            return Span<int>.Empty;
        }

        JpxRectangle bounds = _componentBounds[component];

        return _components[component].Get<int>(bounds.Width * bounds.Height);
    }

    /// <summary>
    /// Returns whether <paramref name="component"/> is part of <see cref="ComponentSelection"/>
    /// and therefore holds reconstructed samples.
    /// </summary>
    public bool IsComponentDecoded(int component)
    {
        for (int index = 0; index < ComponentSelection.Count; index++)
        {
            if (ComponentSelection[index] == component)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns the buffer holding the samples of <paramref name="component"/>, one of <see cref="ComponentSelection"/>.
    /// </summary>
    internal JpxScratchBuffer GetComponentBuffer(int component) => _components[component];

    /// <summary>
    /// Gives back the memory of the component samples.
    /// </summary>
    public void Dispose()
    {
        foreach (JpxScratchBuffer component in _components)
        {
            component.Dispose();
        }
    }
}
