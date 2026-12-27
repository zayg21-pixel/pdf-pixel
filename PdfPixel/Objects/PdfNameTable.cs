using System;
using System.Collections.Generic;

namespace PdfPixel.Objects;

/// <summary>
/// The names read from a document, each kept once.
/// </summary>
internal sealed class PdfNameTable
{
    private readonly Dictionary<PdfString, PdfNameValue> _names = [];
    private readonly PdfValueList<byte> _nameBytes = new();

    /// <summary>
    /// Returns the name <paramref name="name"/> holds, without its slash and with its #-escapes decoded. Its bytes are
    /// read only during the call.
    /// </summary>
    public PdfNameValue GetOrCreate(in PdfString name)
    {
        if (!_names.TryGetValue(name, out PdfNameValue? value))
        {
            PdfString keptName = new(name.Value.ToArray());
            value = new PdfNameValue(keptName);
            _names.Add(keptName, value);
        }

        return value;
    }

    /// <summary>
    /// Returns the name the bytes <paramref name="name"/> hold, without its slash and with its #-escapes decoded.
    /// </summary>
    public PdfNameValue GetOrCreate(in ReadOnlySpan<byte> name)
    {
        _nameBytes.Clear();

        foreach (byte nameByte in name)
        {
            _nameBytes.Add(nameByte);
        }

        return GetOrCreate(new PdfString(_nameBytes.Memory));
    }
}
