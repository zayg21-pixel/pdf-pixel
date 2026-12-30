using PdfPixel.Annotations;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Rendering;
using PdfPixel.Text;
using System;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// Draws a push button that has no appearance stream.
/// </summary>
internal static class PdfPushButtonRenderer
{
    // Part of the button the caption takes next to the icon when its font size is automatic.
    private const float AutoSizeCaptionFraction = 1f / 3f;

    public static void Render(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfWidgetAnnotation widget,
        PdfString? defaultAppearance,
        PdfAnnotationVisualStateKind visualState,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfAppearanceCharacteristics? characteristics = widget.AppearanceCharacteristics;
        PdfAppearanceRenderer.DrawFieldBox(processor, widget.Rectangle, widget.BorderStyle, characteristics);

        if (characteristics == null)
        {
            return;
        }

        PdfAnnotationBorderStyle borderStyle = PdfAppearanceRenderer.GetFieldBorderStyle(widget.BorderStyle);
        float borderWidth = borderStyle.StrokeStyle.LineWidth;
        float contentInset = (characteristics.IconFit.IgnoreBorder) ? 0f : borderWidth;
        PdfRectangle contentBox = widget.Rectangle.Inflate(-contentInset);

        if (IsEmpty(contentBox))
        {
            return;
        }

        PdfCaptionPosition position = characteristics.CaptionPosition;
        string caption = characteristics.GetStateCaption(visualState)?.DecodePdfString() ?? string.Empty;
        PdfForm? icon = characteristics.GetStateIcon(visualState);
        bool drawCaption = position != PdfCaptionPosition.IconOnly && caption.Length > 0;
        bool drawIcon = position != PdfCaptionPosition.CaptionOnly && icon != null;

        PdfRectangle captionBox = contentBox;
        PdfRectangle iconBox = contentBox;
        PdfGraphicsState state = PdfAppearanceRenderer.CreateState(processor, page, renderer, defaultAppearance, renderingParameters, observer);

        if (drawCaption && drawIcon)
        {
            PdfSize captionSize = GetCaptionSize(page, state, caption, contentBox, borderWidth);
            captionBox = GetCaptionBox(contentBox, captionSize, position);
            iconBox = GetIconBox(contentBox, captionBox, position);
        }

        PdfAnnotationBorderStyle clipStyle = borderStyle.WithCornerOffset((borderWidth / 2f) - contentInset);
        PdfPath clipPath = PdfAnnotationGeometry.CreateRectanglePath(contentBox, clipStyle);

        processor.Process(SaveStateCommand.Instance);
        processor.Process(new DrawPathCommand(clipPath, new PdfPaint(PdfPaintStyle.Clip)));

        if (drawIcon && icon != null)
        {
            PdfRectangle iconRectangle = GetIconRectangle(icon, iconBox, characteristics.IconFit);

            if (!IsEmpty(iconRectangle))
            {
                PdfAnnotationAppearanceRenderer.RenderFormIn(processor, icon, iconRectangle, blendMode: null, page, renderer, renderingParameters, observer);
            }
        }

        if (drawCaption)
        {
            DrawCaption(processor, page, renderer, state, caption, captionBox, borderWidth);
        }

        processor.Process(RestoreStateCommand.Instance);
    }

    private static void DrawCaption(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfRenderer renderer,
        PdfGraphicsState state,
        string caption,
        in PdfRectangle captionBox,
        float padding)
    {
        PdfRectangle textBox = captionBox.Inflate(-padding);

        if (state.TextState.FontSize == 0f)
        {
            if (IsEmpty(textBox))
            {
                return;
            }

            PdfAppearanceRenderer.FitFontSize(page.Document, state, caption, new PdfSize(textBox.Width, textBox.Height));
        }

        PdfTextLayout layout = PdfAppearanceRenderer.CreateTextLayout(page.Document, state, caption, maximumWidth: null, PdfTextAlignment.Centered);
        PdfPoint origin = new(
            textBox.Left + ((textBox.Width - layout.Width) / 2f),
            textBox.Bottom - ((textBox.Height - layout.Height) / 2f));

        PdfAppearanceRenderer.DrawTextLayout(processor, renderer, page.Document, state, layout, origin);
    }

    private static PdfSize GetCaptionSize(IPdfPageInternal page, PdfGraphicsState state, string caption, in PdfRectangle contentBox, float padding)
    {
        if (state.TextState.FontSize == 0f)
        {
            return new PdfSize(contentBox.Width * AutoSizeCaptionFraction, contentBox.Height * AutoSizeCaptionFraction);
        }

        PdfTextLayout layout = PdfAppearanceRenderer.CreateTextLayout(page.Document, state, caption, maximumWidth: null, PdfTextAlignment.Centered);

        return new PdfSize(
            Math.Min(layout.Width + (padding * 2f), contentBox.Width),
            Math.Min(layout.Height + (padding * 2f), contentBox.Height));
    }

    private static PdfRectangle GetCaptionBox(in PdfRectangle contentBox, in PdfSize captionSize, PdfCaptionPosition position)
    {
        return position switch
        {
            PdfCaptionPosition.BelowIcon => new PdfRectangle(contentBox.Left, contentBox.Top, contentBox.Right, contentBox.Top + captionSize.Height),
            PdfCaptionPosition.AboveIcon => new PdfRectangle(contentBox.Left, contentBox.Bottom - captionSize.Height, contentBox.Right, contentBox.Bottom),
            PdfCaptionPosition.RightOfIcon => new PdfRectangle(contentBox.Right - captionSize.Width, contentBox.Top, contentBox.Right, contentBox.Bottom),
            PdfCaptionPosition.LeftOfIcon => new PdfRectangle(contentBox.Left, contentBox.Top, contentBox.Left + captionSize.Width, contentBox.Bottom),
            _ => contentBox
        };
    }

    private static PdfRectangle GetIconBox(in PdfRectangle contentBox, in PdfRectangle captionBox, PdfCaptionPosition position)
    {
        return position switch
        {
            PdfCaptionPosition.BelowIcon => new PdfRectangle(contentBox.Left, captionBox.Bottom, contentBox.Right, contentBox.Bottom),
            PdfCaptionPosition.AboveIcon => new PdfRectangle(contentBox.Left, contentBox.Top, contentBox.Right, captionBox.Top),
            PdfCaptionPosition.RightOfIcon => new PdfRectangle(contentBox.Left, contentBox.Top, captionBox.Left, contentBox.Bottom),
            PdfCaptionPosition.LeftOfIcon => new PdfRectangle(captionBox.Right, contentBox.Top, contentBox.Right, contentBox.Bottom),
            _ => contentBox
        };
    }

    private static PdfRectangle GetIconRectangle(PdfForm icon, in PdfRectangle iconBox, PdfIconFit iconFit)
    {
        PdfRectangle iconBounds = icon.Matrix.MapRect(icon.BoundingBox);

        if (IsEmpty(iconBox) || IsEmpty(iconBounds))
        {
            return PdfRectangle.Empty;
        }

        float fitScale = Math.Min(iconBox.Width / iconBounds.Width, iconBox.Height / iconBounds.Height);
        bool isScaled = iconFit.ScaleCondition switch
        {
            PdfIconScaleCondition.Always => true,
            PdfIconScaleCondition.WhenBigger => fitScale < 1f,
            PdfIconScaleCondition.WhenSmaller => fitScale > 1f,
            PdfIconScaleCondition.Never => false,
            _ => throw new NotSupportedException($"Icon scale condition {iconFit.ScaleCondition} is not supported.")
        };

        if (isScaled && iconFit.ScaleType == PdfIconScaleType.Anamorphic)
        {
            return iconBox;
        }

        float scale = isScaled ? fitScale : 1f;
        float width = iconBounds.Width * scale;
        float height = iconBounds.Height * scale;
        float left = iconBox.Left + ((iconBox.Width - width) * iconFit.Position.X);
        float bottom = iconBox.Top + ((iconBox.Height - height) * iconFit.Position.Y);

        return new PdfRectangle(left, bottom, left + width, bottom + height);
    }

    private static bool IsEmpty(in PdfRectangle rectangle) => rectangle.Width <= 0f || rectangle.Height <= 0f;
}
