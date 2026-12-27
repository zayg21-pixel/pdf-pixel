# Design: interning PDF names

Status: proposed, not approved, not implemented (2026-12-27). Delayed until the inline image and stream ownership changes are committed.

## Problem

Every name read creates a `PdfNameValue` and a `byte[]`, also when the document has already read the same name. This holds for dictionary keys, dictionary values, array items and content stream operands.

- Names in loaded objects stay in memory: about 32 bytes for a dictionary key (its `byte[]`; the `PdfNameValue` around it is thrown away), about 64 bytes for a value or array item. Both are estimates for 64-bit, not measured.
- Names in content streams are garbage.

## Goal

Each distinct name of a document is created once. Every later read of it returns the same `PdfNameValue`. Strings, `(...)` and `<...>`, are not interned.

## The table

In `PdfPixel/Objects/PdfNameTable.cs`:

```csharp
/// <summary>
/// The names read from a document, each kept once.
/// </summary>
internal sealed class PdfNameTable
{
    private readonly Dictionary<ulong, PdfNameValue> _names = [];

    /// <summary>
    /// Returns the name <paramref name="name"/> holds, without its slash and with its #-escapes decoded.
    /// </summary>
    public PdfNameValue GetOrCreate(in ReadOnlySpan<byte> name)
    {
        ulong hash = XxHash3.HashToUInt64(name);

        if (!_names.TryGetValue(hash, out PdfNameValue? value))
        {
            value = new PdfNameValue(new PdfString(name.ToArray()));
            _names.Add(hash, value);
        }
        else if (!name.SequenceEqual(value.Value.Value.Span))
        {
            // Another name has the same hash: this one is not shared.
            value = new PdfNameValue(new PdfString(name.ToArray()));
        }

        return value;
    }
}
```

The key is a hash because a lookup by `PdfString` would need its bytes created first. The bytes are compared, so a wrong name is never returned.

## Where it is used

Names are created in two places only, both in `PdfParser`:

```csharp
// PdfParser.String.cs, ReadName(), after the bytes are read and #xx is decoded
return _document.NameTable.GetOrCreate(localBuffer.Items);

// PdfParser.ContentStream.cs, ReadContentValue, the branch for a name without #xx
return document.NameTable.GetOrCreate(data.Slice(1));
```

- `#xx` is decoded first, so `/A#42` and `/AB` share one object.
- Dictionary keys need no change: the dictionary keeps the `PdfString` of the name, which shares its bytes.

## Everything that changes

| Member | Change |
|---|---|
| `PdfNameTable` | new, internal |
| `IPdfDocumentInternal.NameTable` | new, internal; created in the `PdfDocument` constructor, before anything is parsed |
| `PdfParser.ReadName`, `ReadContentValue` | take names from the table |
| `PdfParser._localBuffer`, `GetEmptyLocalBuffer` | `List<byte>` → `PdfValueList<byte>`, whose `Items` is a span on every target |
| `PdfParser.ReadString`, `ReadHexString` | `localBuffer.ToArray()` → `localBuffer.Items.ToArray()` |

No public API and no caller of the parser changes. `PdfParser._values` stays a `List<PdfValue>`: it is thread-static, and `PdfValueList` does not erase removed items, so it would keep a closed document in memory.

## Decisions

| Question | Choice | Why |
|---|---|---|
| Per document or static | Per document | A static table that grows keeps names of closed documents and is written from several threads. A static table of known names misses the names producers choose: resources (`/F1`, `/GS0`), spot colors, glyph names, private keys |
| Size limit | None | One entry per distinct name, kept until the document is released |
| Lock | None | The parser already runs under `DocumentLocker` |
| Sharing safe | Yes | `PdfNameValue` is immutable, and a search found no comparison of names by reference |

## What it does not do

- Every name read still costs a hash and a lookup, so parsing may get slightly slower where names rarely repeat.
- Inline image entries are still read twice, only without new name objects for repeated names.
- `AsEnum` stays as it is. A reader of enums straight from content stream bytes was considered and rejected: besides inline images only `ri` and the Type 3 check of `cs`/`CS` read a name for its enum alone.

## Checks

1. Before and after, on issue2618.pdf, one tagged PDF and one ordinary PDF: memory held after loading, bytes allocated per recording, parsing time.
2. Count of names read and of distinct names in the same files.
3. Core library on all targets without warnings; Gold, WPF demo, Examples and web builds.
4. Gold compare.

If ordinary PDFs gain nothing, the change is dropped.
