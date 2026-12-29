using Microsoft.Maui.Graphics;
using PdfPixel.Color;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Mvvm;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Thumbnails;
using PdfPixel.Snap.Rasterization;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.PdfPanel.Maui.Drawing;

/// <summary>
/// Draws the background and the visible pages of a panel: for each page its shadow, the paper, the thumbnail
/// placeholder and the content tiles.
/// </summary>
internal sealed class MauiPanelPages : IDrawable
{
    /// <summary>
    /// Distance from the page's edge to the end of its shadow, in host units.
    /// </summary>
    private const float ShadowBlurRadius = 9f;

    private const float ShadowOpacity = 0.6f;

    /// <summary>
    /// Opacities of the rings the shadow is made of, from the page's edge outwards: a blurred edge.
    /// </summary>
    private static readonly float[] ShadowProfile = [0.426f, 0.287f, 0.174f, 0.095f, 0.046f, 0.02f, 0.007f, 0.002f];

    private readonly Dictionary<int, PdfPanelThumbnailRequest> _placeholders = [];
    private readonly MauiRasterTargetFactory _targetFactory;

    private PdfPanelContext? _context;
    private PdfPanelConfiguration _configuration = PdfPanelConfiguration.Default;
    private float _hostScale = 1;

    /// <summary>
    /// Initializes the pages, whose placeholders are drawn on targets of <paramref name="targetFactory"/>.
    /// </summary>
    public MauiPanelPages(MauiRasterTargetFactory targetFactory) => _targetFactory = targetFactory;

    /// <summary>
    /// Raised after each drawing.
    /// </summary>
    public event EventHandler? Drawn;

    /// <summary>
    /// Sets what is drawn from now on: the pages of the last frame of <paramref name="context"/>, or the background
    /// alone when it is <see langword="null"/>.
    /// </summary>
    /// <param name="context">The context whose pages are drawn.</param>
    /// <param name="hostScale">Scale from host units to device pixels.</param>
    /// <param name="configuration">Settings the pages are drawn with.</param>
    public void Update(PdfPanelContext? context, float hostScale, PdfPanelConfiguration configuration)
    {
        _context = context;
        _hostScale = hostScale;
        _configuration = configuration;

        if (context != null)
        {
            UpdatePlaceholders(context, configuration.ThumbnailPlaceholderMode);
        }
    }

    /// <summary>
    /// Releases the pages, leaving the background alone.
    /// </summary>
    public void Clear()
    {
        foreach (PdfPanelThumbnailRequest request in _placeholders.Values)
        {
            request.Dispose();
        }

        _placeholders.Clear();
        _context = null;
    }

    /// <inheritdoc />
    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.FillColor = ToMauiColor(_configuration.PanelBackgroundColor);
        canvas.FillRectangle(dirtyRect);

        if (_context?.Frame != null)
        {
            canvas.SaveState();
            canvas.Scale(1 / _hostScale, 1 / _hostScale);

            foreach (PdfPanelFramePage framePage in _context.Frame.Pages)
            {
                DrawPage(canvas, _context, framePage);
            }

            canvas.RestoreState();
        }

        Drawn?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Requests the placeholders of the visible pages that are not requested whole and releases those of the pages that
    /// left, or all of them when <paramref name="placeholderMode"/> shows none.
    /// </summary>
    private void UpdatePlaceholders(PdfPanelContext context, PdfPanelThumbnailPlaceholderMode placeholderMode)
    {
        HashSet<int> visiblePageNumbers = [];

        if (context.Frame != null && placeholderMode != PdfPanelThumbnailPlaceholderMode.None)
        {
            foreach (PdfPanelFramePage framePage in context.Frame.Pages)
            {
                int visiblePageNumber = framePage.Page.PageNumber;
                visiblePageNumbers.Add(visiblePageNumber);

                if (!framePage.IsRequestedWhole && !_placeholders.ContainsKey(visiblePageNumber))
                {
                    _placeholders.Add(visiblePageNumber, context.Thumbnails.Request(visiblePageNumber, _targetFactory));
                }
            }
        }

        foreach (int pageNumber in _placeholders.Keys.Where(pageNumber => !visiblePageNumbers.Contains(pageNumber)).ToList())
        {
            _placeholders[pageNumber].Dispose();
            _placeholders.Remove(pageNumber);
        }
    }

    /// <summary>
    /// Draws a page on a canvas of device pixels, moved and rotated to the page: content coordinates are only scaled.
    /// </summary>
    private void DrawPage(ICanvas canvas, PdfPanelContext context, in PdfPanelFramePage framePage)
    {
        float scale = framePage.Frame.Scale;
        PdfRectangle pageBounds = PdfRectangle.FromLocationAndSize(0, 0, framePage.Page.Size.Width, framePage.Page.Size.Height);
        RectF pageRect = ToDeviceRect(PdfSnapGrid.SnapToWholeDevicePixels(pageBounds, framePage.ContentToPanel), scale);
        float radius = Math.Max(0, Math.Min(_configuration.PageCornerRadius * scale, Math.Min(pageRect.Width, pageRect.Height) / 2));

        canvas.SaveState();
        canvas.Translate(framePage.ContentToPanel.TranslateX, framePage.ContentToPanel.TranslateY);
        canvas.Rotate(framePage.Rotation);

        DrawShadow(canvas, pageRect, radius);
        ClipPage(canvas, pageRect, radius);

        canvas.FillColor = Colors.White;
        canvas.FillRectangle(pageRect);

        if (_placeholders.TryGetValue(framePage.Page.PageNumber, out PdfPanelThumbnailRequest? placeholder)
            && placeholder.Target is MauiRasterTarget thumbnail
            && placeholder.Size != null)
        {
            thumbnail.Draw(canvas, placeholder.Size.Value.Width, placeholder.Size.Value.Height, pageRect);
        }

        foreach (PdfPanelTile tile in context.Tiles.GetTiles(framePage))
        {
            if (tile.Target is MauiRasterTarget target)
            {
                target.Draw(canvas, target.Width, target.Height, ToDeviceRect(tile.Destination, scale));
            }
        }

        canvas.RestoreState();
    }

    private void DrawShadow(ICanvas canvas, RectF pageRect, float radius)
    {
        float ringWidth = ShadowBlurRadius * _hostScale / ShadowProfile.Length;
        canvas.StrokeSize = ringWidth;

        for (int index = 0; index < ShadowProfile.Length; index++)
        {
            float distance = (index + 0.5f) * ringWidth;

            canvas.StrokeColor = Colors.Gray.WithAlpha(ShadowOpacity * ShadowProfile[index]);
            canvas.DrawRoundedRectangle(pageRect.Inflate(distance, distance), radius + distance);
        }
    }

    private static void ClipPage(ICanvas canvas, RectF pageRect, float radius)
    {
        if (radius > 0)
        {
            using PathF outline = new();
            outline.AppendRoundedRectangle(pageRect, radius);
            canvas.ClipPath(outline);
        }
        else
        {
            canvas.ClipRectangle(pageRect);
        }
    }

    private static RectF ToDeviceRect(in PdfRectangle rectangle, float scale)
        => RectF.FromLTRB(rectangle.Left * scale, rectangle.Top * scale, rectangle.Right * scale, rectangle.Bottom * scale);

    private static Microsoft.Maui.Graphics.Color ToMauiColor(in PdfColor color)
    {
        ReadOnlySpan<float> components = color.Components.Span;

        return new Microsoft.Maui.Graphics.Color(components[0], components[1], components[2]);
    }
}
