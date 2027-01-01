using PdfPixel.Forms;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;
using System.Collections.Generic;

namespace PdfPixel.Actions;

/// <summary>
/// Represents a ResetForm action that returns form fields to their default values.
/// </summary>
public class PdfResetFormAction : PdfAction
{
    private const int ExcludeFlag = 1 << 0;

    private readonly IPdfDocumentInternal _document;

    /// <summary>
    /// Initializes a new instance of the <see cref="PdfResetFormAction"/> class.
    /// </summary>
    /// <param name="actionDictionary">The PDF dictionary representing the ResetForm action.</param>
    internal PdfResetFormAction(PdfDictionary actionDictionary)
        : base(PdfActionType.ResetForm)
    {
        _document = actionDictionary.Document;
        Targets = ReadTargets(actionDictionary.GetArray(PdfTokens.FieldsKey));
        ExcludeTargets = (actionDictionary.GetIntegerOrDefault(PdfTokens.FlagsKey) & ExcludeFlag) != 0;
    }

    /// <summary>
    /// The fields the action names (/Fields), or <see langword="null"/> when it resets every field of the form.
    /// </summary>
    public IReadOnlyList<PdfFormFieldTarget>? Targets { get; }

    /// <summary>
    /// Whether every field is reset except <see cref="Targets"/> (/Flags), instead of only these.
    /// </summary>
    public bool ExcludeTargets { get; }

    /// <summary>
    /// Returns the fields to reset. A group of fields among <see cref="Targets"/> stands for the fields in it.
    /// </summary>
    public IReadOnlyList<PdfTerminalFormField> GetFields()
    {
        List<PdfTerminalFormField> targetFields = [];

        foreach (PdfFormFieldTarget target in Targets ?? Array.Empty<PdfFormFieldTarget>())
        {
            AddTerminalFields(target.GetFields(), targetFields);
        }

        if (Targets != null && !ExcludeTargets)
        {
            return targetFields;
        }

        List<PdfTerminalFormField> fields = [];
        AddTerminalFields(_document.InteractiveForm?.GetFields() ?? Array.Empty<PdfFormField>(), fields);
        HashSet<PdfTerminalFormField> excludedFields = [.. targetFields];
        fields.RemoveAll(excludedFields.Contains);

        return fields;
    }

    /// <summary>
    /// Returns a string representation of this ResetForm action.
    /// </summary>
    /// <returns>A string describing the action.</returns>
    public override string ToString() => "ResetForm Action";

    private static void AddTerminalFields(IReadOnlyList<PdfFormField> fields, List<PdfTerminalFormField> terminalFields)
    {
        foreach (PdfFormField field in fields)
        {
            if (field is PdfFormFieldContainer container)
            {
                AddTerminalFields(container.GetFields(), terminalFields);
            }
            else if (field is PdfTerminalFormField terminalField)
            {
                terminalFields.Add(terminalField);
            }
        }
    }

    private static List<PdfFormFieldTarget>? ReadTargets(PdfArray? targetArray)
    {
        if (targetArray == null)
        {
            return null;
        }

        List<PdfFormFieldTarget> targets = [];

        for (int index = 0; index < targetArray.Count; index++)
        {
            PdfObject? targetObject = targetArray.GetObject(index);
            if (targetObject != null)
            {
                targets.Add(new PdfFormFieldTarget(targetObject));
            }
        }

        return targets;
    }
}
