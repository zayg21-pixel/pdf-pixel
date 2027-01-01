using PdfPixel.Annotations;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// The box of a field drawn without an appearance stream: its background, its border with slightly rounded corners and
/// the area inside.
/// </summary>
internal sealed class PdfFieldBox
{
    private const float DefaultCornerRadius = 1f;

    private readonly PdfRectangle _rectangle;
    private readonly PdfAnnotationBorderStyle _borderStyle;
    private readonly PdfAppearanceCharacteristics? _characteristics;
    private readonly float _contentInset;

    /// <summary>
    /// Initializes the box of <paramref name="widget"/>.
    /// </summary>
    /// <param name="widget">The widget.</param>
    /// <param name="ignoreBorder">Whether the content may cover the border.</param>
    public PdfFieldBox(PdfWidgetAnnotation widget, bool ignoreBorder = false)
        : this(widget.Rectangle, widget.BorderStyle, widget.AppearanceCharacteristics, ignoreBorder)
    {
    }

    /// <summary>
    /// Initializes a box in <paramref name="rectangle"/>.
    /// </summary>
    /// <param name="rectangle">The outer edge of the border.</param>
    /// <param name="borderStyle">The border style, or null for a solid border of width 1.</param>
    /// <param name="characteristics">The colors of the box, or null when it is not drawn.</param>
    /// <param name="ignoreBorder">Whether the content may cover the border.</param>
    public PdfFieldBox(
        in PdfRectangle rectangle,
        PdfAnnotationBorderStyle? borderStyle,
        PdfAppearanceCharacteristics? characteristics,
        bool ignoreBorder = false)
    {
        _rectangle = rectangle;
        _borderStyle = GetBoxBorderStyle(borderStyle);
        _characteristics = characteristics;
        _contentInset = ignoreBorder ? 0f : _borderStyle.StrokeStyle.LineWidth;
        ContentBox = rectangle.Inflate(-_contentInset);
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
    /// Draws the background and the border, the background up to the outer edge of the border.
    /// </summary>
    public void Draw(IPdfCommandProcessor processor)
    {
        PdfPaint? backgroundPaint = PdfAnnotationPaintFactory.ResolvePaint(_characteristics?.BackgroundColor);
        PdfPaint? borderPaint = PdfAnnotationPaintFactory.ResolvePaint(_characteristics?.BorderColor);

        if (backgroundPaint != null)
        {
            PdfPath backgroundPath = CreateBackgroundPath(hasBorder: borderPaint != null);
            processor.Process(new DrawPathCommand(backgroundPath, backgroundPaint));
        }

        if (borderPaint != null)
        {
            PdfAppearanceRenderer.DrawBorder(processor, _rectangle, _borderStyle, borderEffect: default, borderPaint);
        }
    }

    /// <summary>
    /// Clips to <see cref="ContentBox"/>, with corners that follow those of the border.
    /// </summary>
    public void ClipContent(IPdfCommandProcessor processor)
    {
        PdfAnnotationBorderStyle clipStyle = _borderStyle.WithCornerOffset((_borderStyle.StrokeStyle.LineWidth / 2f) - _contentInset);

        processor.ClipPath(PdfAnnotationGeometry.CreateRectanglePath(ContentBox, clipStyle));
    }

    /// <summary>
    /// Inverts the colors under the border, under one of width 1 when the border has no width.
    /// </summary>
    public void InvertBorder(IPdfCommandProcessor processor)
    {
        PdfAnnotationBorderStyle outlineStyle = _borderStyle;

        if (_borderStyle.StrokeStyle.LineWidth <= 0f)
        {
            outlineStyle = new PdfAnnotationBorderStyle(
                _borderStyle.StyleType,
                new PdfStrokeStyle(),
                _borderStyle.HorizontalCornerRadius,
                _borderStyle.VerticalCornerRadius);
        }

        PdfAppearanceRenderer.DrawBorder(processor, _rectangle, outlineStyle, borderEffect: default, PdfAnnotationPaintFactory.CreateInvertFillPaint());
    }

    private static PdfAnnotationBorderStyle GetBoxBorderStyle(PdfAnnotationBorderStyle? borderStyle)
    {
        if (borderStyle != null && (borderStyle.HasRoundedCorners || borderStyle.StyleType == PdfAnnotationBorderStyleType.Underline))
        {
            return borderStyle;
        }

        return PdfAppearanceRenderer.CreateBorderStyle(borderStyle, DefaultCornerRadius);
    }

    private PdfPath CreateBackgroundPath(bool hasBorder)
    {
        PdfAnnotationBorderStyle? cornerStyle = _borderStyle;

        if (_borderStyle.StyleType == PdfAnnotationBorderStyleType.Underline)
        {
            cornerStyle = null;
        }
        else if (hasBorder)
        {
            // The radii of the border are those of the middle of its line.
            cornerStyle = _borderStyle.WithCornerOffset(_borderStyle.StrokeStyle.LineWidth / 2f);
        }

        return PdfAnnotationGeometry.CreateRectanglePath(_rectangle, cornerStyle);
    }
}
