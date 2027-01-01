using PdfPixel.Actions;
using PdfPixel.Annotations;
using PdfPixel.Annotations.Icons;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.PdfPanel.Input;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Annotations;

internal static class PdfAnnotationExtensions
{
    private const float BubbleSize = 16f;

    private static readonly PdfPaint BubbleBorderPaint = new PdfPaint(PdfPaintStyle.Fill)
        .WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, new PdfColor([180f / 255f, 140f / 255f, 60f / 255f]));

    private static readonly PdfPaint BubbleBackgroundPaint = new PdfPaint(PdfPaintStyle.Fill)
        .WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, new PdfColor([1f, 1f, 235f / 255f]));

    /// <summary>
    /// Gets whether the panel shows a bubble for the annotation: a markup annotation with content to show in a popup,
    /// unless it shows its content itself or is itself an icon.
    /// </summary>
    public static bool ShouldDisplayBubble(this PdfAnnotation annotation)
    {
        return annotation switch
        {
            PdfTextAnnotation or PdfFreeTextAnnotation or PdfFileAttachmentAnnotation or PdfStampAnnotation or PdfCaretAnnotation or PdfRedactAnnotation => false,
            PdfLineAnnotation line => !line.HasCaption && line.Contents != null,
            PdfMarkupAnnotation markup => markup.Contents != null,
            _ => false
        };
    }

    /// <summary>
    /// Gets whether the annotation is a markup annotation with contents, which the panel shows in a popup.
    /// </summary>
    public static bool HasPopupContent(this PdfAnnotation annotation) => annotation is PdfMarkupAnnotation && annotation.Contents != null;

    /// <summary>
    /// Gets the rectangle of a bubble placed at <paramref name="anchor"/>, in the space of its bubble matrix.
    /// </summary>
    public static PdfRectangle GetBubbleRectangle(in PdfPoint anchor) => new(anchor.X - BubbleSize, anchor.Y, anchor.X, anchor.Y + BubbleSize);

    /// <summary>
    /// Records the bubble placed at <paramref name="anchor"/> in <paramref name="visualState"/>.
    /// </summary>
    public static void RenderBubble(IPdfCommandProcessor processor, in PdfPoint anchor, PdfAnnotationVisualStateKind visualState)
    {
        PdfAnnotationIconDefinition? bubbleIcon = PdfAnnotationGraphics.GetAnnotationBubbleIcon().GetValue(visualState);

        if (bubbleIcon != null)
        {
            PdfAnnotationGraphics.RenderIcon(processor, bubbleIcon, GetBubbleRectangle(anchor), BubbleBorderPaint, BubbleBackgroundPaint);
        }
    }

    /// <summary>
    /// Gets whether the panel lets the user interact with the annotation.
    /// </summary>
    public static bool IsInteractive(this PdfAnnotation annotation)
    {
        return !IsHiddenFromView(annotation)
            && !IsReadOnly(annotation)
            && (RespondsToPointer(annotation)
                || HasFieldTooltip(annotation)
                || (annotation.Flags & PdfAnnotationFlags.ToggleNoView) != 0);
    }

    /// <summary>
    /// Gets whether the panel displays the annotation, given whether it is the active annotation.
    /// </summary>
    public static bool IsVisible(this PdfAnnotation annotation, bool isActive)
    {
        bool isNoView = (annotation.Flags & PdfAnnotationFlags.NoView) != 0;

        if (isActive && (annotation.Flags & PdfAnnotationFlags.ToggleNoView) != 0)
        {
            isNoView = !isNoView;
        }

        return !IsHiddenFromView(annotation) && !isNoView;
    }

    /// <summary>
    /// Gets whether the panel may draw the annotation differently from one moment to the next: it is the widget of a
    /// field the user can change, it has a rollover or down appearance, or the pointer toggles its visibility.
    /// </summary>
    public static bool IsDynamic(this PdfAnnotation annotation)
    {
        return annotation.IsEditableWidget()
            || (annotation.SupportedStates & (PdfAnnotationVisualStateKind.Rollover | PdfAnnotationVisualStateKind.Down)) != 0
            || (annotation.Flags & PdfAnnotationFlags.ToggleNoView) != 0;
    }

    /// <summary>
    /// Gets whether the annotation is the widget of a form field that is not read-only.
    /// </summary>
    public static bool IsEditableWidget(this PdfAnnotation annotation) => annotation is PdfWidgetAnnotation { Field: not null } && !IsReadOnly(annotation);

    /// <summary>
    /// Returns the states the static annotations of <paramref name="pageAnnotations"/>, the annotations of one page, are
    /// drawn in at the given scale, the scale of a zoom of 100% and the page rotation in degrees, with every dynamic
    /// annotation hidden.
    /// </summary>
    public static PdfAnnotationStates CreateStaticStates(this IReadOnlyList<PdfPanelAnnotation> pageAnnotations, float scale, float referenceScale, int rotation)
    {
        return CreateStates(
            pageAnnotations,
            drawsDynamic: false,
            activeAnnotation: null,
            isOverActiveContent: false,
            PdfPanelPointerState.None,
            scale,
            referenceScale,
            rotation);
    }

    /// <summary>
    /// Returns the states the dynamic annotations of <paramref name="pageAnnotations"/>, the annotations of one page,
    /// are drawn in at the given scale, the scale of a zoom of 100% and the page rotation in degrees, with
    /// <paramref name="activeAnnotation"/> in <paramref name="activeState"/> and every static annotation hidden.
    /// </summary>
    public static PdfAnnotationStates CreateDynamicStates(
        this IReadOnlyList<PdfPanelAnnotation> pageAnnotations,
        PdfPageAnnotation? activeAnnotation,
        bool isOverActiveContent,
        PdfPanelPointerState activeState,
        float scale,
        float referenceScale,
        int rotation)
    {
        return CreateStates(
            pageAnnotations,
            drawsDynamic: true,
            activeAnnotation,
            isOverActiveContent,
            activeState,
            scale,
            referenceScale,
            rotation);
    }

    /// <summary>
    /// Returns whether <paramref name="pageAnnotations"/> has a dynamic annotation.
    /// </summary>
    public static bool HasDynamicAnnotation(this IReadOnlyList<PdfPanelAnnotation> pageAnnotations)
    {
        foreach (PdfPanelAnnotation panelAnnotation in pageAnnotations)
        {
            if (panelAnnotation.PageAnnotation.Content.IsDynamic())
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets the state the panel draws the annotation in at the given scale, the scale of a zoom of 100% and the page
    /// rotation in degrees, given whether it is the active annotation, whether the pointer is over its content rather
    /// than its bubble, and the pointer state over it; an annotation drawn the same in every pointer state stays normal.
    /// </summary>
    public static PdfAnnotationState GetState(
        this PdfPanelAnnotation panelAnnotation,
        bool isActive,
        bool isOverContent,
        PdfPanelPointerState pointerState,
        float scale,
        float referenceScale,
        int rotation)
    {
        PdfAnnotation annotation = panelAnnotation.PageAnnotation.Content;
        var visualState = PdfAnnotationVisualStateKind.Normal;

        if (isActive && (annotation.SupportedStates & (PdfAnnotationVisualStateKind.Rollover | PdfAnnotationVisualStateKind.Down)) != 0)
        {
            visualState = GetVisualState(pointerState);
        }

        return new PdfAnnotationState(
            visualState,
            annotation.GetDisplayMatrix(scale, referenceScale, rotation),
            isHidden: !annotation.IsVisible(isActive && isOverContent),
            panelAnnotation.Version);
    }

    /// <summary>
    /// Returns the states the annotations of <paramref name="pageAnnotations"/> are drawn in, the dynamic ones when
    /// <paramref name="drawsDynamic"/> is set and otherwise the static ones, hiding the others.
    /// </summary>
    private static PdfAnnotationStates CreateStates(
        IReadOnlyList<PdfPanelAnnotation> pageAnnotations,
        bool drawsDynamic,
        PdfPageAnnotation? activeAnnotation,
        bool isOverActiveContent,
        PdfPanelPointerState activeState,
        float scale,
        float referenceScale,
        int rotation)
    {
        Dictionary<PdfAnnotation, PdfAnnotationState> states = [];

        foreach (PdfPanelAnnotation panelAnnotation in pageAnnotations)
        {
            PdfAnnotation annotation = panelAnnotation.PageAnnotation.Content;
            PdfAnnotationState state;

            if (annotation.IsDynamic() == drawsDynamic)
            {
                bool isActive = panelAnnotation.PageAnnotation == activeAnnotation;
                state = panelAnnotation.GetState(isActive, isActive && isOverActiveContent, activeState, scale, referenceScale, rotation);
            }
            else
            {
                // Without the version: a new one changes nothing where the annotation is hidden.
                state = new PdfAnnotationState(PdfAnnotationVisualStateKind.Normal, annotation.GetDisplayMatrix(scale, referenceScale, rotation), isHidden: true, version: 0);
            }

            if (state != PdfAnnotationState.Default)
            {
                states[annotation] = state;
            }
        }

        return new PdfAnnotationStates(states);
    }

    /// <summary>
    /// Returns the areas in page space of the annotations of <paramref name="page"/> whose state in
    /// <paramref name="states"/> differs from the one in <paramref name="previousStates"/>, under the previous and the
    /// new matrix; empty when none changed.
    /// </summary>
    public static PdfRectangle[] GetChangedAnnotationRegions(this PdfPanelPage page, PdfAnnotationStates previousStates, PdfAnnotationStates states)
    {
        IReadOnlyList<PdfPanelAnnotation>? pageAnnotations = page.CacheEntry.Annotations;

        if (ReferenceEquals(previousStates, states) || pageAnnotations == null)
        {
            return Array.Empty<PdfRectangle>();
        }

        List<PdfRectangle> regions = [];

        foreach (PdfPanelAnnotation panelAnnotation in pageAnnotations)
        {
            PdfAnnotation annotation = panelAnnotation.PageAnnotation.Content;
            PdfAnnotationState previousState = previousStates.GetState(annotation);
            PdfAnnotationState state = states.GetState(annotation);

            if (!state.Equals(previousState))
            {
                regions.Add(previousState.Matrix.PostConcat(page.PdfToPageMatrix).MapRect(annotation.ContentBounds));
                regions.Add(state.Matrix.PostConcat(page.PdfToPageMatrix).MapRect(annotation.ContentBounds));
            }
        }

        return regions.ToArray();
    }

    /// <summary>
    /// Gets the visual state the active annotation is drawn in under <paramref name="pointerState"/>.
    /// </summary>
    public static PdfAnnotationVisualStateKind GetVisualState(PdfPanelPointerState pointerState)
    {
        return pointerState switch
        {
            PdfPanelPointerState.Pressed => PdfAnnotationVisualStateKind.Down,
            PdfPanelPointerState.Hovered => PdfAnnotationVisualStateKind.Rollover,
            _ => PdfAnnotationVisualStateKind.Normal
        };
    }

    /// <summary>
    /// Gets whether the annotation keeps its size on screen at every zoom factor.
    /// </summary>
    public static bool IsNoZoom(this PdfAnnotation annotation)
    {
        return (annotation.Flags & PdfAnnotationFlags.NoZoom) != 0
            || annotation is PdfTextAnnotation;
    }

    /// <summary>
    /// Gets whether the annotation stays upright at every page rotation.
    /// </summary>
    public static bool IsNoRotate(this PdfAnnotation annotation)
    {
        return (annotation.Flags & PdfAnnotationFlags.NoRotate) != 0
            || annotation is PdfTextAnnotation;
    }

    /// <summary>
    /// Gets the matrix, in PDF coordinates, the panel draws the annotation with at the given scale, the scale of a
    /// zoom of 100% and the page rotation in degrees.
    /// </summary>
    public static PdfMatrix GetDisplayMatrix(this PdfAnnotation annotation, float scale, float referenceScale, int rotation)
    {
        PdfPoint pivot = new(annotation.Rectangle.Left, annotation.Rectangle.Bottom);

        return CreateScreenFixedMatrix(pivot, annotation.IsNoZoom(), annotation.IsNoRotate(), scale, referenceScale, rotation);
    }

    /// <summary>
    /// Gets the matrix, applied inside <see cref="GetDisplayMatrix"/>, that keeps the bubble placed at
    /// <paramref name="anchor"/> at its size on screen and upright at every zoom factor and page rotation, like an icon,
    /// and moves it back inside <paramref name="cropBox"/> where it would stick out of it.
    /// </summary>
    public static PdfMatrix GetBubbleMatrix(this PdfAnnotation annotation, in PdfPoint anchor, float scale, float referenceScale, int rotation, in PdfRectangle cropBox)
    {
        PdfMatrix displayMatrix = annotation.GetDisplayMatrix(scale, referenceScale, rotation);
        PdfMatrix bubbleMatrix = CreateScreenFixedMatrix(anchor, !annotation.IsNoZoom(), !annotation.IsNoRotate(), scale, referenceScale, rotation);
        PdfMatrix bubbleToPage = bubbleMatrix.PostConcat(displayMatrix);
        PdfPoint shift = GetShiftIntoCropBox(bubbleToPage.MapRect(GetBubbleRectangle(anchor)), cropBox);

        return bubbleToPage
            .PostConcat(PdfMatrix.CreateTranslation(shift.X, shift.Y))
            .PostConcat(displayMatrix.Invert());
    }

    /// <summary>
    /// Gets the panel cursor shown over the annotation.
    /// </summary>
    public static PdfPanelCursor GetCursor(this PdfAnnotation annotation)
    {
        if (!annotation.IsVisible(isActive: true))
        {
            return PdfPanelCursor.Arrow;
        }
        else if (RespondsToPointer(annotation))
        {
            return PdfPanelCursor.Hand;
        }
        else
        {
            return PdfPanelCursor.Arrow;
        }
    }

    /// <summary>
    /// Creates the message of an annotation from the alternate name of its field, else from its contents, else from the
    /// address it opens. Null when there is none of them.
    /// </summary>
    public static PdfAnnotationMessage? CreateAnnotationMessage(this PdfAnnotation annotation, PdfAnnotationMessage[] replies)
    {
        string? contents = (annotation as PdfWidgetAnnotation)?.Field?.AlternateName?.DecodePdfString();

        if (string.IsNullOrEmpty(contents))
        {
            contents = annotation.Contents?.DecodePdfString();
        }

        if (string.IsNullOrEmpty(contents) && annotation is IPdfActivationActionHost { Action: PdfUriAction uriAction })
        {
            contents = uriAction.Uri?.DecodePdfString();
        }

        if (contents == null || contents.Length == 0)
        {
            return null;
        }

        var markupAnnotation = annotation as PdfMarkupAnnotation;
        string? title = markupAnnotation?.Title?.DecodePdfString();
        string? messageTitle = (!string.IsNullOrEmpty(title)) ? title : null;
        DateTime? creationDate = markupAnnotation?.CreationDate;
        DateTimeOffset? messageDate = (creationDate != null) ? new DateTimeOffset(creationDate.Value) : (DateTimeOffset?)null;

        return new PdfAnnotationMessage(messageDate, messageTitle, contents, replies);
    }

    /// <summary>
    /// Returns whether the pointer does something over the annotation: links, file attachments, redactions, text
    /// annotations, widgets of a form field and widgets with an action always, others when they are drawn differently under
    /// it or have content to show in a popup.
    /// </summary>
    private static bool RespondsToPointer(PdfAnnotation annotation)
    {
        return annotation switch
        {
            PdfLinkAnnotation or PdfFileAttachmentAnnotation or PdfRedactAnnotation or PdfTextAnnotation => true,
            PdfWidgetAnnotation { Field: not null } => true,
            PdfWidgetAnnotation { Action: not null } => true,
            _ => (annotation.SupportedStates & (PdfAnnotationVisualStateKind.Rollover | PdfAnnotationVisualStateKind.Down)) != 0
                || annotation.HasPopupContent()
        };
    }

    private static bool HasFieldTooltip(PdfAnnotation annotation)
        => annotation is PdfWidgetAnnotation { Field.AlternateName.IsEmpty: false };

    /// <summary>
    /// Returns whether the annotation may not interact with the user. A widget follows its field instead of its own
    /// flag.
    /// </summary>
    private static bool IsReadOnly(PdfAnnotation annotation)
    {
        if (annotation is PdfWidgetAnnotation widget)
        {
            return widget.Field != null && (widget.Field.Flags & PdfFormFieldFlags.ReadOnly) != 0;
        }
        else
        {
            return (annotation.Flags & PdfAnnotationFlags.ReadOnly) != 0;
        }
    }

    private static bool IsHiddenFromView(PdfAnnotation annotation)
    {
        bool isInvisibleUnknownType = (annotation.Flags & PdfAnnotationFlags.Invisible) != 0
            && annotation.Subtype == PdfAnnotationSubType.Unknown;
        bool isPermanentNoView = (annotation.Flags & PdfAnnotationFlags.NoView) != 0
            && (annotation.Flags & PdfAnnotationFlags.ToggleNoView) == 0;

        return isInvisibleUnknownType
            || annotation.IsHidden
            || isPermanentNoView;
    }

    /// <summary>
    /// Creates the matrix that, around <paramref name="pivot"/>, keeps the size on screen when
    /// <paramref name="keepsSize"/> is set and turns back the page rotation when <paramref name="keepsUpright"/> is set.
    /// </summary>
    private static PdfMatrix CreateScreenFixedMatrix(in PdfPoint pivot, bool keepsSize, bool keepsUpright, float scale, float referenceScale, int rotation)
    {
        PdfMatrix matrix = PdfMatrix.CreateTranslation(-pivot.X, -pivot.Y);

        if (keepsSize)
        {
            float inverseScale = referenceScale / scale;
            matrix = matrix.PostConcat(PdfMatrix.CreateScale(inverseScale, inverseScale));
        }

        if (keepsUpright)
        {
            matrix = matrix.PostConcat(PdfMatrix.CreateRotationDegrees(rotation));
        }

        return matrix.PostConcat(PdfMatrix.CreateTranslation(pivot.X, pivot.Y));
    }

    /// <summary>
    /// Returns how far <paramref name="rectangle"/> has to move along each axis to lie inside <paramref name="cropBox"/>,
    /// 0 along an axis where it already does.
    /// </summary>
    private static PdfPoint GetShiftIntoCropBox(in PdfRectangle rectangle, in PdfRectangle cropBox)
    {
        float shiftX = 0f;
        if (rectangle.Left < cropBox.Left)
        {
            shiftX = cropBox.Left - rectangle.Left;
        }
        else if (rectangle.Right > cropBox.Right)
        {
            shiftX = cropBox.Right - rectangle.Right;
        }

        float shiftY = 0f;
        if (rectangle.Top < cropBox.Top)
        {
            shiftY = cropBox.Top - rectangle.Top;
        }
        else if (rectangle.Bottom > cropBox.Bottom)
        {
            shiftY = cropBox.Bottom - rectangle.Bottom;
        }

        return new PdfPoint(shiftX, shiftY);
    }
}
