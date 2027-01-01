using PdfPixel.Actions;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Color.Paint;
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

    // Distance the inverted area reaches past the rectangle, for the edge pixels the appearance covers in part.
    private const float InvertMargin = 1f;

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
        AdditionalActions = PdfAnnotationAdditionalActions.FromAnnotation(dictionary);
        Field = PdfFormField.GetWidgetField(dictionary, annotationObject.Reference);

        HighlightMode = dictionary.GetName(PdfTokens.HighlightModeKey)?.AsEnum<PdfWidgetHighlightMode>();
    }

    /// <summary>
    /// Gets the field the widget shows, or <see langword="null"/> when it belongs to none.
    /// </summary>
    public PdfTerminalFormField? Field { get; }

    /// <summary>
    /// Gets the name of the appearance state (/AS), the one the value of the field selects when it is absent or the field
    /// is edited.
    /// </summary>
    public override PdfString? AppearanceState
    {
        get
        {
            if (Field != null && (Field.IsEdited || OriginalAppearanceState == null))
            {
                return Field.GetAppearanceState(this);
            }

            return OriginalAppearanceState;
        }
    }

    /// <summary>
    /// Name of the appearance state in the file (/AS), or null when absent.
    /// </summary>
    internal PdfString? OriginalAppearanceState => base.AppearanceState;

    /// <summary>
    /// Gets the highlighting mode (/H), or <see langword="null"/> when it is absent.
    /// </summary>
    public PdfWidgetHighlightMode? HighlightMode { get; }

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
    /// Gets whether the widget is drawn from its appearance stream, not from the field.
    /// </summary>
    public bool UsesAppearanceStream => !NeedsFallback();

    /// <summary>
    /// Gets the matrix from the space the field is drawn in, where its content is upright, to PDF coordinates: a turn by
    /// <see cref="PdfAppearanceCharacteristics.Rotation"/> around the center of the widget.
    /// </summary>
    public PdfMatrix UprightMatrix
    {
        get
        {
            PdfMatrix toOrigin = PdfMatrix.CreateTranslation(-Rectangle.MidX, -Rectangle.MidY);
            PdfMatrix rotation = PdfMatrix.CreateRotationDegrees(AppearanceCharacteristics?.Rotation ?? 0);
            PdfMatrix toCenter = PdfMatrix.CreateTranslation(Rectangle.MidX, Rectangle.MidY);

            return toOrigin.PostConcat(rotation).PostConcat(toCenter);
        }
    }

    /// <summary>
    /// Gets the rectangle the fallback is drawn in before it is turned into <see cref="PdfAnnotation.Rectangle"/> by
    /// <see cref="PdfAppearanceCharacteristics.Rotation"/>.
    /// </summary>
    internal PdfRectangle UprightRectangle => UprightMatrix.MapRect(Rectangle);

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
    /// Gets the additional actions (/AA), or <see langword="null"/> when absent.
    /// </summary>
    public PdfAnnotationAdditionalActions? AdditionalActions { get; }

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
        bool hasAppearance = (GetAppearanceStates() & visualStateKind) != 0;
        bool showsEffect = !hasAppearance && visualStateKind == PdfAnnotationVisualStateKind.Down;

        if (hasAppearance)
        {
            appearanceKind = visualStateKind;
        }

        switch (showsEffect ? GetPressedEffect() : PdfWidgetHighlightMode.None)
        {
            case PdfWidgetHighlightMode.None:
            {
                DrawAppearance(processor, page, appearanceKind, renderer, renderingParameters, observer);
                break;
            }
            case null:
            {
                PdfPaint pressedPaint = PdfAnnotationPaintFactory.CreatePressedPaint(backgroundColor: null);

                DrawAppearance(processor, page, appearanceKind, renderer, renderingParameters, observer);
                DrawOverAppearance(processor, page, appearanceKind, pressedPaint, renderer, renderingParameters, observer);
                break;
            }
            case PdfWidgetHighlightMode.Invert:
            {
                // Inverted twice, the page is unchanged, and the appearance between is inverted with its smooth edges. Inverting
                // through its mask covers the edge pixels twice and leaves a gray line around it.
                PdfPath area = PdfAnnotationGeometry.CreateRectanglePath(Rectangle.Inflate(InvertMargin), borderStyle: null);
                DrawPathCommand invertCommand = new(area, PdfAnnotationPaintFactory.CreateInvertFillPaint());

                processor.Process(invertCommand);
                processor.Process(SaveStateCommand.Instance);
                DrawAppearance(processor, page, appearanceKind, renderer, renderingParameters, observer);
                processor.Process(RestoreStateCommand.Instance);
                processor.Process(invertCommand);
                break;
            }
            case PdfWidgetHighlightMode.Outline:
            {
                // The box draws its border in the inverted color itself.
                DrawAppearance(processor, page, visualStateKind, renderer, renderingParameters, observer);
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
        processor.Process(new ConcatMatrixCommand(UprightMatrix));

        if (Field != null)
        {
            Field.RenderFallback(processor, page, this, visualStateKind, renderer, renderingParameters, observer);
        }
        else
        {
            new PdfFieldBox(this).Draw(processor, PdfAnnotationVisualStateKind.Normal);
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
    /// Fills the area the appearance covers with <paramref name="paint"/>.
    /// </summary>
    private void DrawOverAppearance(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfPaint paint,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfPath area = PdfAnnotationGeometry.CreateRectanglePath(Rectangle, borderStyle: null);

        SetAppearanceMask(processor, page, visualStateKind, renderer, renderingParameters, observer);
        processor.Process(new DrawPathCommand(area, paint));
        processor.Process(ClearSoftMaskCommand.Instance);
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

            if (HasPressedBox())
            {
                states |= PdfAnnotationVisualStateKind.Down;
            }
        }

        if (!ShowsDownAppearance())
        {
            states &= ~PdfAnnotationVisualStateKind.Down;
        }

        return states;
    }

    /// <summary>
    /// Returns the visual state the caption and the icon of the fallback show in <paramref name="visualState"/>: the
    /// normal one while pressed when the highlighting mode overrides the down appearance.
    /// </summary>
    /// <param name="visualState">The visual state the fallback is drawn in.</param>
    internal PdfAnnotationVisualStateKind GetContentState(PdfAnnotationVisualStateKind visualState)
    {
        if (visualState == PdfAnnotationVisualStateKind.Down && !ShowsDownAppearance())
        {
            return PdfAnnotationVisualStateKind.Normal;
        }

        return visualState;
    }

    private bool ShowsDownAppearance()
    {
        return HighlightMode == PdfWidgetHighlightMode.Push
            || HighlightMode == PdfWidgetHighlightMode.Toggle
            || HasPressedBox();
    }

    /// <summary>
    /// Returns whether the box of the field looks pressed while it is, instead of an effect /H asks for.
    /// </summary>
    private bool HasPressedBox() => HighlightMode == null && Field != null && Field.HasPressedEffect;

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
    /// Returns <see cref="HighlightMode"/>, <see langword="null"/> when the widget is tinted instead, or
    /// <see cref="PdfWidgetHighlightMode.None"/> when the field has no effect.
    /// </summary>
    private PdfWidgetHighlightMode? GetPressedEffect()
    {
        if (Field == null || !Field.HasPressedEffect)
        {
            return PdfWidgetHighlightMode.None;
        }

        // The border of an appearance stream is not known, so it is tinted.
        if (HighlightMode == PdfWidgetHighlightMode.Outline && !NeedsFallback())
        {
            return null;
        }

        // Deviation from the specification: an absent mode means invert there (Table 191), which looks broken on most fields.
        return HighlightMode;
    }

    private bool NeedsFallback()
    {
        return Appearance == null
            || !Appearance.HasForm(AppearanceState)
            || (Field?.NeedsAppearance ?? false);
    }
}
