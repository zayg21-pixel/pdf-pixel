using PdfPixel.Actions;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Rendering;

namespace PdfPixel.Annotations;

/// <summary>
/// Represents a PDF widget annotation (form field visual representation).
/// </summary>
public class PdfWidgetAnnotation : PdfAnnotation, IPdfActivationActionHost
{
    private const float PushDistance = 1f;

    /// <summary>
    /// Initializes a new instance of the <see cref="PdfWidgetAnnotation"/> class.
    /// </summary>
    /// <param name="annotationObject">The PDF object representing this widget annotation.</param>
    internal PdfWidgetAnnotation(PdfObject annotationObject)
        : base(annotationObject, PdfAnnotationSubType.Widget)
    {
        PdfDictionary dictionary = annotationObject.Dictionary;

        AppearanceCharacteristics = PdfAppearanceCharacteristics.FromDictionary(dictionary.GetDictionary(PdfTokens.AppearanceCharacteristicsKey));
        Action = PdfAction.GetAction(dictionary, PdfTokens.AKey);
        Field = PdfFormField.GetWidgetField(dictionary, annotationObject.Reference);

        PdfString? highlightMode = dictionary.GetName(PdfTokens.HighlightModeKey);

        if (highlightMode != null)
        {
            HighlightMode = highlightMode.Value.AsEnum<PdfWidgetHighlightMode>();
        }
        else
        {
            HighlightMode = Field?.DefaultHighlightMode ?? PdfWidgetHighlightMode.None;
        }
    }

    /// <summary>
    /// Gets the field the widget shows, or <see langword="null"/> when it belongs to none.
    /// </summary>
    public PdfTerminalFormField? Field { get; }

    /// <summary>
    /// Gets the name of the appearance state (/AS), the one the value of the field selects when it is absent.
    /// </summary>
    public override PdfString? AppearanceState => base.AppearanceState ?? Field?.GetAppearanceState(this);

    /// <summary>
    /// Gets the highlighting mode (/H). When it is absent, <see cref="PdfWidgetHighlightMode.Invert"/> for a push button and
    /// <see cref="PdfWidgetHighlightMode.None"/> for every other field.
    /// </summary>
    public PdfWidgetHighlightMode HighlightMode { get; }

    /// <summary>
    /// Gets the bounds of everything the widget draws: the rectangle, and where it moves to while pushed.
    /// </summary>
    public override PdfRectangle ContentBounds
    {
        get
        {
            if (HighlightMode != PdfWidgetHighlightMode.Push && HighlightMode != PdfWidgetHighlightMode.Toggle)
            {
                return Rectangle;
            }

            return new PdfRectangle(Rectangle.Left, Rectangle.Top - PushDistance, Rectangle.Right + PushDistance, Rectangle.Bottom);
        }
    }

    /// <summary>
    /// Gets the rectangle the fallback is drawn in before it is turned into <see cref="PdfAnnotation.Rectangle"/> by
    /// <see cref="PdfAppearanceCharacteristics.Rotation"/>.
    /// </summary>
    internal PdfRectangle UprightRectangle => CreateRotationMatrix().MapRect(Rectangle);

    /// <inheritdoc />
    public override PdfAnnotationVisualStateKind SupportedStates
    {
        get
        {
            PdfAnnotationVisualStateKind states = GetAppearanceStates();

            if (GetPressedEffect() != PdfWidgetHighlightMode.None)
            {
                states |= PdfAnnotationVisualStateKind.Down;
            }

            return states;
        }
    }

    /// <summary>
    /// Gets the appearance characteristics, or <see langword="null"/> when absent.
    /// </summary>
    public PdfAppearanceCharacteristics? AppearanceCharacteristics { get; }

    /// <inheritdoc />
    public PdfAction? Action { get; }

    /// <summary>
    /// Draws the widget, with the effect of <see cref="HighlightMode"/> while it is pressed and has no appearance of its
    /// own for it.
    /// </summary>
    private protected override void DrawContent(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        var appearanceKind = PdfAnnotationVisualStateKind.Normal;
        var effect = PdfWidgetHighlightMode.None;

        if ((GetAppearanceStates() & visualStateKind) != 0)
        {
            appearanceKind = visualStateKind;
        }
        else if (visualStateKind == PdfAnnotationVisualStateKind.Down)
        {
            effect = GetPressedEffect();
        }

        switch (effect)
        {
            case PdfWidgetHighlightMode.None:
            {
                DrawAppearance(processor, page, appearanceKind, renderer, renderingParameters, observer);
                break;
            }
            case PdfWidgetHighlightMode.Invert:
            {
                PdfPath area = PdfAnnotationGeometry.CreateRectanglePath(Rectangle, borderStyle: null);

                DrawAppearance(processor, page, appearanceKind, renderer, renderingParameters, observer);
                SetAppearanceMask(processor, page, appearanceKind, renderer, renderingParameters, observer);
                processor.Process(new DrawPathCommand(area, PdfAnnotationPaintFactory.CreateInvertFillPaint()));
                processor.Process(ClearSoftMaskCommand.Instance);
                break;
            }
            case PdfWidgetHighlightMode.Outline:
            {
                PdfFieldBox box = Field?.CreateBox(this) ?? new PdfFieldBox(this);

                DrawAppearance(processor, page, appearanceKind, renderer, renderingParameters, observer);
                SetAppearanceMask(processor, page, appearanceKind, renderer, renderingParameters, observer);

                processor.Process(SaveStateCommand.Instance);
                processor.Process(new ConcatMatrixCommand(CreateRotationMatrix()));
                box.InvertBorder(processor);
                processor.Process(RestoreStateCommand.Instance);

                processor.Process(ClearSoftMaskCommand.Instance);
                break;
            }
            case PdfWidgetHighlightMode.Push:
            case PdfWidgetHighlightMode.Toggle:
            {
                processor.Process(SaveStateCommand.Instance);
                processor.Process(new ConcatMatrixCommand(PdfMatrix.CreateTranslation(PushDistance, -PushDistance)));
                DrawAppearance(processor, page, appearanceKind, renderer, renderingParameters, observer);
                processor.Process(RestoreStateCommand.Instance);
                break;
            }
        }
    }

    /// <inheritdoc />
    internal override void RenderFallback(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        processor.Process(SaveStateCommand.Instance);
        processor.Process(new ConcatMatrixCommand(CreateRotationMatrix()));

        if (Field != null)
        {
            Field.RenderFallback(processor, page, this, visualStateKind, renderer, renderingParameters, observer);
        }
        else
        {
            new PdfFieldBox(this).Draw(processor);
        }

        processor.Process(RestoreStateCommand.Instance);
    }

    /// <summary>
    /// Draws the appearance stream, or the fallback when there is none to draw or the field needs its appearances
    /// constructed.
    /// </summary>
    private void DrawAppearance(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        if (NeedsFallback())
        {
            DrawFallbackContent(processor, page, visualStateKind, renderer, renderingParameters, observer);
        }
        else
        {
            base.DrawContent(processor, page, visualStateKind, renderer, renderingParameters, observer);
        }
    }

    /// <summary>
    /// Limits what is drawn next to the area the appearance covers, until the soft mask is cleared.
    /// </summary>
    private void SetAppearanceMask(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfCommandRecorder mask = new();
        DrawAppearance(mask, page, visualStateKind, renderer, renderingParameters, observer);
        PdfAnnotationGraphics.SetAlphaMask(processor, ContentBounds, mask);
    }

    /// <summary>
    /// Returns the visual states the widget has an appearance of its own for. Every highlighting mode but
    /// <see cref="PdfWidgetHighlightMode.Push"/> and <see cref="PdfWidgetHighlightMode.Toggle"/> overrides the down one.
    /// </summary>
    private PdfAnnotationVisualStateKind GetAppearanceStates()
    {
        PdfAnnotationVisualStateKind states = base.SupportedStates;

        if (NeedsFallback())
        {
            states = (Field?.GetFallbackStates(this) ?? PdfAnnotationVisualStateKind.Normal) | PdfAnnotationVisualStateKind.Normal;
        }

        if (HighlightMode != PdfWidgetHighlightMode.Push && HighlightMode != PdfWidgetHighlightMode.Toggle)
        {
            states &= ~PdfAnnotationVisualStateKind.Down;
        }

        return states;
    }

    /// <summary>
    /// Returns the distance between the rectangle and the content of the field. A beveled or inset border takes twice its
    /// width, the second time for the band <see cref="PdfAppearanceRenderer.DrawBevel"/> draws inside its line.
    /// </summary>
    internal float GetContentPadding()
    {
        switch (BorderStyle?.StyleType)
        {
            case PdfAnnotationBorderStyleType.Beveled:
            case PdfAnnotationBorderStyleType.Inset:
                return StrokeStyle.LineWidth * 2f;

            default:
                return StrokeStyle.LineWidth;
        }
    }

    /// <summary>
    /// Returns <see cref="HighlightMode"/>, or <see cref="PdfWidgetHighlightMode.None"/> when the field has no effect.
    /// </summary>
    private PdfWidgetHighlightMode GetPressedEffect()
    {
        if (Field == null || !Field.HasPressedEffect)
        {
            return PdfWidgetHighlightMode.None;
        }

        return HighlightMode;
    }

    /// <summary>
    /// Creates the matrix that turns the widget around the center of its rectangle.
    /// </summary>
    private PdfMatrix CreateRotationMatrix()
    {
        PdfMatrix toOrigin = PdfMatrix.CreateTranslation(-Rectangle.MidX, -Rectangle.MidY);
        PdfMatrix rotation = PdfMatrix.CreateRotationDegrees(AppearanceCharacteristics?.Rotation ?? 0);
        PdfMatrix toCenter = PdfMatrix.CreateTranslation(Rectangle.MidX, Rectangle.MidY);

        return toOrigin.PostConcat(rotation).PostConcat(toCenter);
    }

    private bool NeedsFallback()
    {
        return Appearance == null
            || !Appearance.HasForm(AppearanceState)
            || (Field?.NeedsAppearance ?? false);
    }
}
