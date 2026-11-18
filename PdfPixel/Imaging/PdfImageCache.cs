using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging;

/// <summary>
/// Images a document keeps for reuse. An inline image is kept under its <see cref="InlineImageKey"/>. An inline image that
/// repeats, in the same content stream or in another one such as a form or the glyph procedure of a Type3 font, is read once
/// and shared. The decoded data of images is kept until <see cref="Trim"/>, which drops the images released longest ago
/// first.
/// </summary>
internal sealed class PdfImageCache : IDisposable
{
    private readonly Dictionary<InlineImageKey, PdfImage> _inlineImages = [];
    private readonly Dictionary<PdfImage, DecodedRecord> _decodedRecords = [];
    private readonly PdfMemoryPool _memoryPool;
    private readonly int _category;
    private long _releaseCount;

    public PdfImageCache(PdfMemoryPool memoryPool, int category)
    {
        _memoryPool = memoryPool;
        _category = category;
    }

    /// <summary>
    /// Returns the inline image kept under <paramref name="key"/>, or null when none is.
    /// </summary>
    public PdfImage? GetInlineImage(in InlineImageKey key)
    {
        _inlineImages.TryGetValue(key, out PdfImage? image);

        return image;
    }

    /// <summary>
    /// Keeps <paramref name="image"/> as the inline image under <paramref name="key"/>.
    /// </summary>
    public void AddInlineImage(in InlineImageKey key, PdfImage image)
        => _inlineImages[key] = image ?? throw new ArgumentNullException(nameof(image));

    /// <summary>
    /// Keeps <paramref name="block"/>, decoded from <paramref name="image"/>, under <paramref name="key"/>; the cache
    /// owns the block from now on.
    /// </summary>
    public void PutDecoded(PdfImage image, in PdfImageCacheKey key, in PdfMemoryBlock block)
    {
        DecodedRecord record = GetDecodedRecord(image);

        if (record.Entries.TryGetValue(key, out PdfMemoryBlock previous))
        {
            previous.Dispose();
        }

        record.Entries[key] = block;
    }

    /// <summary>
    /// Returns the data decoded from <paramref name="image"/> kept under <paramref name="key"/>, kept until
    /// <see cref="ReleaseDecoded"/>, or <see langword="null"/> when the cache no longer has it.
    /// </summary>
    public ReadOnlyMemory<byte>? FindDecoded(PdfImage image, in PdfImageCacheKey key)
    {
        if (!_decodedRecords.TryGetValue(image, out DecodedRecord? record) || !record.Entries.TryGetValue(key, out PdfMemoryBlock block))
        {
            return null;
        }

        record.IsInUse = true;

        return block.Memory;
    }

    /// <summary>
    /// Ends the draw of <paramref name="image"/>: its decoded data may be dropped by <see cref="Trim"/> from now on.
    /// </summary>
    public void ReleaseDecoded(PdfImage image)
    {
        if (_decodedRecords.TryGetValue(image, out DecodedRecord? record))
        {
            record.IsInUse = false;
            _releaseCount++;
            record.ReleaseOrder = _releaseCount;
        }
    }

    /// <summary>
    /// Drops the decoded data of the images released longest ago until the category fits <paramref name="capacity"/>;
    /// the data of an image being drawn is kept.
    /// </summary>
    public void Trim(long capacity)
    {
        while (_memoryPool.CategorySizes[_category] > capacity)
        {
            PdfImage? oldestImage = null;
            DecodedRecord? oldestRecord = null;

            foreach (KeyValuePair<PdfImage, DecodedRecord> pair in _decodedRecords)
            {
                if (!pair.Value.IsInUse && (oldestRecord == null || pair.Value.ReleaseOrder < oldestRecord.ReleaseOrder))
                {
                    oldestImage = pair.Key;
                    oldestRecord = pair.Value;
                }
            }

            if (oldestImage == null || oldestRecord == null)
            {
                return;
            }

            oldestRecord.Dispose();
            _decodedRecords.Remove(oldestImage);
        }
    }

    /// <summary>
    /// Drops every kept image and decoded data.
    /// </summary>
    public void Clear()
    {
        _inlineImages.Clear();
        DisposeDecoded();
    }

    private DecodedRecord GetDecodedRecord(PdfImage image)
    {
        if (!_decodedRecords.TryGetValue(image, out DecodedRecord? record))
        {
            record = new DecodedRecord();
            _decodedRecords.Add(image, record);
        }

        record.IsInUse = true;

        return record;
    }

    private void DisposeDecoded()
    {
        foreach (DecodedRecord record in _decodedRecords.Values)
        {
            record.Dispose();
        }

        _decodedRecords.Clear();
    }

    /// <inheritdoc />
    public void Dispose() => DisposeDecoded();

    /// <summary>
    /// The decoded data kept for one image.
    /// </summary>
    private sealed class DecodedRecord : IDisposable
    {
        public Dictionary<PdfImageCacheKey, PdfMemoryBlock> Entries { get; } = [];

        public bool IsInUse { get; set; }

        public long ReleaseOrder { get; set; }

        public void Dispose()
        {
            foreach (PdfMemoryBlock block in Entries.Values)
            {
                block.Dispose();
            }

            Entries.Clear();
        }
    }
}
