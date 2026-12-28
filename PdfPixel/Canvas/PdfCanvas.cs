using PdfPixel.Canvas.Imaging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.Shading;
using PdfPixel.Text;
using PdfPixel.Transparency;
using System;
using System.IO;

namespace PdfPixel.Canvas;

/// <summary>
/// Draws onto a command processor: a <see cref="PdfCommandRecorder"/> records what is drawn, a rasterizer draws it at once.
/// The origin is the top-left corner and y grows downwards.
/// </summary>
public sealed class PdfCanvas
{
    private static readonly PdfTransparencyGroupContext DefaultLayerGroup = new(colorSpace: null, isolated: true, knockout: false);

    private static readonly PdfTransparencyGroupContext SoftMaskGroup = new(PdfDeviceGrayColorSpaceConverter.Instance, isolated: true, knockout: false);

    private readonly IPdfCommandProcessor _processor;
    private readonly PdfCanvasResources _resources;

    /// <summary>
    /// Initializes a canvas over <paramref name="processor"/>.
    /// </summary>
    /// <param name="processor">The processor that receives what is drawn, in its current user space.</param>
    /// <param name="resources">The resources of what the canvas creates, kept by the caller.</param>
    public PdfCanvas(IPdfCommandProcessor processor, PdfCanvasResources resources)
    {
        _processor = processor ?? throw new ArgumentNullException(nameof(processor));
        _resources = resources ?? throw new ArgumentNullException(nameof(resources));
    }

    /// <summary>
    /// Creates a canvas with the resources of this one that draws onto <paramref name="recording"/>, for a layer, a soft
    /// mask or anything drawn later.
    /// </summary>
    /// <param name="recording">The recorder that receives what is drawn.</param>
    /// <returns>The canvas, whose current state is its own.</returns>
    public PdfCanvas CreateLayer(PdfCommandRecorder recording) => new(recording, _resources);

    /// <summary>
    /// Creates an image from the image file in <paramref name="data"/>.
    /// </summary>
    /// <param name="data">The file, read from the position of the stream to its end and copied; the stream stays open.</param>
    /// <param name="format">The format of the file.</param>
    /// <param name="options">How the image is drawn; <see langword="null"/> for the defaults.</param>
    /// <returns>The image, disposed by the caller.</returns>
    /// <exception cref="PdfCanvasException">The file is not a valid image of <paramref name="format"/>.</exception>
    public PdfCanvasImage CreateImage(Stream data, PdfCanvasImageFormat format, PdfCanvasImageOptions? options = null)
    {
        if (data == null)
        {
            throw new ArgumentNullException(nameof(data));
        }

        PdfMemoryBlockStream file = CopyToMemory(data);

        try
        {
            return CreateImage(file, format, options);
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Creates an image from the image file in <paramref name="data"/>, without copying it.
    /// </summary>
    /// <param name="data">The whole file, owned by the image on successful loading.</param>
    /// <param name="format">The format of the file.</param>
    /// <param name="options">How the image is drawn; <see langword="null"/> for the defaults.</param>
    /// <returns>The image, disposed by the caller.</returns>
    /// <exception cref="PdfCanvasException">The file is not a valid image of <paramref name="format"/>.</exception>
    public PdfCanvasImage CreateImage(PdfMemoryBlockStream data, PdfCanvasImageFormat format, PdfCanvasImageOptions? options = null)
    {
        if (data == null)
        {
            throw new ArgumentNullException(nameof(data));
        }

        PdfCanvasImageOptions imageOptions = options ?? new PdfCanvasImageOptions();

        return format switch
        {
            PdfCanvasImageFormat.Jpeg => new PdfCanvasJpegLoader(_resources).Load(data, imageOptions),
            PdfCanvasImageFormat.Jpeg2000 => new PdfCanvasJpeg2000Loader(_resources).Load(data, imageOptions),
            PdfCanvasImageFormat.Png => new PdfCanvasPngLoader(_resources).Load(data, imageOptions),
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "The image format is not valid.")
        };
    }

    /// <summary>
    /// Creates an image of <paramref name="samples"/>, without copying them: they are read each time the image is drawn.
    /// </summary>
    /// <param name="samples">The pixels, integers of 1 to 16 bits: every component of <paramref name="colorSpace"/> and, when they have one, an alpha channel, in any order.</param>
    /// <param name="colorSpace">The color space of the pixels.</param>
    /// <param name="options">How the image is drawn; <see langword="null"/> for the defaults.</param>
    /// <returns>The image, disposed by the caller.</returns>
    /// <exception cref="ArgumentException">The samples are empty or floats, or their channels are not those of <paramref name="colorSpace"/>.</exception>
    public PdfCanvasImage CreateImage(PdfImageSamples samples, PdfColorSpaceConverter colorSpace, PdfCanvasImageOptions? options = null)
    {
        if (samples == null)
        {
            throw new ArgumentNullException(nameof(samples));
        }

        if (colorSpace == null)
        {
            throw new ArgumentNullException(nameof(colorSpace));
        }

        PdfCanvasImageOptions imageOptions = options ?? new PdfCanvasImageOptions();
        PdfCanvasSamplesDecoder decoder = new(samples, colorSpace, _resources.LoggerFactory, _resources.MemoryPool, _resources.ImageCache);

        return new PdfCanvasImage(decoder, file: null, imageOptions.Interpolation, decoder.MaskKind);
    }

    /// <summary>
    /// Lays out <paramref name="text"/> in lines. Characters <paramref name="font"/> lacks are taken from other fonts.
    /// </summary>
    /// <param name="text">The text, its paragraphs separated by line breaks.</param>
    /// <param name="font">The family and style of the font.</param>
    /// <param name="fontSize">The size of the font.</param>
    /// <param name="options">How the lines are laid out; <see langword="null"/> for the defaults.</param>
    /// <returns>The text, valid until the resources of the canvas are disposed.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="fontSize"/> is not positive.</exception>
    public PdfTextLayout CreateText(string text, in PdfSubstitutionInfo font, float fontSize, PdfTextLayoutOptions? options = null)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        if (fontSize <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(fontSize), fontSize, "The font size must be positive.");
        }

        PdfTextShaper shaper = _resources.FontProvider.GetNamedFont(font).Shaper;

        return new PdfTextLayout(text, shaper, fontSize, options ?? new PdfTextLayoutOptions());
    }

    /// <summary>
    /// Saves the current matrix, clip and drawing state, restored by the matching <see cref="Restore"/>.
    /// </summary>
    public void Save() => _processor.Process(SaveStateCommand.Instance);

    /// <summary>
    /// Restores the state of the last <see cref="Save"/>.
    /// </summary>
    public void Restore() => _processor.Process(RestoreStateCommand.Instance);

    /// <summary>
    /// Concatenates <paramref name="matrix"/> onto the current matrix.
    /// </summary>
    /// <param name="matrix">The matrix applied before the current one.</param>
    public void Concat(in PdfMatrix matrix) => _processor.Process(new ConcatMatrixCommand(matrix));

    /// <summary>
    /// Fills or strokes <paramref name="path"/>, or adds it to the clip, as the style of <paramref name="paint"/> says.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="paint">The paint the path is drawn with.</param>
    public void DrawPath(PdfPath path, PdfPaint paint) => _processor.Process(new DrawPathCommand(path, paint));

    /// <summary>
    /// Draws <paramref name="image"/> upright, stretched over <paramref name="destination"/>. A stencil mask is painted in
    /// the color of <paramref name="paint"/>; any other image keeps its own colors.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="destination">The rectangle the image fills.</param>
    /// <param name="paint">The paint the image is drawn with, whose rendering intent is used, not that of the image.</param>
    public void DrawImage(IPdfImage image, in PdfRectangle destination, PdfPaint paint)
    {
        DrawImageCommand command = new(image, paint);

        // An image command fills the unit square, its first row at y = 1.
        PdfMatrix placement = PdfMatrix.CreateScaleTranslation(destination.Width, -destination.Height, destination.Left, destination.Bottom);

        Save();
        Concat(placement);
        _processor.Process(command);
        Restore();
    }

    /// <summary>
    /// Fills or strokes <paramref name="text"/>, or adds it to the clip, as the style of <paramref name="paint"/> says.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="origin">The top-left corner of the text.</param>
    /// <param name="paint">The paint the text is drawn with.</param>
    public void DrawText(PdfTextLayout text, in PdfPoint origin, PdfPaint paint)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        text.Draw(_processor, PdfMatrix.CreateTranslation(origin.X, origin.Y), paint);
    }

    /// <summary>
    /// Paints <paramref name="shading"/> wherever the clip allows, within its bounding box.
    /// </summary>
    /// <param name="shading">The shading.</param>
    /// <param name="paint">The paint the shading is drawn with, in the color space of <paramref name="shading"/>.</param>
    public void DrawShading(PdfShading shading, PdfPaint paint) => _processor.Process(new DrawShadingCommand(shading, paint));

    /// <summary>
    /// Draws <paramref name="recording"/>, inside a save and restore.
    /// </summary>
    /// <param name="recording">The recorded commands.</param>
    public void DrawRecording(PdfCommandRecorder recording) => _processor.Process(new DrawGroupCommand(recording));

    /// <summary>
    /// Draws <paramref name="recording"/> as one object, inside a save and restore: its content is composited first, then
    /// drawn with <paramref name="paint"/>.
    /// </summary>
    /// <param name="recording">The recorded commands.</param>
    /// <param name="paint">The paint the layer is drawn with, whose color is not used.</param>
    /// <param name="group">
    /// How the content is composited; <see langword="null"/> for an isolated group in the color space it is drawn on.
    /// </param>
    public void DrawLayer(PdfCommandRecorder recording, PdfPaint paint, PdfTransparencyGroupContext? group = null)
    {
        PdfGroup layerGroup = new(
            isRoot: false,
            PdfMatrix.Identity,
            resources: null,
            group ?? DefaultLayerGroup,
            bounds: null,
            uncolored: false);

        _processor.Process(new DrawGroupCommand(recording, layerGroup, paint, backdropPaint: null));
    }

    /// <summary>
    /// Masks what is drawn next with <paramref name="recording"/>, until <see cref="ClearSoftMask"/> or the matching
    /// <see cref="Restore"/>. The mask stays where the current matrix places it and replaces the one set before.
    /// </summary>
    /// <param name="recording">The recorded commands of the mask.</param>
    /// <param name="bounds">The area of the mask, outside which nothing is drawn.</param>
    /// <param name="subtype">
    /// Whether the mask is the alpha of <paramref name="recording"/> or its luminosity over black.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="subtype"/> is neither alpha nor luminosity.</exception>
    public void SetSoftMask(PdfCommandRecorder recording, in PdfRectangle bounds, PdfSoftMaskSubtype subtype)
    {
        PdfGroup maskGroup = new(
            isRoot: false,
            PdfMatrix.Identity,
            resources: null,
            SoftMaskGroup,
            bounds,
            uncolored: false);

        PdfSoftMaskSource mask = new(
            subtype,
            recording,
            maskGroup,
            SoftMaskGroup,
            bounds,
            GetSoftMaskBackdrop(subtype),
            transferFunction: null);

        _processor.Process(new SetSoftMaskCommand(mask));
    }

    /// <summary>
    /// Removes the soft mask.
    /// </summary>
    public void ClearSoftMask() => _processor.Process(ClearSoftMaskCommand.Instance);

    private static PdfPaint? GetSoftMaskBackdrop(PdfSoftMaskSubtype subtype)
    {
        return subtype switch
        {
            PdfSoftMaskSubtype.Alpha => null,
            PdfSoftMaskSubtype.Luminosity => new PdfPaint(PdfPaintStyle.Fill),
            _ => throw new ArgumentOutOfRangeException(nameof(subtype), subtype, "The mask must be alpha or luminosity.")
        };
    }

    private PdfMemoryBlockStream CopyToMemory(Stream data)
    {
        int initialLength = 0;

        if (data.CanSeek)
        {
            initialLength = (int)Math.Min(data.Length - data.Position, int.MaxValue);
        }

        using PdfMemoryBlockWriter writer = new(_resources.MemoryPool, initialLength, (int)PdfMemoryCategory.ImageStreams);
        writer.ReadFrom(data, observer: null);

        return new PdfMemoryBlockStream(writer.Detach());
    }
}
