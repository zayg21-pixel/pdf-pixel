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
    private readonly int[] _originalSelectedIndices;
    private readonly int _originalTopIndex;

    internal PdfChoiceFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes, ReadSelection(attributes.Value), ReadSelection(attributes.DefaultValue))
    {
        Options = ReadOptions(dictionary.GetArray(PdfTokens.OptKey));
        _originalSelectedIndices = FindSelectedOptions(Value, dictionary.GetArray(PdfTokens.IndicesKey)?.GetIntegerArray() ?? Array.Empty<int>());
        SelectedIndices = _originalSelectedIndices;
        _originalTopIndex = dictionary.GetIntegerOrDefault(PdfTokens.TopIndexKey);
        TopIndex = _originalTopIndex;
    }

    /// <summary>
    /// Gets the options the user chooses from (/Opt), in order; empty when there are none.
    /// </summary>
    public IReadOnlyList<PdfChoiceFormFieldOption> Options { get; }

    /// <summary>
    /// Gets the indices of the options the value selects, in ascending order; empty when it selects none. Of options with
    /// the same export value, the ones listed in /I are selected.
    /// </summary>
    public IReadOnlyList<int> SelectedIndices { get; private set; }

    /// <summary>
    /// Gets the index of the first option visible in a list box: the one in the file (/TI) until it is scrolled.
    /// </summary>
    public int TopIndex { get; private set; }

    /// <summary>
    /// Gets whether the field is a list box, not a combo box.
    /// </summary>
    public bool IsListBox => (Flags & PdfFormFieldFlags.Combo) == 0;

    /// <summary>
    /// Gets whether the value can be any text, not only one of the options: the field is an editable combo box.
    /// </summary>
    public bool AllowsText => !IsListBox && (Flags & PdfFormFieldFlags.Edit) != 0;

    /// <summary>
    /// Gets whether several options can be selected at once.
    /// </summary>
    public bool AllowsSeveralOptions => IsListBox && (Flags & PdfFormFieldFlags.MultiSelect) != 0;

    /// <summary>
    /// Whether the widgets react to being pressed: those of a combo box do, as it opens. A press on a list box or
    /// an editable combo box only starts editing it.
    /// </summary>
    internal override bool HasPressedEffect => !IsListBox && !AllowsText;

    /// <summary>
    /// Whether the widgets are drawn from the field; an edited one always is, as the appearance streams show the original
    /// value.
    /// </summary>
    internal override bool NeedsAppearance => IsEdited || base.NeedsAppearance;

    /// <summary>
    /// Selects the options at <paramref name="indices"/> in place of the current ones; none when it is empty.
    /// </summary>
    /// <param name="indices">Indices in <see cref="Options"/>, more than one only in a list box with
    /// <see cref="PdfFormFieldFlags.MultiSelect"/>.</param>
    public void Select(IReadOnlyList<int> indices)
    {
        if (indices == null)
        {
            throw new ArgumentNullException(nameof(indices));
        }

        int[] selectedIndices = indices.Distinct().OrderBy(index => index).ToArray();

        if (selectedIndices.Any(index => index < 0 || index >= Options.Count))
        {
            throw new ArgumentOutOfRangeException(nameof(indices));
        }

        if (selectedIndices.Length > 1 && !AllowsSeveralOptions)
        {
            throw new ArgumentException("The field allows one selected option only.", nameof(indices));
        }

        if (selectedIndices.Length == Value.Count && selectedIndices.SequenceEqual(SelectedIndices))
        {
            return;
        }

        EditValue(Array.ConvertAll(selectedIndices, index => Options[index].ExportValue));
        SelectedIndices = selectedIndices;
    }

    /// <summary>
    /// Changes the text of an editable combo box, and selects the option that displays it when there is one.
    /// </summary>
    /// <param name="text">The new text; empty for no value.</param>
    public void SetText(in PdfString text)
    {
        if (!AllowsText)
        {
            throw new InvalidOperationException("The field is not an editable combo box.");
        }

        for (int index = 0; index < Options.Count; index++)
        {
            if (Options[index].DisplayText == text)
            {
                Select([index]);
                return;
            }
        }

        if (text.IsEmpty)
        {
            Select([]);
            return;
        }

        if (SelectedIndices.Count == 0 && Value.Count == 1 && Value[0] == text)
        {
            return;
        }

        EditValue(new PdfString[] { text });
        SelectedIndices = Array.Empty<int>();
    }

    /// <summary>
    /// Scrolls a list box so that the option at <paramref name="topIndex"/> is the first visible one. This is no edit of
    /// the value.
    /// </summary>
    /// <param name="topIndex">Index in <see cref="Options"/>.</param>
    public void ScrollTo(int topIndex)
    {
        if (topIndex < 0 || topIndex >= Options.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(topIndex));
        }

        TopIndex = topIndex;
    }

    /// <inheritdoc />
    public override void DiscardEdit()
    {
        base.DiscardEdit();
        SelectedIndices = _originalSelectedIndices;
        TopIndex = _originalTopIndex;
    }

    /// <inheritdoc />
    public override void ResetToDefault()
    {
        if (!Value.SequenceEqual(DefaultValue))
        {
            EditValue(DefaultValue);
            SelectedIndices = FindSelectedOptions(DefaultValue, Array.Empty<int>());
        }
    }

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
        PdfChoiceFieldRenderer.Render(processor, widget, this, visualState, renderingParameters, observer);
    }

    private int[] FindSelectedOptions(IReadOnlyList<PdfString> values, int[] listedIndices)
    {
        string[] exportValues = Options.Select(option => option.ExportValue.DecodePdfString()).ToArray();
        string[] displayTexts = Options.Select(option => option.DisplayText.DecodePdfString()).ToArray();
        SortedSet<int> selectedIndices = [];

        foreach (PdfString value in values)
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
