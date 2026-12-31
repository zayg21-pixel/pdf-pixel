using PdfPixel.Annotations;
using PdfPixel.Annotations.Icons;
using PdfPixel.Color;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.EmbeddedData;
using PdfPixel.Geometry;
using PdfPixel.Transparency;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;

namespace PdfPixel.Annotations.Rendering;

/// <summary>
/// Unified entry point for annotation fallback graphics rendering.
/// </summary>
public static class PdfAnnotationGraphics
{
    private const string BubbleIconName = "Bubble";

    /// <summary>
    /// Paint the exterior paths of annotation icons are drawn with.
    /// </summary>
    internal static readonly PdfPaint IconExteriorPaint = PdfAnnotationPaintFactory.CreatePaint(PdfColors.GrayBlack);

    private static readonly PdfVisualStateValues<PdfAnnotationIconDefinition?> NoIcon = new(normal: null, rollover: null, down: null);

    private static readonly Dictionary<string, PdfVisualStateValues<PdfAnnotationIconDefinition?>> Icons = [];

    private static readonly PdfTransparencyGroupContext IsolatedGroup = new(null, isolated: true, knockout: false);

    static PdfAnnotationGraphics()
    {
        byte[] resourceBytes = PdfResourceLoader.GetResource("AnnotationIcons.xml");
        using MemoryStream stream = new(resourceBytes);
        using XmlReader reader = XmlReader.Create(stream);

        List<PdfAnnotationIconDefinition> definitions = [];

        while (reader.ReadToFollowing("Icon"))
        {
            definitions.Add(PdfAnnotationIconParser.Parse(reader));
        }

        foreach (IGrouping<string, PdfAnnotationIconDefinition> icon in definitions.GroupBy(definition => definition.Name))
        {
            Icons[icon.Key] = CreateIconStates(icon.ToList());
        }
    }

    /// <summary>
    /// Returns the definitions of the icon of the given name, all null when there is no such icon.
    /// </summary>
    internal static PdfVisualStateValues<PdfAnnotationIconDefinition?> GetAnnotationIcon(string name)
    {
        if (Icons.TryGetValue(name, out PdfVisualStateValues<PdfAnnotationIconDefinition?>? icon))
        {
            return icon;
        }
        else
        {
            return NoIcon;
        }
    }

    /// <summary>
    /// Returns the definitions of the annotation speech bubble icon.
    /// </summary>
    public static PdfVisualStateValues<PdfAnnotationIconDefinition?> GetAnnotationBubbleIcon() => GetAnnotationIcon(BubbleIconName);

    /// <summary>
    /// Renders an icon definition scaled to fit <paramref name="rect"/>.
    /// </summary>
    /// <param name="processor">
    /// The command processor to emit commands to.
    /// </param>
    /// <param name="icon">
    /// The icon definition to render.
    /// </param>
    /// <param name="rect">
    /// The target rectangle in current coordinate space.
    /// </param>
    /// <param name="paint">
    /// The exterior (border/stroke) paint, used for
    /// <see cref="PdfAnnotationIconColorType.Exterior"/> paths, or null to leave them out.
    /// </param>
    /// <param name="interiorPaint">
    /// The interior (fill) paint, used for
    /// <see cref="PdfAnnotationIconColorType.Interior"/> paths, or null to leave them out.
    /// </param>
    public static void RenderIcon(
        IPdfCommandProcessor processor,
        PdfAnnotationIconDefinition icon,
        in PdfRectangle rect,
        PdfPaint? paint,
        PdfPaint? interiorPaint)
    {
        if (processor == null)
        {
            throw new ArgumentNullException(nameof(processor));
        }

        if (icon == null)
        {
            throw new ArgumentNullException(nameof(icon));
        }

        float scale = Math.Min(rect.Width / icon.Width, rect.Height / icon.Height);
        float offsetX = rect.Left + ((rect.Width - (icon.Width * scale)) / 2f);
        float offsetY = rect.Top + ((rect.Height - (icon.Height * scale)) / 2f);

        PdfMatrix iconMatrix = PdfMatrix.CreateScaleTranslation(scale, scale, offsetX, offsetY);

        processor.Process(SaveStateCommand.Instance);

        PdfPaint? groupPaint = PdfAnnotationPaintFactory.CreateGroupPaint(icon.Opacity, PdfBlendMode.Normal);

        if (groupPaint != null)
        {
            PdfCommandRecorder recorder = new();
            RenderIconPaths(recorder, icon, iconMatrix, paint, interiorPaint);
            DrawGroup(processor, rect, recorder, groupPaint);
        }
        else
        {
            RenderIconPaths(processor, icon, iconMatrix, paint, interiorPaint);
        }

        processor.Process(RestoreStateCommand.Instance);
    }

    /// <summary>
    /// Paints <paramref name="recorder"/> as an isolated group composited with <paramref name="paint"/>.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="bounds">The area the recorded content can reach, in current coordinate space.</param>
    /// <param name="recorder">The recorded content.</param>
    /// <param name="paint">The paint the group is composited with.</param>
    internal static void DrawGroup(IPdfCommandProcessor processor, in PdfRectangle bounds, PdfCommandRecorder recorder, PdfPaint paint)
    {
        PdfGroup group = new(isRoot: false, PdfMatrix.Identity, resources: null, IsolatedGroup, bounds, uncolored: false);
        processor.Process(new DrawGroupCommand(recorder, group, paint, backdropPaint: null));
    }

    /// <summary>
    /// Draws a line ending at <paramref name="point"/>, oriented away from <paramref name="adjacent"/>.
    /// </summary>
    /// <param name="processor">
    /// The command processor to emit commands to.
    /// </param>
    /// <param name="point">
    /// The endpoint at which to draw the line ending.
    /// </param>
    /// <param name="adjacent">
    /// The neighbouring vertex used to determine orientation.
    /// </param>
    /// <param name="style">
    /// The line ending style.
    /// </param>
    /// <param name="lineWidth">
    /// The line width.
    /// </param>
    /// <param name="linePaint">
    /// The paint whose color the ending is stroked in, or null when the line has none.
    /// </param>
    /// <param name="interiorPaint">
    /// The paint closed shapes are filled with, or null when they have no interior.
    /// </param>
    internal static void DrawLineEnding(
        IPdfCommandProcessor processor,
        in PdfPoint point,
        in PdfPoint adjacent,
        PdfLineEndingStyle style,
        float lineWidth,
        PdfPaint? linePaint,
        PdfPaint? interiorPaint)
    {
        PdfAnnotationLineEndingRenderer.DrawLineEnding(
            processor,
            point.X,
            point.Y,
            adjacent.X,
            adjacent.Y,
            style,
            lineWidth,
            linePaint,
            interiorPaint);
    }

    /// <summary>
    /// An icon without a down definition keeps its rollover one while pressed.
    /// </summary>
    private static PdfVisualStateValues<PdfAnnotationIconDefinition?> CreateIconStates(List<PdfAnnotationIconDefinition> definitions)
    {
        PdfAnnotationIconDefinition? normal = definitions.LastOrDefault(definition => definition.VisualState == PdfAnnotationVisualStateKind.Normal);
        PdfAnnotationIconDefinition? rollover = definitions.LastOrDefault(definition => definition.VisualState == PdfAnnotationVisualStateKind.Rollover);
        PdfAnnotationIconDefinition? down = definitions.LastOrDefault(definition => definition.VisualState == PdfAnnotationVisualStateKind.Down);

        return new PdfVisualStateValues<PdfAnnotationIconDefinition?>(normal, rollover, down ?? rollover);
    }

    private static void RenderIconPaths(
        IPdfCommandProcessor processor,
        PdfAnnotationIconDefinition icon,
        in PdfMatrix iconMatrix,
        PdfPaint? paint,
        PdfPaint? interiorPaint)
    {
        processor.Process(new ConcatMatrixCommand(iconMatrix));
        processor.Process(new ConcatMatrixCommand(icon.ViewportMatrix));

        foreach (PdfAnnotationIconPath iconPath in icon.Paths)
        {
            RenderIconPath(processor, iconPath, paint, interiorPaint);
        }
    }

    private static void RenderIconPath(
        IPdfCommandProcessor processor,
        PdfAnnotationIconPath iconPath,
        PdfPaint? paint,
        PdfPaint? interiorPaint)
    {
        if (iconPath.FillColorType != PdfAnnotationIconColorType.None)
        {
            PdfPaint? fillPaint = iconPath.FillColorType switch
            {
                PdfAnnotationIconColorType.Interior => interiorPaint,
                _ => paint
            };

            if (fillPaint != null)
            {
                processor.Process(new DrawPathCommand(iconPath.Path, ApplyOpacity(fillPaint, iconPath.FillOpacity)));
            }
        }

        if (iconPath.StrokeColorType != PdfAnnotationIconColorType.None)
        {
            PdfPaint? strokeColorPaint = iconPath.StrokeColorType switch
            {
                PdfAnnotationIconColorType.Interior => interiorPaint,
                _ => paint
            };

            if (strokeColorPaint != null)
            {
                PdfStrokeStyle strokeStyle = new(
                    lineWidth: iconPath.StrokeWidth,
                    lineCap: iconPath.StrokeCap,
                    lineJoin: iconPath.StrokeJoin);

                PdfPaint strokePaint = PdfAnnotationPaintFactory.CreateStrokePaint(ApplyOpacity(strokeColorPaint, iconPath.StrokeOpacity), strokeStyle);
                processor.Process(new DrawPathCommand(iconPath.Path, strokePaint));
            }
        }
    }

    private static PdfPaint ApplyOpacity(PdfPaint paint, float opacity)
        => (opacity >= 1f) ? paint : paint.WithAlpha(paint.Alpha * opacity);
}
