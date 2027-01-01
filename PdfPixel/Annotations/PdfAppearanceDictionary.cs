using PdfPixel.Forms;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;
using System.Collections.Generic;

namespace PdfPixel.Annotations;

/// <summary>
/// Appearance dictionary of an annotation (AP): the forms it is drawn with in each visual state. A visual state has one
/// form, or several to choose from by name, such as those of a check box that is on and off.
/// </summary>
public sealed class PdfAppearanceDictionary
{
    private readonly PdfAppearanceEntry? _normal;
    private readonly PdfAppearanceEntry? _rollover;
    private readonly PdfAppearanceEntry? _down;

    private PdfAppearanceDictionary(PdfAppearanceEntry? normal, PdfAppearanceEntry? rollover, PdfAppearanceEntry? down)
    {
        _normal = normal;
        _rollover = rollover;
        _down = down;
    }

    /// <summary>
    /// Gets the names of the forms of the normal state (N), empty when it has one form or none.
    /// </summary>
    public IReadOnlyCollection<PdfString> StateNames => _normal?.Names ?? Array.Empty<PdfString>();

    /// <summary>
    /// Creates the appearance dictionary of an annotation.
    /// </summary>
    /// <param name="dictionary">The appearance dictionary (AP), or null when the annotation has none.</param>
    /// <returns>The appearance dictionary, or null when it has no form.</returns>
    internal static PdfAppearanceDictionary? FromDictionary(PdfDictionary? dictionary)
    {
        if (dictionary == null)
        {
            return null;
        }

        PdfAppearanceEntry? normal = PdfAppearanceEntry.FromDictionary(dictionary, PdfTokens.NKey);
        PdfAppearanceEntry? rollover = PdfAppearanceEntry.FromDictionary(dictionary, PdfTokens.RolloverKey);
        PdfAppearanceEntry? down = PdfAppearanceEntry.FromDictionary(dictionary, PdfTokens.DownKey);

        if (normal == null && rollover == null && down == null)
        {
            return null;
        }

        return new PdfAppearanceDictionary(normal, rollover, down);
    }

    /// <summary>
    /// Returns the form to draw in <paramref name="visualState"/>, the one of the normal state when it has none.
    /// </summary>
    /// <param name="visualState">The visual state.</param>
    /// <param name="name">Name of the form where a visual state has several, or null when none is chosen.</param>
    /// <returns>The form, or null when there is none to draw.</returns>
    public PdfForm? GetState(PdfAnnotationVisualStateKind visualState, PdfString? name) => GetForms(name).GetValue(visualState);

    /// <summary>
    /// Returns the visual states that have a form of their own.
    /// </summary>
    /// <param name="name">Name of the form where a visual state has several, or null when none is chosen.</param>
    public PdfAnnotationVisualStateKind GetSupportedStates(PdfString? name) => GetForms(name).SupportedStates;

    /// <summary>
    /// Returns whether any visual state has a form.
    /// </summary>
    /// <param name="name">Name of the form where a visual state has several, or null when none is chosen.</param>
    public bool HasForm(PdfString? name) => GetSupportedStates(name) != PdfAnnotationVisualStateKind.None;

    private PdfVisualStateValues<PdfForm?> GetForms(PdfString? name)
        => new(normal: _normal?.GetForm(name), rollover: _rollover?.GetForm(name), down: _down?.GetForm(name));
}
