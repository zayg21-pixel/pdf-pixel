using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Snap.Imaging;
using System;

namespace PdfPixel.Snap.Rasterization;

public static partial class PdfSnapGrid
{
    /// <summary>
    /// Returns the pixels whose centers lie in an image's <paramref name="footprint"/>, at least one per axis, or
    /// <see langword="null"/> when the transformation turns or skews it.
    /// </summary>
    internal static PdfIntegerRectangle? GetImagePixels(in PdfRectangle footprint, in PdfMatrix deviceMatrix)
    {
        PdfSize tolerance = GetTolerance(GetTermMagnitudes(footprint, deviceMatrix));
        PdfRectangle? deviceRectangle = MapAxisAligned(footprint, deviceMatrix, tolerance);

        if (deviceRectangle != null)
        {
            return GetCenteredPixels(deviceRectangle.Value, tolerance);
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Returns whether the unit square <paramref name="unitToDevice"/> maps keeps its axes along the device's, neither
    /// skewed nor turned by a quarter, within the float error of its scale.
    /// </summary>
    internal static bool IsUnturned(in PdfMatrix unitToDevice)
    {
        float tolerance = GetTolerance(Math.Abs(unitToDevice.ScaleX) + Math.Abs(unitToDevice.ScaleY));

        return Math.Abs(unitToDevice.SkewX) <= tolerance && Math.Abs(unitToDevice.SkewY) <= tolerance;
    }

    /// <summary>
    /// Replaces the content of <paramref name="edges"/> with the device outline of an image footprint, at least one
    /// pixel thick across each of its axes: a thinner footprint is widened about its middle to one pixel.
    /// </summary>
    internal static void AddImageFootprint(SnapEdgeList edges, in PdfRectangle footprint, in PdfMatrix deviceMatrix)
    {
        PdfSize axisLengths = deviceMatrix.GetAxisLengths();
        float area = Math.Abs(deviceMatrix.Determinant) * footprint.Width * footprint.Height;
        float halfWidth = footprint.Width * GetWideningScale(area, axisLengths.Height * footprint.Height) * 0.5f;
        float halfHeight = footprint.Height * GetWideningScale(area, axisLengths.Width * footprint.Width) * 0.5f;
        PdfRectangle widened = new(footprint.MidX - halfWidth, footprint.MidY - halfHeight, footprint.MidX + halfWidth, footprint.MidY + halfHeight);

        AddImageOutline(edges, widened, deviceMatrix);
    }

    /// <summary>
    /// Replaces the content of <paramref name="edges"/> with the exact device outline of <paramref name="footprint"/>.
    /// </summary>
    internal static void AddImageOutline(SnapEdgeList edges, in PdfRectangle footprint, in PdfMatrix deviceMatrix)
    {
        edges.Clear();
        edges.AddQuadrilateral(deviceMatrix.MapQuadrilateral(footprint));
    }

    /// <summary>
    /// Returns the grid an axis-aligned image is sized to: one sample per pixel of <paramref name="pixels"/>, each
    /// centered where its pixel's center lands on the image.
    /// </summary>
    internal static SnapImageGrid GetAlignedImageGrid(in PdfIntegerSize sampleSize, in PdfIntegerRectangle pixels, in PdfMatrix unitToDevice)
    {
        int firstColumn = (unitToDevice.ScaleX < 0) ? pixels.Right - 1 : pixels.Left;
        int firstRow = (unitToDevice.ScaleY < 0) ? pixels.Bottom - 1 : pixels.Top;
        PdfImageRowAxisMapping horizontal = GetAlignedAxisMapping(sampleSize.Width, pixels.Width, firstColumn, unitToDevice.TranslateX, unitToDevice.ScaleX);
        PdfImageRowAxisMapping vertical = GetAlignedAxisMapping(sampleSize.Height, pixels.Height, firstRow, unitToDevice.TranslateY, unitToDevice.ScaleY);
        PdfMatrix deviceToGrid = PdfMatrix.CreateTranslation(-(firstColumn + 0.5f), -(firstRow + 0.5f))
            .PostConcat(PdfMatrix.CreateScale(Math.Sign(unitToDevice.ScaleX), Math.Sign(unitToDevice.ScaleY)))
            .PostConcat(PdfMatrix.CreateTranslation(0.5f, 0.5f));

        return new SnapImageGrid(horizontal, vertical, deviceToGrid);
    }

    /// <summary>
    /// Returns the grid a turned or skewed image is resized to: as many samples per axis as the axis spans device
    /// pixels, over the part of the image <paramref name="pixels"/> reaches.
    /// </summary>
    internal static SnapImageGrid GetResizedImageGrid(in PdfIntegerSize sampleSize, in PdfIntegerRectangle pixels, in PdfMatrix unitToDevice)
    {
        PdfMatrix deviceToUnit = unitToDevice.Invert();
        PdfIntegerSize resizedSize = GetResizedSize(unitToDevice);
        int width = resizedSize.Width;
        int height = resizedSize.Height;
        PdfRectangle unitRegion = deviceToUnit.MapRect(pixels.ToRectangle());
        int columnStart = Math.Max(0, Math.Min(width - 1, (int)Math.Floor(unitRegion.Left * width)));
        int columnEnd = Math.Max(columnStart + 1, Math.Min(width, (int)Math.Ceiling(unitRegion.Right * width)));
        int rowStart = Math.Max(0, Math.Min(height - 1, (int)Math.Floor(unitRegion.Top * height)));
        int rowEnd = Math.Max(rowStart + 1, Math.Min(height, (int)Math.Ceiling(unitRegion.Bottom * height)));
        float columnStep = sampleSize.Width / (float)width;
        float rowStep = sampleSize.Height / (float)height;
        PdfImageRowAxisMapping horizontal = new(sampleSize.Width, columnEnd - columnStart, (columnStart + 0.5f) * columnStep, columnStep);
        PdfImageRowAxisMapping vertical = new(sampleSize.Height, rowEnd - rowStart, (rowStart + 0.5f) * rowStep, rowStep);
        PdfMatrix deviceToGrid = deviceToUnit
            .PostConcat(PdfMatrix.CreateScale(width, height))
            .PostConcat(PdfMatrix.CreateTranslation(-columnStart, -rowStart));

        return new SnapImageGrid(horizontal, vertical, deviceToGrid);
    }

    /// <summary>
    /// Returns the size a turned or skewed image is resized to: as many samples per axis as the axis spans device
    /// pixels.
    /// </summary>
    internal static PdfIntegerSize GetResizedSize(in PdfMatrix unitToDevice)
    {
        PdfSize axisLengths = unitToDevice.GetAxisLengths();
        int width = Math.Max(1, (int)Math.Round(axisLengths.Width));
        int height = Math.Max(1, (int)Math.Round(axisLengths.Height));

        return new PdfIntegerSize(width, height);
    }

    private static float GetSamplePosition(int sampleCount, int pixel, float translate, float scale)
        => sampleCount * (pixel + 0.5f - translate) / scale;

    /// <summary>
    /// Returns the mapping of <paramref name="pixelCount"/> pixels of an axis-aligned image's axis onto its
    /// <paramref name="sampleCount"/> samples, from <paramref name="firstPixel"/>, the pixel nearest the first sample.
    /// </summary>
    private static PdfImageRowAxisMapping GetAlignedAxisMapping(int sampleCount, int pixelCount, int firstPixel, float translate, float scale)
        => new(sampleCount, pixelCount, GetSamplePosition(sampleCount, firstPixel, translate, scale), sampleCount / Math.Abs(scale));

    /// <summary>
    /// Returns the factor that widens one axis of a footprint of <paramref name="area"/> to one pixel across, the
    /// other axis being <paramref name="otherAxisLength"/> long; 1 when it is a pixel or more across, or has no area.
    /// </summary>
    private static float GetWideningScale(float area, float otherAxisLength)
    {
        if (area > 0 && area < otherAxisLength)
        {
            return otherAxisLength / area;
        }
        else
        {
            return 1;
        }
    }
}
