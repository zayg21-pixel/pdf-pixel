using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging;

/// <summary>
/// Decoded image data a document keeps for reuse, in one category of its memory pool. Each piece of data kept is
/// dropped on its own by <see cref="Trim"/>, the data released longest ago first; the data of an image being drawn is
/// kept.
/// </summary>
public sealed class PdfDecodedImageCache
{
    private readonly Dictionary<PdfImage, DecodedRecord> _records = [];
    private readonly LinkedList<DecodedEntry> _releasedEntries = [];
    private readonly PdfMemoryPool _memoryPool;
    private readonly int _category;

    internal PdfDecodedImageCache(PdfMemoryPool memoryPool, PdfMemoryCategory category)
    {
        _memoryPool = memoryPool;
        _category = (int)category;
    }

    /// <summary>
    /// Drops the data released longest ago until the data kept fits <paramref name="capacity"/> bytes; the data of an
    /// image being drawn is kept.
    /// </summary>
    /// <param name="capacity">The bytes of decoded image data to keep at most.</param>
    public void Trim(long capacity)
    {
        while (_memoryPool.CategorySizes[_category] > capacity)
        {
            LinkedListNode<DecodedEntry>? oldestNode = _releasedEntries.First;

            if (oldestNode == null)
            {
                return;
            }

            DecodedEntry oldestEntry = oldestNode.Value;
            DecodedRecord record = _records[oldestEntry.Image];

            _releasedEntries.Remove(oldestNode);
            oldestEntry.Block.Dispose();
            record.Entries.Remove(oldestEntry.Key);

            if (record.Entries.Count == 0)
            {
                _records.Remove(oldestEntry.Image);
            }
        }
    }

    /// <summary>
    /// Keeps <paramref name="block"/>, decoded from <paramref name="image"/>, under <paramref name="key"/>; the cache
    /// owns the block from now on.
    /// </summary>
    internal void PutDecoded(PdfImage image, in PdfImageCacheKey key, in PdfMemoryBlock block)
    {
        if (!_records.TryGetValue(image, out DecodedRecord? record))
        {
            record = new DecodedRecord();
            _records.Add(image, record);
        }

        if (record.Entries.TryGetValue(key, out DecodedEntry? entry))
        {
            entry.Block.Dispose();
            entry.Block = block;
        }
        else
        {
            entry = new DecodedEntry(image, key, block);
            record.Entries.Add(key, entry);
            record.UsedEntries.Add(entry);
        }

        MarkInUse(record, entry);
    }

    /// <summary>
    /// Returns the data decoded from <paramref name="image"/> kept under <paramref name="key"/>, kept until
    /// <see cref="ReleaseDecoded"/>, or <see langword="null"/> when the cache no longer has it.
    /// </summary>
    internal ReadOnlyMemory<byte>? FindDecoded(PdfImage image, in PdfImageCacheKey key)
    {
        if (!_records.TryGetValue(image, out DecodedRecord? record) || !record.Entries.TryGetValue(key, out DecodedEntry? entry))
        {
            return null;
        }

        MarkInUse(record, entry);

        return entry.Block.Memory;
    }

    /// <summary>
    /// Ends the draw of <paramref name="image"/>: the data it used may be dropped by <see cref="Trim"/> from now on,
    /// after the data released before it.
    /// </summary>
    internal void ReleaseDecoded(PdfImage image)
    {
        if (!_records.TryGetValue(image, out DecodedRecord? record))
        {
            return;
        }

        foreach (DecodedEntry entry in record.UsedEntries)
        {
            _releasedEntries.AddLast(entry.Node);
        }

        record.UsedEntries.Clear();
    }

    /// <summary>
    /// Drops every piece of data kept.
    /// </summary>
    internal void Clear()
    {
        foreach (DecodedRecord record in _records.Values)
        {
            foreach (DecodedEntry entry in record.Entries.Values)
            {
                entry.Block.Dispose();
            }
        }

        _records.Clear();
        _releasedEntries.Clear();
    }

    private void MarkInUse(DecodedRecord record, DecodedEntry entry)
    {
        if (entry.Node.List != null)
        {
            _releasedEntries.Remove(entry.Node);
            record.UsedEntries.Add(entry);
        }
    }

    /// <summary>
    /// The data kept for one image.
    /// </summary>
    private sealed class DecodedRecord
    {
        public Dictionary<PdfImageCacheKey, DecodedEntry> Entries { get; } = [];

        public List<DecodedEntry> UsedEntries { get; } = [];
    }

    /// <summary>
    /// One piece of data kept, in the list of released data while no draw uses it.
    /// </summary>
    private sealed class DecodedEntry
    {
        public DecodedEntry(PdfImage image, in PdfImageCacheKey key, in PdfMemoryBlock block)
        {
            Image = image;
            Key = key;
            Block = block;
            Node = new LinkedListNode<DecodedEntry>(this);
        }

        public PdfImage Image { get; }

        public PdfImageCacheKey Key { get; }

        public PdfMemoryBlock Block { get; set; }

        public LinkedListNode<DecodedEntry> Node { get; }
    }
}
