using PdfPixel.Forms;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Resources;
using System.Collections.Generic;

namespace PdfPixel.Annotations;

/// <summary>
/// Parsed annotation appearance dictionary (AP), holding the appearance stream of each visual state.
/// </summary>
public sealed class PdfAnnotationAppearance
{
    private PdfAnnotationAppearance(PdfForm? normal, PdfForm? rollover, PdfForm? down, IReadOnlyList<PdfAppearanceState> appearanceStates)
    {
        Normal = normal;
        Rollover = rollover;
        Down = down;
        AppearanceStates = appearanceStates;

        var supportedStates = PdfAnnotationVisualStateKind.None;

        if (normal != null)
        {
            supportedStates |= PdfAnnotationVisualStateKind.Normal;
        }

        if (rollover != null)
        {
            supportedStates |= PdfAnnotationVisualStateKind.Rollover;
        }

        if (down != null)
        {
            supportedStates |= PdfAnnotationVisualStateKind.Down;
        }

        SupportedStates = supportedStates;
    }

    /// <summary>
    /// Gets the appearance stream of the normal state (N).
    /// </summary>
    public PdfForm? Normal { get; }

    /// <summary>
    /// Gets the appearance stream of the rollover state (R).
    /// </summary>
    public PdfForm? Rollover { get; }

    /// <summary>
    /// Gets the appearance stream of the down state (D).
    /// </summary>
    public PdfForm? Down { get; }

    /// <summary>
    /// Gets the visual states this appearance carries a stream for.
    /// </summary>
    public PdfAnnotationVisualStateKind SupportedStates { get; }

    /// <summary>
    /// Gets the appearance states the normal state (N) has a stream for, empty when it has one stream for all of them.
    /// </summary>
    public IReadOnlyList<PdfAppearanceState> AppearanceStates { get; }

    /// <summary>
    /// Creates the parsed appearance of an annotation.
    /// </summary>
    /// <param name="appearanceDictionary">The appearance dictionary (AP), or null when the annotation carries none.</param>
    /// <param name="appearanceState">The appearance state (AS) that selects the stream inside a state sub-dictionary.</param>
    /// <returns>The parsed appearance, or null when it has no appearance stream.</returns>
    internal static PdfAnnotationAppearance? FromDictionary(PdfDictionary? appearanceDictionary, PdfAppearanceState? appearanceState)
    {
        if (appearanceDictionary == null)
        {
            return null;
        }

        PdfForm? normal = ResolveState(appearanceDictionary, PdfTokens.NKey, appearanceState);
        PdfForm? rollover = ResolveState(appearanceDictionary, PdfTokens.RolloverKey, appearanceState);
        PdfForm? down = ResolveState(appearanceDictionary, PdfTokens.DownKey, appearanceState);

        List<PdfAppearanceState> appearanceStates = ReadAppearanceStates(appearanceDictionary);

        if (normal == null && rollover == null && down == null && appearanceStates.Count == 0)
        {
            return null;
        }

        return new PdfAnnotationAppearance(normal, rollover, down, appearanceStates);
    }

    /// <summary>
    /// Returns the first of <see cref="AppearanceStates"/> other than <see cref="PdfAppearanceState.Off"/>, or
    /// <see langword="null"/> when there is none.
    /// </summary>
    public PdfAppearanceState? FindOnState()
    {
        foreach (PdfAppearanceState state in AppearanceStates)
        {
            if (!state.IsOff)
            {
                return state;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the appearance stream to render for the requested visual state, after falling back to
    /// the states this appearance does carry, or null when it carries none of them.
    /// </summary>
    /// <param name="visualStateKind">The requested visual state.</param>
    /// <returns>The appearance stream form, or null.</returns>
    public PdfForm? GetStream(PdfAnnotationVisualStateKind visualStateKind)
    {
        return visualStateKind switch
        {
            PdfAnnotationVisualStateKind.Down => Down ?? Rollover ?? Normal,
            PdfAnnotationVisualStateKind.Rollover => Rollover ?? Normal,
            _ => Normal
        };
    }

    private static List<PdfAppearanceState> ReadAppearanceStates(PdfDictionary appearanceDictionary)
    {
        List<PdfAppearanceState> states = [];

        if (PdfXObject.GetXObject(appearanceDictionary, PdfTokens.NKey) != null)
        {
            return states;
        }

        PdfDictionary? stateDictionary = appearanceDictionary.GetDictionary(PdfTokens.NKey);
        if (stateDictionary == null)
        {
            return states;
        }

        foreach (PdfString name in stateDictionary.Keys)
        {
            if (PdfXObject.GetXObject(stateDictionary, name) is PdfForm)
            {
                states.Add(new PdfAppearanceState(name));
            }
        }

        return states;
    }

    /// <summary>
    /// Resolves a single appearance state entry to its stream, selecting through
    /// <paramref name="appearanceState"/> when the entry holds a sub-dictionary of streams.
    /// </summary>
    private static PdfForm? ResolveState(PdfDictionary appearanceDictionary, in PdfString stateKey, PdfAppearanceState? appearanceState)
    {
        PdfXObject? stateXObject = PdfXObject.GetXObject(appearanceDictionary, stateKey);

        if (stateXObject != null)
        {
            return stateXObject as PdfForm;
        }

        if (appearanceState == null)
        {
            return null;
        }

        PdfDictionary? stateDictionary = appearanceDictionary.GetDictionary(stateKey);

        if (stateDictionary == null)
        {
            return null;
        }

        return PdfXObject.GetXObject(stateDictionary, appearanceState.Value.Name) as PdfForm;
    }
}
