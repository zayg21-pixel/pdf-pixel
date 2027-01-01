using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Forms.Rendering;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.Forms;

/// <summary>
/// A combo box or a list box. Its value is the selected export values, empty when nothing is selected; an editable
/// combo box may hold a value that is none of <see cref="Options"/>.
/// </summary>
public sealed class PdfChoiceFormField : PdfValueFormField<IReadOnlyList<PdfString>>
{
    internal PdfChoiceFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes, ReadSelection(attributes.Value), ReadSelection(attributes.DefaultValue))
    {
        Options = ReadOptions(dictionary.GetArray(PdfTokens.OptKey));
        SelectedIndices = FindSelectedOptions(dictionary.GetArray(PdfTokens.IndicesKey)?.GetIntegerArray() ?? Array.Empty<int>());
        TopIndex = dictionary.GetIntegerOrDefault(PdfTokens.TopIndexKey);
    }

    /// <summary>
    /// Gets the options the user chooses from (/Opt), in order; empty when there are none.
    /// </summary>
    public IReadOnlyList<PdfChoiceFormFieldOption> Options { get; }

    /// <summary>
    /// Gets the indices of the options the value selects, in ascending order; empty when it selects none. Of options with
    /// the same export value, the ones listed in /I are selected.
    /// </summary>
    public IReadOnlyList<int> SelectedIndices { get; }

    /// <summary>
    /// Gets the index of the first option visible in a list box (/TI).
    /// </summary>
    public int TopIndex { get; }

    /// <inheritdoc />
    internal override bool HasPressedEffect => true;

    /// <inheritdoc />
    internal override void RenderFallback(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfWidgetAnnotation widget,
        PdfAnnotationVisualStateKind visualState,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfChoiceFieldRenderer.Render(processor, page, widget, this, visualState, renderer, renderingParameters, observer);
    }

    private int[] FindSelectedOptions(int[] listedIndices)
    {
        string[] exportValues = Options.Select(option => option.ExportValue.DecodePdfString()).ToArray();
        string[] displayTexts = Options.Select(option => option.DisplayText.DecodePdfString()).ToArray();
        SortedSet<int> selectedIndices = [];

        foreach (PdfString value in Value)
        {
            string text = value.DecodePdfString();
            int? index = FindOption(exportValues, text, listedIndices, selectedIndices)
                ?? FindOption(displayTexts, text, listedIndices, selectedIndices);

            if (index != null)
            {
                selectedIndices.Add(index.Value);
            }
        }

        return selectedIndices.ToArray();
    }

    private static int? FindOption(string[] optionTexts, string text, int[] listedIndices, SortedSet<int> selectedIndices)
    {
        foreach (int index in listedIndices.Concat(Enumerable.Range(0, optionTexts.Length)))
        {
            if (index >= 0 && index < optionTexts.Length && optionTexts[index] == text && !selectedIndices.Contains(index))
            {
                return index;
            }
        }

        return null;
    }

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
