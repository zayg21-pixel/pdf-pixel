using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Caching;

/// <summary>
/// Resources kept for reuse by a key, such as their size: of the resources returned, the pool keeps at most
/// <see cref="MaxResourcesSize"/> bytes free, and disposes those returned longest ago first.
/// </summary>
/// <typeparam name="TKey">What a resource can be reused for, such as its size.</typeparam>
/// <typeparam name="TResource">The resources kept.</typeparam>
public sealed class PdfPanelResourcePool<TKey, TResource>
    where TKey : notnull
    where TResource : class, IPdfPanelPooledResource<TKey>
{
    /// <summary>
    /// Default of <see cref="MaxResourcesSize"/>, 8 megabytes.
    /// </summary>
    public const long DefaultMaxResourcesSize = 8 * 1024 * 1024;

    private readonly List<TResource> _freeResources = [];
    private long _freeSize;

    /// <summary>
    /// Initializes an empty pool.
    /// </summary>
    /// <param name="maxResourcesSize">Most bytes of free resources the pool keeps.</param>
    public PdfPanelResourcePool(long maxResourcesSize = DefaultMaxResourcesSize)
    {
        if (maxResourcesSize < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxResourcesSize));
        }

        MaxResourcesSize = maxResourcesSize;
    }

    /// <summary>
    /// Gets the most bytes of free resources the pool keeps.
    /// </summary>
    public long MaxResourcesSize { get; }

    /// <summary>
    /// Returns a free resource of <paramref name="key"/>, or <see langword="null"/> when the pool keeps none, in which
    /// case the caller creates the resource. Either way the resource is to be returned with <see cref="Release"/>.
    /// </summary>
    public TResource? Rent(TKey key)
    {
        int index = _freeResources.FindIndex(free => EqualityComparer<TKey>.Default.Equals(free.Key, key));

        if (index < 0)
        {
            return null;
        }

        TResource resource = _freeResources[index];
        _freeResources.RemoveAt(index);
        _freeSize -= resource.Size;

        return resource;
    }

    /// <summary>
    /// Takes back <paramref name="resource"/>, rented with <see cref="Rent"/>, and disposes the free resources returned
    /// longest ago until the others hold at most <see cref="MaxResourcesSize"/> bytes.
    /// </summary>
    public void Release(TResource resource)
    {
        if (resource == null)
        {
            throw new ArgumentNullException(nameof(resource));
        }

        _freeResources.Add(resource);
        _freeSize += resource.Size;

        while (_freeSize > MaxResourcesSize)
        {
            TResource oldest = _freeResources[0];
            _freeResources.RemoveAt(0);
            _freeSize -= oldest.Size;
            oldest.Dispose();
        }
    }
}
