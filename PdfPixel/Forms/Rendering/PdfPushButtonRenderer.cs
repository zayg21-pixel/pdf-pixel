using PdfPixel.Annotations;
using PdfPixel.Annotations.Rendering;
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
        PdfFieldBox fieldBox = new(widget, ignoreBorder: characteristics?.IconFit.IgnoreBorder ?? false);
        PdfRectangle contentBox = fieldBox.ContentBox;
        float borderWidth = fieldBox.BorderStrokeStyle.LineWidth;

        fieldBox.Draw(processor, visualState);

        if (characteristics == null || !contentBox.HasArea)
        {
            return;
        }

        PdfCaptionPosition position = characteristics.CaptionPosition;
        PdfAnnotationVisualStateKind contentState = widget.GetContentState(visualState);
        string caption = characteristics.Captions.GetValue(contentState)?.DecodePdfString() ?? string.Empty;
        PdfForm? icon = characteristics.Icons.GetValue(contentState);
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

        processor.Process(SaveStateCommand.Instance);
        fieldBox.ClipContent(processor);

        if (drawIcon && icon != null)
        {
            PdfRectangle iconRectangle = GetIconRectangle(icon, iconBox, characteristics.IconFit);

            if (iconRectangle.HasArea)
            {
                PdfAnnotationAppearanceRenderer.RenderFormIn(processor, icon, iconRectangle, page, renderer, renderingParameters, observer);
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
        PdfTextLayoutOptions options = PdfFieldTextRenderer.CreateSingleLineOptions(state, textBox, PdfTextAlignment.Centered);
        PdfTextLayout layout = PdfAppearanceRenderer.CreateTextLayout(page.Document, state, caption, options);
        PdfPoint origin = new(textBox.Left, PdfFieldTextRenderer.GetCenteredTop(textBox, layout));

        PdfAppearanceRenderer.DrawTextLayout(processor, renderer, page.Document, state, layout, origin);
    }

    private static PdfSize GetCaptionSize(IPdfPageInternal page, PdfGraphicsState state, string caption, in PdfRectangle contentBox, float padding)
    {
        if (state.TextState.FontSize == 0f)
        {
            return new PdfSize(contentBox.Width * AutoSizeCaptionFraction, contentBox.Height * AutoSizeCaptionFraction);
        }

        PdfTextLayoutOptions options = PdfAppearanceRenderer.CreateLayoutOptions(state.TextState, PdfTextAlignment.Centered);
        PdfTextLayout layout = PdfAppearanceRenderer.CreateTextLayout(page.Document, state, caption, options);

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

        if (!iconBox.HasArea || !iconBounds.HasArea)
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
}
