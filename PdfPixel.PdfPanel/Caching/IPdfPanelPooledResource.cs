using System;

namespace PdfPixel.PdfPanel.Caching;

/// <summary>
/// A resource kept by a <see cref="PdfPanelResourcePool{TKey, TResource}"/>, which disposes it when it keeps it no longer.
/// </summary>
/// <typeparam name="TKey">What the resource can be reused for, such as its size.</typeparam>
public interface IPdfPanelPooledResource<TKey> : IDisposable
    where TKey : notnull
{
    /// <summary>
    /// Gets what the resource can be reused for, the same for as long as it exists.
    /// </summary>
    TKey Key { get; }

    /// <summary>
    /// Gets the bytes the resource holds, the same for as long as it exists.
    /// </summary>
    long Size { get; }
}
