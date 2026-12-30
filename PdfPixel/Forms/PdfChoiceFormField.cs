using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;
using System.Collections.Generic;

namespace PdfPixel.Forms;

/// <summary>
/// A combo box or a list box. Its value is the selected export values, empty when nothing is selected; an editable
/// combo box may hold a value that is none of <see cref="Options"/>.
/// </summary>
public sealed class PdfChoiceFormField : PdfValueFormField<IReadOnlyList<PdfString>>
{
    internal PdfChoiceFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes, ReadSelection)
    {
        Options = ReadOptions(dictionary.GetArray(PdfTokens.OptKey));
        SelectedIndices = dictionary.GetArray(PdfTokens.IndicesKey)?.GetIntegerArray();
        TopIndex = dictionary.GetIntegerOrDefault(PdfTokens.TopIndexKey);
    }

    /// <summary>
    /// Gets the options the user chooses from (/Opt), in order; empty when there are none.
    /// </summary>
    public IReadOnlyList<PdfChoiceFormFieldOption> Options { get; }

    /// <summary>
    /// Gets the indices of the selected options (/I), or <see langword="null"/> when absent.
    /// </summary>
    public IReadOnlyList<int>? SelectedIndices { get; }

    /// <summary>
    /// Gets the index of the first option visible in a list box (/TI).
    /// </summary>
    public int TopIndex { get; }

    private static List<PdfChoiceFormFieldOption> ReadOptions(PdfArray? optionArray)
    {
        List<PdfChoiceFormFieldOption> options = [];
        if (optionArray == null)
        {
            return options;
        }

        for (int index = 0; index < optionArray.Count; index++)
        {
            // An invalid entry stays as an empty option, as /I and /TI count the entries.
            PdfArray? pair = optionArray.GetArray(index);
            if (pair?.Count >= 2)
            {
                options.Add(new PdfChoiceFormFieldOption(pair.GetStringOrDefault(0), pair.GetStringOrDefault(1)));
            }
            else
            {
                PdfString text = optionArray.GetStringOrDefault(index);
                options.Add(new PdfChoiceFormFieldOption(text, text));
            }
        }

        return options;
    }

    private static PdfString[] ReadSelection(PdfObject? valueObject)
    {
        PdfArray? valueArray = valueObject?.Value.AsArray();
        if (valueArray != null)
        {
            return valueArray.GetStrings();
        }

        PdfString? value = valueObject?.Value.AsString();
        if (value == null)
        {
            return Array.Empty<PdfString>();
        }

        return new PdfString[] { value.Value };
    }
}
