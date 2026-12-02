using PdfPixel.Jpx.Decoding;
using System;
using System.Collections.Generic;

namespace PdfPixel.Jpx;

/// <summary>
/// Holds one decoded JPX tile's component samples, in memory rented from an allocator and given back when disposed.
/// </summary>
public sealed class JpxTile : IDisposable
{
    private readonly JpxScratchBuffer[] _components;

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
        _components = new JpxScratchBuffer[ComponentCount];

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
    /// Gets the tile width in pixels.
    /// </summary>
    public int Width { get; private set; }

    /// <summary>
    /// Gets the tile height in pixels.
    /// </summary>
    public int Height { get; private set; }

    /// <summary>
    /// Gets the number of samples per component in this tile.
    /// </summary>
    public int SampleCount => Width * Height;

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
    /// <param name="width">Tile width in pixels.</param>
    /// <param name="height">Tile height in pixels.</param>
    public void Reset(JpxTileHeader tileHeader, int width, int height)
    {
        TileHeader = tileHeader ?? throw new ArgumentNullException(nameof(tileHeader));
        Width = width;
        Height = height;

        for (int index = 0; index < ComponentSelection.Count; index++)
        {
            _components[ComponentSelection[index]].Get<int>(SampleCount).Clear();
        }
    }

    /// <summary>
    /// Returns the decoded samples of <paramref name="component"/>, indexed by [y * Width + x]; empty for a component
    /// outside <see cref="ComponentSelection"/>.
    /// </summary>
    /// <param name="component">Index of the component.</param>
    public Span<int> GetComponentData(int component)
    {
        if (!IsComponentDecoded(component))
        {
            return Span<int>.Empty;
        }

        return _components[component].Get<int>(SampleCount);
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
