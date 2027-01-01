using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.Forms;

/// <summary>
/// A field whose widgets are turned on and off: a check box or a group of radio buttons. Its value is the name of the
/// appearance state of the widget that is on, or <see langword="null"/> when absent or the file has no name for it.
/// </summary>
public abstract class PdfToggleButtonFormField : PdfValueFormField<PdfString?>
{
    private protected PdfToggleButtonFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes, attributes.Value?.Value.AsName(), attributes.DefaultValue?.Value.AsName())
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
    /// Name of the state of a widget that is off.
    /// </summary>
    private protected static PdfString OffState { get; } = (PdfString)"Off"u8;

    /// <summary>
    /// State of a widget that has neither an appearance state nor named appearances.
    /// </summary>
    private protected abstract PdfString UnnamedState { get; }

    /// <summary>
    /// Widget that was turned on last, or <see langword="null"/> when none was since the file or the last one is off.
    /// </summary>
    private protected PdfWidgetAnnotation? TurnedOnWidget { get; private set; }

    /// <inheritdoc />
    internal override bool HasPressedEffect => true;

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

        // The caption is a text string, it may be stored as Unicode.
        string caption = widget.AppearanceCharacteristics?.Captions.Normal?.DecodePdfString() ?? string.Empty;
        PdfToggleButtonMark mark = PdfString.FromString(caption).AsEnum<PdfToggleButtonMark>();

        return (mark == PdfToggleButtonMark.Unknown) ? DefaultMark : mark;
    }

    /// <summary>
    /// Returns whether <paramref name="widget"/> is on.
    /// </summary>
    /// <param name="widget">A widget of this field.</param>
    public bool IsOn(PdfWidgetAnnotation widget)
    {
        if (widget == null)
        {
            throw new ArgumentNullException(nameof(widget));
        }

        return widget.AppearanceState != OffState;
    }

    /// <summary>
    /// Changes <paramref name="widget"/> as a click on it does: turns it on, or off when it is on and the field lets the
    /// user turn it off.
    /// </summary>
    /// <param name="widget">A widget of this field.</param>
    public virtual void Toggle(PdfWidgetAnnotation widget) => SetOn(widget, !IsOn(widget));

    /// <summary>
    /// Turns <paramref name="widget"/> on or off. Turning one on turns off the widgets of the field with another state.
    /// </summary>
    /// <param name="widget">A widget of this field.</param>
    /// <param name="isOn">Whether the widget is on.</param>
    public void SetOn(PdfWidgetAnnotation widget, bool isOn)
    {
        if (widget == null)
        {
            throw new ArgumentNullException(nameof(widget));
        }

        if (widget.Field != this)
        {
            throw new ArgumentException("The widget belongs to another field.", nameof(widget));
        }

        if (isOn)
        {
            EditValue(GetOnState(widget));
            TurnedOnWidget = widget;
        }
        else if (IsOn(widget))
        {
            EditValue(OffState);
            TurnedOnWidget = null;
        }
    }

    /// <inheritdoc />
    public override void DiscardEdit()
    {
        base.DiscardEdit();
        TurnedOnWidget = null;
    }

    /// <inheritdoc />
    public override void ResetToDefault()
    {
        IReadOnlyList<PdfWidgetAnnotation> widgets = GetWidgets();

        if (widgets.All(widget => IsOn(widget) == IsOnByDefault(widget)))
        {
            return;
        }

        PdfWidgetAnnotation? defaultWidget = widgets.FirstOrDefault(IsOnByDefault);

        if (defaultWidget != null)
        {
            SetOn(defaultWidget, isOn: true);
        }
        else
        {
            EditValue(OffState);
            TurnedOnWidget = null;
        }
    }

    /// <summary>
    /// Returns whether <paramref name="widget"/> is on in the edited field: it was turned on itself, or with another
    /// widget that has the same state.
    /// </summary>
    private protected virtual bool IsTurnedOn(PdfWidgetAnnotation widget)
    {
        if (TurnedOnWidget == null)
        {
            return false;
        }

        return widget == TurnedOnWidget || (Value != null && Value == GetOnState(widget));
    }

    private bool IsOnByDefault(PdfWidgetAnnotation widget) => DefaultValue != null && DefaultValue == GetOnState(widget);

    /// <summary>
    /// Returns the name of the state in which <paramref name="widget"/> is on, or <see langword="null"/> when the file
    /// has none.
    /// </summary>
    private protected virtual PdfString? GetOnState(PdfWidgetAnnotation widget)
    {
        if (widget.Appearance != null)
        {
            foreach (PdfString stateName in widget.Appearance.StateNames)
            {
                if (stateName != OffState)
                {
                    return stateName;
                }
            }
        }

        return (widget.OriginalAppearanceState == OffState) ? null : widget.OriginalAppearanceState;
    }

    /// <summary>
    /// Whether the box around <paramref name="mark"/> is round.
    /// </summary>
    private protected abstract bool IsRoundBox(PdfToggleButtonMark mark);

    /// <inheritdoc />
    internal override PdfFieldBox CreateBox(PdfWidgetAnnotation widget)
    {
        if (IsRoundBox(GetMark(widget)) && widget.BorderStyle?.StyleType != PdfAnnotationBorderStyleType.Underline)
        {
            PdfRectangle square = CreateCenteredSquare(widget.UprightRectangle);
            PdfAnnotationBorderStyle roundStyle = PdfAppearanceRenderer.CreateBorderStyle(widget.BorderStyle, square.Width / 2f);

            return new PdfFieldBox(square, roundStyle, widget.AppearanceCharacteristics, widget.GetContentPadding(), widget.HighlightMode);
        }

        return base.CreateBox(widget);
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
        bool isOn = IsOn(widget);

        // The stream of the off state is optional (12.7.5.2.3).
        if (!isOn && !NeedsAppearance && widget.Appearance?.StateNames.Count > 0)
        {
            return;
        }

        PdfToggleButtonRenderer.Render(processor, page, widget, this, visualState, isOn, renderer, renderingParameters, observer);
    }

    /// <summary>
    /// Returns the name of the appearance state <paramref name="widget"/> is in by the value of the field, or
    /// <see langword="null"/> when it is on and the file has no name for it.
    /// </summary>
    internal override PdfString? GetAppearanceState(PdfWidgetAnnotation widget)
    {
        if (IsEdited)
        {
            return (IsTurnedOn(widget)) ? GetOnState(widget) : OffState;
        }

        if (widget.Appearance == null || widget.Appearance.StateNames.Count == 0)
        {
            return UnnamedState;
        }

        if (Value != null && widget.Appearance.StateNames.Contains(Value.Value))
        {
            return Value.Value;
        }

        return OffState;
    }

    private static PdfRectangle CreateCenteredSquare(in PdfRectangle rectangle)
    {
        float size = Math.Min(rectangle.Width, rectangle.Height);
        float left = rectangle.Left + ((rectangle.Width - size) / 2f);
        float top = rectangle.Top + ((rectangle.Height - size) / 2f);

        return new PdfRectangle(left, top, left + size, top + size);
    }
}
