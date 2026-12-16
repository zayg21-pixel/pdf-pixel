using System;

namespace PdfPixel.Fonts.Cff;

/// <summary>
/// A CFF INDEX whose entries are read from the font's stream when first asked for, then kept. Reads lock the
/// stream, which typefaces shared between documents read from on several threads.
/// </summary>
internal sealed class CffLazyIndex
{
    private readonly CffSource _source;
    private readonly CffIndex _index;
    private ReadOnlyMemory<byte>?[]? _entries;

    /// <summary>
    /// Initializes a new instance of the <see cref="CffLazyIndex"/> class over <paramref name="index"/>, whose
    /// entries are read from <paramref name="source"/>.
    /// </summary>
    public CffLazyIndex(in CffSource source, in CffIndex index)
    {
        _source = source;
        _index = index;
    }

    /// <summary>
    /// Gets an index with no entries.
    /// </summary>
    public static CffLazyIndex Empty { get; } = new(default, new CffIndex(0, 0, Array.Empty<int>(), 0));

    /// <summary>
    /// Gets the number of entries.
    /// </summary>
    public int Count => _index.Count;

    /// <summary>
    /// Returns entry <paramref name="entryIndex"/>, reading it on first use.
    /// </summary>
    public ReadOnlyMemory<byte> Get(int entryIndex)
    {
        if (_entries == null)
        {
            _entries = new ReadOnlyMemory<byte>?[_index.Count];
        }

        ReadOnlyMemory<byte>? entry = _entries[entryIndex];

        if (entry == null)
        {
            int start = _index.Offsets[entryIndex] - 1;
            int end = _index.Offsets[entryIndex + 1] - 1;
            entry = _source.Read(_index.DataStart + start, end - start);
            _entries[entryIndex] = entry;
        }

        return entry.Value;
    }
}
