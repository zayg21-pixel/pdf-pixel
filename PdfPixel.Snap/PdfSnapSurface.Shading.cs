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
    private const int TriangleEdgeCount = 3;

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
        PaintVertices(vertices, paint);
    }

    /// <summary>
    /// Draws a shading evaluated per pixel from its definition (ISO 32000-2 8.7.4.5); meshes and function grids paint by
    /// pixel centers, and the BBox clips like any clip (Table 77).
    /// </summary>
    private void DrawShading(PdfShadingContent content, PdfPaint paint)
    {
        if (IsEmpty)
        {
            return;
        }

        PrepareTextObjectDraw(paint);

        if (content.Axial != null)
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
            PaintFunctionShading(content.Function, _state.Target.GetConverter(paint), paint);
        }
    }

    /// <summary>
    /// Paints an axial gradient within <paramref name="bounds"/>, or wherever the clip allows when it has none.
    /// </summary>
    private void PaintAxialGradient(PdfAxialGradient axial, PdfPaint paint, PdfRectangle? bounds)
    {
        float deviceLength = SnapShadingGeometry.GetAxialDeviceLength(axial, _state.DeviceMatrix);
        using SnapGradientRamp ramp = new(axial.Colors, axial.ComponentCount, axial.Positions, deviceLength, _state.Target.GetConverter(paint), ComponentCount, Scratch.MemoryPool);

        PaintParametricShading(ramp, paint, bounds, (in PdfPoint point) => SnapShadingGeometry.GetAxialParameter(axial, point));
    }

    /// <summary>
    /// Paints a radial gradient within <paramref name="bounds"/>, or wherever the clip allows when it has none.
    /// </summary>
    private void PaintRadialGradient(PdfRadialGradient radial, PdfPaint paint, PdfRectangle? bounds)
    {
        float deviceLength = SnapShadingGeometry.GetRadialDeviceLength(radial, _state.DeviceMatrix);
        using SnapGradientRamp ramp = new(radial.Colors, radial.ComponentCount, radial.Positions, deviceLength, _state.Target.GetConverter(paint), ComponentCount, Scratch.MemoryPool);

        PaintParametricShading(ramp, paint, bounds, (in PdfPoint point) => SnapShadingGeometry.GetRadialParameter(radial, point));
    }

    private void PaintParametricShading(SnapGradientRamp ramp, PdfPaint paint, PdfRectangle? bounds, SnapShadingParameter getParameter)
    {
        SnapParametricShadingPainter painter = new(this, ramp, getParameter, _state.DeviceMatrix.Invert(), paint);

        if (bounds != null)
        {
            PdfPathBuilder builder = new();
            builder.AddRect(bounds.Value);

            DrawShape(builder.ToPath(), snapsRectangle: !IsType3GlyphContent(), painter);
        }
        else
        {
            Draw(GetDrawLimits(), painter);
        }
    }

    /// <summary>
    /// Paints a mesh of Gouraud-shaded triangles: each claims the pixel centers it contains, and the gathered colors are
    /// painted once per pixel, so shared edges show no seam.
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

        SnapColorConverter converter = _state.Target.GetConverter(paint);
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

        PdfIntegerRectangle meshBounds = PdfIntegerRectangle.Intersect(PdfSnapGrid.RoundOut(new PdfRectangle(minX, minY, maxX, maxY)), GetDrawLimits());

        if (meshBounds.Width <= 0 || meshBounds.Height <= 0)
        {
            return;
        }

        int pixelCount = meshBounds.Width * meshBounds.Height;
        using PdfMemoryBlock colorsBlock = Scratch.MemoryPool.Rent(pixelCount * ComponentCount * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);
        using PdfMemoryBlock hasColorBlock = Scratch.MemoryPool.Rent(pixelCount * sizeof(bool), (int)PdfSnapMemoryCategory.Shadings);
        using PdfMemoryBlock componentsBlock = Scratch.MemoryPool.Rent(mesh.ComponentCount * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);
        using PdfMemoryBlock workingBlock = Scratch.MemoryPool.Rent(SnapRasterizer.GetWorkingLength(TriangleEdgeCount, meshBounds, areaCoverage: false), (int)PdfSnapMemoryCategory.Rasterization);
        using SnapEdgeList edges = new(Scratch.MemoryPool);
        colorsBlock.Memory.Span.Clear();
        hasColorBlock.Memory.Span.Clear();

        for (int triangle = 0; triangle < triangleCount; triangle++)
        {
            GetTriangle(mesh, triangle, out int first, out int second, out int third);
            ShadeTriangle(edges, workingBlock.Memory, devicePositions, mesh, first, second, third, meshBounds, converter, componentsBlock.Memory, colorsBlock.Memory, hasColorBlock.Memory);
        }

        SnapMeshPainter painter = new(this, colorsBlock.Memory, hasColorBlock.Memory, meshBounds, paint);
        Draw(meshBounds, painter);
    }

    private static void GetTriangle(PdfVertices mesh, int triangle, out int first, out int second, out int third)
    {
        int start = triangle * 3;

        if (mesh.Indices != null)
        {
            first = mesh.Indices[start];
            second = mesh.Indices[start + 1];
            third = mesh.Indices[start + 2];
        }
        else
        {
            first = start;
            second = start + 1;
            third = start + 2;
        }
    }

    private void ShadeTriangle(
        SnapEdgeList edges,
        in Memory<byte> working,
        in ReadOnlySpan<PdfPoint> positions,
        PdfVertices mesh,
        int first,
        int second,
        int third,
        in PdfIntegerRectangle meshBounds,
        SnapColorConverter converter,
        in Memory<byte> components,
        in Memory<byte> colors,
        in Memory<byte> hasColor)
    {
        PdfPoint point0 = positions[first];
        PdfPoint point1 = positions[second];
        PdfPoint point2 = positions[third];
        float doubleArea = ((point1.X - point0.X) * (point2.Y - point0.Y)) - ((point2.X - point0.X) * (point1.Y - point0.Y));

        if (Math.Abs(doubleArea) <= 1e-12f)
        {
            return;
        }

        edges.Clear();
        edges.AddLine(point0, point1);
        edges.AddLine(point1, point2);
        edges.AddLine(point2, point0);

        SnapMeshTrianglePainter painter = new(
            converter,
            point0,
            point1,
            point2,
            mesh.Colors.AsMemory(first * mesh.ComponentCount, mesh.ComponentCount),
            mesh.Colors.AsMemory(second * mesh.ComponentCount, mesh.ComponentCount),
            mesh.Colors.AsMemory(third * mesh.ComponentCount, mesh.ComponentCount),
            doubleArea,
            components,
            meshBounds,
            ComponentCount,
            colors,
            hasColor);
        SnapShapeRowSink<SnapMeshTrianglePainter> sink = new(painter, Scratch);

        Rasterizer.Rasterize(edges, PdfPathFillType.Winding, areaCoverage: false, meshBounds, working, ref sink);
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

        SnapFunctionShadingPainter painter = new(this, gridColorsBlock.Memory, width, height, placement.Invert(), paint);

        if (pixels != null)
        {
            Draw(pixels.Value, painter);
        }
        else
        {
            using SnapEdgeList edges = new(Scratch.MemoryPool);
            PdfSnapGrid.AddImageFootprint(edges, gridFootprint, placement);
            Draw(edges, PdfPathFillType.Winding, areaCoverage: false, painter);
        }
    }
}
