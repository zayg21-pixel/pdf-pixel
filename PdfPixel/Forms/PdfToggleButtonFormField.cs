using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Forms.Rendering;
using PdfPixel.Objects;
using PdfPixel.Rendering;
using System;
using System.Collections.Generic;

namespace PdfPixel.Forms;

/// <summary>
/// A field whose widgets are turned on and off: a check box or a group of radio buttons. Its value is the appearance
/// state of the widget that is on, or <see langword="null"/> when absent.
/// </summary>
public abstract class PdfToggleButtonFormField : PdfValueFormField<PdfAppearanceState?>
{
    private protected PdfToggleButtonFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes, ReadState)
    {
        ExportValues = attributes.ExportValues?.GetStrings();
    }

    /// <summary>
    /// Gets the export value of each widget in order (/Opt), or <see langword="null"/> when the appearance states are
    /// exported.
    /// </summary>
    public IReadOnlyList<PdfString>? ExportValues { get; }

    /// <summary>
    /// Mark of a widget whose caption names none.
    /// </summary>
    private protected abstract PdfToggleButtonMark DefaultMark { get; }

    /// <summary>
    /// State of a widget that names neither its state nor its on state.
    /// </summary>
    private protected abstract PdfAppearanceState UnnamedState { get; }

    /// <summary>
    /// Returns the mark <paramref name="widget"/> shows when it is on, the default one of the field when its caption
    /// (/CA) names none.
    /// </summary>
    /// <param name="widget">A widget of this field.</param>
    public PdfToggleButtonMark GetMark(PdfWidgetAnnotation widget)
    {
        if (widget == null)
        {
            throw new ArgumentNullException(nameof(widget));
        }

        // The caption is a character of ZapfDingbats.
        return widget.AppearanceCharacteristics?.Caption?.DecodePdfString() switch
        {
            "4" => PdfToggleButtonMark.CheckMark,
            "8" => PdfToggleButtonMark.CrossMark,
            "l" => PdfToggleButtonMark.CircleMark,
            "u" => PdfToggleButtonMark.DiamondMark,
            "n" => PdfToggleButtonMark.SquareMark,
            "H" => PdfToggleButtonMark.StarMark,
            _ => DefaultMark
        };
    }

    /// <summary>
    /// Whether the box around <paramref name="mark"/> is round.
    /// </summary>
    private protected abstract bool IsRoundBox(PdfToggleButtonMark mark);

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
        PdfAppearanceState state = GetWidgetState(widget);

        // The stream of the off state is optional (12.7.5.2.3).
        if (state.IsOff && widget.Appearance?.AppearanceStates.Count > 0)
        {
            return;
        }

        PdfToggleButtonMark mark = GetMark(widget);

        PdfToggleButtonRenderer.Render(
            processor,
            page,
            widget,
            DefaultAppearance,
            mark,
            isRound: IsRoundBox(mark),
            isOn: !state.IsOff,
            renderer,
            renderingParameters,
            observer);
    }

    private PdfAppearanceState GetWidgetState(PdfWidgetAnnotation widget)
    {
        if (widget.AppearanceState != null)
        {
            return widget.AppearanceState.Value;
        }

        PdfAppearanceState? onState = widget.Appearance?.FindOnState();
        if (onState == null)
        {
            return UnnamedState;
        }

        if (Value != null && Value.Value == onState.Value)
        {
            return onState.Value;
        }

        return PdfAppearanceState.Off;
    }

    private static PdfAppearanceState? ReadState(PdfObject? valueObject) => PdfAppearanceState.FromName(valueObject?.Value.AsName());
}
