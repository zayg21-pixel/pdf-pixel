using PdfPixel.Annotations;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using System;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// The box of a form field: its background, its border with slightly rounded corners and
/// the area inside, in the space the widget is upright in (<see cref="PdfWidgetAnnotation.UprightMatrix"/>).
/// </summary>
public sealed class PdfFieldBox
{
    private const float DefaultCornerRadius = 1f;

    private readonly PdfRectangle _rectangle;
    private readonly PdfAnnotationBorderStyle _borderStyle;
    private readonly PdfAppearanceCharacteristics? _characteristics;
    private readonly float _contentPadding;
    private readonly PdfWidgetHighlightMode? _highlightMode;

    /// <summary>
    /// Initializes the box of <paramref name="widget"/>.
    /// </summary>
    /// <param name="widget">The widget.</param>
    /// <param name="ignoreBorder">Whether the content may cover the border.</param>
    public PdfFieldBox(PdfWidgetAnnotation widget, bool ignoreBorder = false)
        : this(
            (widget ?? throw new ArgumentNullException(nameof(widget))).UprightRectangle,
            widget.BorderStyle,
            widget.AppearanceCharacteristics,
            ignoreBorder ? 0f : widget.ContentPadding,
            widget.HighlightMode)
    {
    }

    /// <summary>
    /// Initializes a box of an editor, with the border and the background of <paramref name="widget"/> in
    /// <paramref name="rectangle"/>. It looks pressed the same way whatever highlighting mode the widget has.
    /// </summary>
    /// <param name="widget">The widget.</param>
    /// <param name="rectangle">The outer edge of the border.</param>
    public PdfFieldBox(PdfWidgetAnnotation widget, in PdfRectangle rectangle)
        : this(
            rectangle,
            (widget ?? throw new ArgumentNullException(nameof(widget))).BorderStyle,
            widget.AppearanceCharacteristics,
            widget.ContentPadding,
            highlightMode: null)
    {
    }

    /// <summary>
    /// Initializes a box in <paramref name="rectangle"/>.
    /// </summary>
    /// <param name="rectangle">The outer edge of the border.</param>
    /// <param name="borderStyle">The border style, or null for a solid border of width 1.</param>
    /// <param name="characteristics">The colors of the box, or null when it is not drawn.</param>
    /// <param name="contentPadding">The distance between the outer edge of the border and the content.</param>
    /// <param name="highlightMode">The highlighting mode, or null for the pressed look of the box.</param>
    internal PdfFieldBox(
        in PdfRectangle rectangle,
        PdfAnnotationBorderStyle? borderStyle,
        PdfAppearanceCharacteristics? characteristics,
        float contentPadding,
        PdfWidgetHighlightMode? highlightMode)
    {
        _highlightMode = highlightMode;
        _rectangle = rectangle;
        _borderStyle = GetBoxBorderStyle(borderStyle);
        _characteristics = characteristics;
        _contentPadding = contentPadding;
        ContentBox = rectangle.Inflate(-contentPadding);
    }

    /// <summary>
    /// The stroke style of the border.
    /// </summary>
    public PdfStrokeStyle BorderStrokeStyle => _borderStyle.StrokeStyle;

    /// <summary>
    /// The area the content of the field is drawn in, without an area when the border leaves no room.
    /// </summary>
    public PdfRectangle ContentBox { get; }

    /// <summary>
    /// Draws the background and the border, the background up to the middle of the border. While pressed without a
    /// highlighting mode, the background is tinted and a beveled or inset border inverted; with
    /// <see cref="PdfWidgetHighlightMode.Outline"/>, the color of the border is inverted.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="visualState">The visual state the box shows.</param>
    public void Draw(IPdfCommandProcessor processor, PdfAnnotationVisualStateKind visualState)
    {
        if (processor == null)
        {
            throw new ArgumentNullException(nameof(processor));
        }

        bool isDown = visualState == PdfAnnotationVisualStateKind.Down;
        bool isPressed = isDown && _highlightMode == null;
        PdfPaint? backgroundPaint = PdfAnnotationPaintFactory.ResolvePaint(_characteristics?.BackgroundColor);
        PdfPaint? borderPaint = PdfAnnotationPaintFactory.ResolvePaint(_characteristics?.BorderColor);

        if (isDown && _highlightMode == PdfWidgetHighlightMode.Outline)
        {
            borderPaint = PdfAnnotationPaintFactory.ResolveInvertedPaint(_characteristics?.BorderColor);
        }

        PdfPath backgroundPath = CreateBackgroundPath(hasBorder: borderPaint != null);

        if (backgroundPaint != null)
        {
            processor.Process(new DrawPathCommand(backgroundPath, backgroundPaint));
        }

        if (isPressed)
        {
            PdfPaint pressedPaint = PdfAnnotationPaintFactory.CreatePressedPaint(_characteristics?.BackgroundColor);
            processor.Process(new DrawPathCommand(backgroundPath, pressedPaint));
        }

        if (borderPaint != null)
        {
            PdfAppearanceRenderer.DrawBorder(processor, _rectangle, _borderStyle, borderEffect: default, borderPaint);

            float lineWidth = _borderStyle.StrokeStyle.LineWidth;
            PdfAppearanceRenderer.DrawBevel(
                processor,
                _borderStyle,
                CreateInsetPath(lineWidth),
                CreateInsetPath(lineWidth * 2f),
                invert: isPressed);
        }
    }

    /// <summary>
    /// Draws the lines between <paramref name="cellCount"/> equal cells of the content, in the style of the border.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="cellCount">The number of cells.</param>
    public void DrawCellDividers(IPdfCommandProcessor processor, int cellCount)
    {
        if (processor == null)
        {
            throw new ArgumentNullException(nameof(processor));
        }

        PdfPaint? borderPaint = PdfAnnotationPaintFactory.ResolvePaint(_characteristics?.BorderColor);
        float cellWidth = ContentBox.Width / cellCount;

        if (borderPaint == null || BorderStrokeStyle.LineWidth <= 0f || cellWidth <= BorderStrokeStyle.LineWidth)
        {
            return;
        }

        PdfPathBuilder builder = new();

        for (int index = 1; index < cellCount; index++)
        {
            float dividerX = ContentBox.Left + (index * cellWidth);
            builder.MoveTo(dividerX, ContentBox.Top);
            builder.LineTo(dividerX, ContentBox.Bottom);
        }

        processor.Process(new DrawPathCommand(builder.ToPath(), PdfAnnotationPaintFactory.CreateStrokePaint(borderPaint, BorderStrokeStyle)));
    }

    /// <summary>
    /// Tints <paramref name="area"/>, a part of the content, the way a pressed box is.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="area">The area that looks pressed.</param>
    public void DrawPressedArea(IPdfCommandProcessor processor, in PdfRectangle area)
    {
        if (processor == null)
        {
            throw new ArgumentNullException(nameof(processor));
        }

        PdfPaint pressedPaint = PdfAnnotationPaintFactory.CreatePressedPaint(_characteristics?.BackgroundColor);
        processor.Process(new DrawPathCommand(PdfAnnotationGeometry.CreateRectanglePath(area, borderStyle: null), pressedPaint));
    }

    /// <summary>
    /// Clips to <see cref="ContentBox"/>, with corners that follow those of the border.
    /// </summary>
    public void ClipContent(IPdfCommandProcessor processor)
        => processor.ClipPath(CreateInsetPath(_contentPadding));

    private static PdfAnnotationBorderStyle GetBoxBorderStyle(PdfAnnotationBorderStyle? borderStyle)
    {
        if (borderStyle != null && (borderStyle.HasRoundedCorners || borderStyle.StyleType == PdfAnnotationBorderStyleType.Underline))
        {
            return borderStyle;
        }

        return PdfAppearanceRenderer.CreateBorderStyle(borderStyle, DefaultCornerRadius);
    }

    /// <summary>
    /// Creates the outline <paramref name="distance"/> inside the outer edge of the border, with corners that follow
    /// those of the border.
    /// </summary>
    private PdfPath CreateInsetPath(float distance)
    {
        // The radii of the border are those of the middle of its line.
        PdfAnnotationBorderStyle cornerStyle = _borderStyle.WithCornerOffset((_borderStyle.StrokeStyle.LineWidth / 2f) - distance);

        return PdfAnnotationGeometry.CreateRectanglePath(_rectangle.Inflate(-distance), cornerStyle);
    }

    private PdfPath CreateBackgroundPath(bool hasBorder)
    {
        if (_borderStyle.StyleType == PdfAnnotationBorderStyleType.Underline)
        {
            return PdfAnnotationGeometry.CreateRectanglePath(_rectangle, borderStyle: null);
        }
        else if (hasBorder)
        {
            return CreateInsetPath(_borderStyle.StrokeStyle.LineWidth / 2f);
        }
        else
        {
            return PdfAnnotationGeometry.CreateRectanglePath(_rectangle, _borderStyle);
        }
    }
}
