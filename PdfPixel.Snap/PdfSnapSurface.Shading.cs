using PdfPixel.Color;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.Shading;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Shading;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
    /// <summary>
    /// Paints <paramref name="gradient"/> wherever the current clip allows.
    /// </summary>
    /// <param name="gradient">The gradient, in current user space.</param>
    /// <param name="paint">The paint the gradient's colors are converted and composited with.</param>
    public void DrawAxialGradient(PdfAxialGradient gradient, PdfPaint paint)
    {
        if (gradient == null)
        {
            throw new ArgumentNullException(nameof(gradient));
        }

        if (paint == null)
        {
            throw new ArgumentNullException(nameof(paint));
        }

        PrepareTextObjectDraw(paint);
        PaintAxialGradient(gradient, paint, bounds: null);
    }

    /// <summary>
    /// Paints <paramref name="gradient"/> wherever the current clip allows.
    /// </summary>
    /// <param name="gradient">The gradient, in current user space.</param>
    /// <param name="paint">The paint the gradient's colors are converted and composited with.</param>
    public void DrawRadialGradient(PdfRadialGradient gradient, PdfPaint paint)
    {
        if (gradient == null)
        {
            throw new ArgumentNullException(nameof(gradient));
        }

        if (paint == null)
        {
            throw new ArgumentNullException(nameof(paint));
        }

        PrepareTextObjectDraw(paint);
        PaintRadialGradient(gradient, paint, bounds: null);
    }

    /// <summary>
    /// Paints the Gouraud-shaded triangles of <paramref name="vertices"/>.
    /// </summary>
    /// <param name="vertices">The triangles, in current user space.</param>
    /// <param name="paint">The paint the vertex colors are converted and composited with.</param>
    public void DrawVertices(PdfVertices vertices, PdfPaint paint)
    {
        if (vertices == null)
        {
            throw new ArgumentNullException(nameof(vertices));
        }

        if (paint == null)
        {
            throw new ArgumentNullException(nameof(paint));
        }

        PrepareTextObjectDraw(paint);

        if (!paint.ColorSpace.PaintsNothing)
        {
            PaintVertices(vertices, paint);
        }
    }

    /// <summary>
    /// Draws a shading evaluated per pixel from its definition (ISO 32000-2 8.7.4.5); shadings are never antialiased:
    /// mesh triangles paint the pixels they touch, function grids and the BBox (Table 77) paint by pixel centers.
    /// </summary>
    private void DrawShading(PdfShadingContent content, PdfPaint paint)
    {
        if (IsEmpty)
        {
            return;
        }

        PrepareTextObjectDraw(paint);

        if (paint.ColorSpace.PaintsNothing)
        {
            // Painting in the color space has no effect (ISO 32000-2 8.6.6.4).
        }
        else if (content.Axial != null)
        {
            PaintAxialGradient(content.Axial, paint, content.GetBounds());
        }
        else if (content.Radial != null)
        {
            PaintRadialGradient(content.Radial, paint, content.GetBounds());
        }
        else if (content.Mesh != null)
        {
            PaintVertices(content.Mesh, paint);
        }
        else if (content.Function != null)
        {
            PaintFunctionShading(content.Function, _state.Target.GetConverter(paint, _state.DeviceColorMapping), paint);
        }
    }

    /// <summary>
    /// Paints an axial gradient within <paramref name="bounds"/>, or wherever the clip allows when it has none.
    /// </summary>
    private void PaintAxialGradient(PdfAxialGradient axial, PdfPaint paint, PdfRectangle? bounds)
    {
        float deviceLength = SnapShadingGeometry.GetAxialDeviceLength(axial, _state.DeviceMatrix);
        SnapColorConverter converter = _state.Target.GetConverter(paint, _state.DeviceColorMapping);
        using SnapGradientRamp ramp = new(axial.Colors, axial.ComponentCount, axial.Positions, deviceLength, converter, ComponentCount, Scratch.MemoryPool);

        PaintParametricShading(ramp, paint, bounds, (in PdfPoint point) => SnapShadingGeometry.GetAxialParameter(axial, point));
    }

    /// <summary>
    /// Paints a radial gradient within <paramref name="bounds"/>, or wherever the clip allows when it has none.
    /// </summary>
    private void PaintRadialGradient(PdfRadialGradient radial, PdfPaint paint, PdfRectangle? bounds)
    {
        float deviceLength = SnapShadingGeometry.GetRadialDeviceLength(radial, _state.DeviceMatrix);
        SnapColorConverter converter = _state.Target.GetConverter(paint, _state.DeviceColorMapping);
        using SnapGradientRamp ramp = new(radial.Colors, radial.ComponentCount, radial.Positions, deviceLength, converter, ComponentCount, Scratch.MemoryPool);

        PaintParametricShading(ramp, paint, bounds, (in PdfPoint point) => SnapShadingGeometry.GetRadialParameter(radial, point));
    }

    private void PaintParametricShading(SnapGradientRamp ramp, PdfPaint paint, PdfRectangle? bounds, SnapShadingParameter getParameter)
    {
        ulong keptComponents = GetKeptComponents(paint, _state.Target.GetConverter(paint, _state.DeviceColorMapping));
        SnapParametricShadingPainter painter = new(this, ramp, getParameter, _state.DeviceMatrix.Invert(), paint, keptComponents);

        if (bounds != null)
        {
            PdfPathBuilder builder = new();
            builder.AddRect(bounds.Value);

            DrawShape(builder.ToPath(), snapsRectangle: !IsType3GlyphContent(), areaCoverage: false, painter);
        }
        else
        {
            PdfIntegerRectangle limits = GetDrawLimits();
            Draw(new SnapRectangleSource(Rasterizer, limits, limits), painter);
        }
    }

    /// <summary>
    /// Paints a mesh of Gouraud-shaded triangles: each claims the pixels it touches, and the gathered colors are painted
    /// once per pixel, so shared edges show no seam.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void PaintVertices(PdfVertices mesh, PdfPaint paint)
    {
        int triangleCount = (mesh.Indices != null) ? mesh.Indices.Length / 3 : mesh.Positions.Length / 3;

        if (triangleCount == 0)
        {
            return;
        }

        SnapColorConverter converter = _state.Target.GetConverter(paint, _state.DeviceColorMapping);
        PdfMatrix deviceMatrix = _state.DeviceMatrix;
        int vertexCount = mesh.Positions.Length;
        using PdfMemoryBlock positionsBlock = Scratch.MemoryPool.Rent(vertexCount * Unsafe.SizeOf<PdfPoint>(), (int)PdfSnapMemoryCategory.Shadings);
        Span<PdfPoint> devicePositions = MemoryMarshal.Cast<byte, PdfPoint>(positionsBlock.Memory.Span);
        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;

        for (int index = 0; index < devicePositions.Length; index++)
        {
            PdfPoint position = deviceMatrix.MapPoint(mesh.Positions[index]);
            devicePositions[index] = position;
            minX = Math.Min(minX, position.X);
            minY = Math.Min(minY, position.Y);
            maxX = Math.Max(maxX, position.X);
            maxY = Math.Max(maxY, position.Y);
        }

        PdfIntegerRectangle meshBounds = PdfIntegerRectangle.Intersect(PdfSnapGrid.GetTouchedPixels(new PdfRectangle(minX, minY, maxX, maxY)), GetDrawLimits());

        if (meshBounds.Width <= 0 || meshBounds.Height <= 0)
        {
            return;
        }

        using SnapMeshRows rows = new(mesh, positionsBlock.Memory, meshBounds, converter, ComponentCount, Scratch.MemoryPool);
        SnapMeshPainter painter = new(this, rows, paint, GetKeptComponents(paint, converter));
        Draw(new SnapRectangleSource(Rasterizer, meshBounds, GetDrawLimits()), painter);
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void PaintFunctionShading(PdfShadingImage image, SnapColorConverter converter, PdfPaint paint)
    {
        PdfImageSamples samples = image.Samples;

        if (samples.Format != PdfImageSampleFormat.Float)
        {
            ReportUnsupported(PdfCommandKind.DrawShading);
            return;
        }

        int width = samples.Width;
        int height = samples.Height;
        int sourceComponentCount = samples.Channels.Count;
        int componentCount = ComponentCount;
        using PdfMemoryBlock gridColorsBlock = Scratch.MemoryPool.Rent(width * height * componentCount * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);

        ref float gridColor = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, float>(gridColorsBlock.Memory.Span));

        for (int row = 0; row < height; row++)
        {
            ref float rowValue = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, float>(samples.GetRow(row)));

            for (int column = 0; column < width; column++)
            {
                converter.Convert(ref rowValue, ref gridColor);
                rowValue = ref Unsafe.Add(ref rowValue, sourceComponentCount);
                gridColor = ref Unsafe.Add(ref gridColor, componentCount);
            }
        }

        // The sampled grid is drawn like an image: the pixels whose centres it covers.
        PdfMatrix placement = _state.DeviceMatrix.PreConcat(image.Matrix);
        PdfRectangle gridFootprint = new(0, 0, width, height);
        PdfIntegerRectangle? pixels = PdfSnapGrid.GetImagePixels(gridFootprint, placement);

        SnapFunctionShadingPainter painter = new(this, gridColorsBlock.Memory, width, height, placement.Invert(), paint, GetKeptComponents(paint, converter));

        if (pixels != null)
        {
            Draw(new SnapRectangleSource(Rasterizer, pixels.Value, GetDrawLimits()), painter);
        }
        else
        {
            SnapEdgeList edges = Rasterizer.StartOutline();
            PdfSnapGrid.AddImageFootprint(edges, gridFootprint, placement);
            Draw(new SnapOutlineSource(Rasterizer, edges, PdfPathFillType.Winding, areaCoverage: false, GetDrawLimits()), painter);
        }
    }
}
