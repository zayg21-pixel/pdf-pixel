using PdfPixel.Objects;
using PdfPixel.Parsing;
using System.Collections.Generic;

namespace PdfPixel.Actions;

/// <summary>
/// Represents a Hide action that hides or shows annotations.
/// </summary>
public class PdfHideAction : PdfAction
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfHideAction"/> class.
    /// </summary>
    /// <param name="actionDictionary">The PDF dictionary representing the Hide action.</param>
    internal PdfHideAction(PdfDictionary actionDictionary)
        : base(PdfActionType.Hide)
    {
        Targets = ReadTargets(actionDictionary);
        Hide = actionDictionary.GetBoolean(PdfTokens.HideKey) ?? true;
    }

    /// <summary>
    /// What to hide or show (/T), in order; empty when the action names nothing.
    /// </summary>
    public IReadOnlyList<PdfHideActionTarget> Targets { get; }

    /// <summary>
    /// Whether the annotations are hidden (/H); <see langword="false"/> shows them.
    /// </summary>
    public bool Hide { get; }

    /// <summary>
    /// Returns a string representation of this Hide action.
    /// </summary>
    /// <returns>A string describing the action.</returns>
    public override string ToString() => "Hide Action";

    private static List<PdfHideActionTarget> ReadTargets(PdfDictionary actionDictionary)
    {
        List<PdfHideActionTarget> targets = [];
        PdfArray? targetArray = actionDictionary.GetArray(PdfTokens.HideTargetKey);

        if (targetArray == null)
        {
            PdfObject? targetObject = actionDictionary.GetObject(PdfTokens.HideTargetKey);
            if (targetObject != null)
            {
                targets.Add(new PdfHideActionTarget(targetObject));
            }

            return targets;
        }

        for (int index = 0; index < targetArray.Count; index++)
        {
            PdfObject? targetObject = targetArray.GetObject(index);
            if (targetObject != null)
            {
                targets.Add(new PdfHideActionTarget(targetObject));
            }
        }

        return targets;
    }
}
