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
/// appearance state of the widget that is on, or <see langword="null"/> when absent.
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

            return new PdfFieldBox(square, roundStyle, widget.AppearanceCharacteristics, widget.GetContentPadding());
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
        bool isOn = widget.AppearanceState != OffState;

        // The stream of the off state is optional (12.7.5.2.3).
        if (!isOn && !NeedsAppearance && widget.Appearance?.StateNames.Count > 0)
        {
            return;
        }

        PdfToggleButtonRenderer.Render(
            processor,
            page,
            CreateBox(widget),
            DefaultAppearance,
            GetMark(widget),
            isOn,
            renderer,
            renderingParameters,
            observer);
    }

    /// <inheritdoc />
    internal override PdfString? GetAppearanceState(PdfWidgetAnnotation widget)
    {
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
