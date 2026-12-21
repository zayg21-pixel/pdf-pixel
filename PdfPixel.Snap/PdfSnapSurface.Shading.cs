using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Pattern;
using PdfPixel.Shading;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Shading;
using PdfPixel.Snap.Transparency;
using System;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
    /// <summary>
    /// Paints a shading wherever the clip allows (ISO 32000-2 8.7.4.5): the sh operator, with no background.
    /// </summary>
    private void DrawShading(DrawShadingCommand command, PdfPaint paint)
    {
        if (IsEmpty)
        {
            return;
        }

        PdfShading shading = command.Shading;
        PdfIntegerRectangle limits = GetDrawLimits();

        if (shading.Bounds != null)
        {
            PdfRectangle deviceBounds = _state.DeviceMatrix.MapRect(shading.Bounds.Value);
            limits = PdfIntegerRectangle.Intersect(limits, PdfSnapGrid.GetTouchedPixels(deviceBounds));
        }

        if (limits.Width > 0 && limits.Height > 0)
        {
            DrawShadingWith(new SnapRectangleGeometry(this, limits), shading, _state.DeviceMatrix, background: null, paint);
        }
    }

    /// <summary>
    /// Draws <paramref name="geometry"/> with the shading of <paramref name="pattern"/> as its source, over the shading's
    /// background, placed in the content space of the host painting it (ISO 32000-2 8.7.4).
    /// </summary>
    private void DrawShadingPatternWithPaint<TGeometry>(TGeometry geometry, PdfPaint paint, PdfShadingPattern pattern)
        where TGeometry : ISnapGeometry
    {
        DrawShadingWith(geometry, pattern.Shading, _state.Host.PatternBase.PreConcat(pattern.Matrix), pattern.Shading.Background, paint);
    }

    /// <summary>
    /// Draws <paramref name="geometry"/> with <paramref name="shading"/>, placed on the device by
    /// <paramref name="shadingToDevice"/>, over <paramref name="background"/> when it has one, its colors converted
    /// and composited with <paramref name="paint"/>.
    /// </summary>
    private void DrawShadingWith<TGeometry>(
        TGeometry geometry,
        PdfShading shading,
        in PdfMatrix shadingToDevice,
        PdfColor? background,
        PdfPaint paint)
        where TGeometry : ISnapGeometry
    {
        PdfIntegerRectangle bounds = GetShadingBounds(geometry, shading, shadingToDevice, background);

        if (IsNoneColorSpace(shading.ColorSpace))
        {
            // Painting in the color space has no effect (ISO 32000-2 8.6.6.4).
        }
        else if (bounds.Width > 0 && bounds.Height > 0)
        {
            PaintShading(geometry, bounds, shading, shadingToDevice, background, paint);
        }
    }

    /// <summary>
    /// Returns the pixels of <paramref name="geometry"/> within the draw limits that <paramref name="shading"/>,
    /// placed on the device by <paramref name="shadingToDevice"/>, can paint: those its bounding box touches when it has
    /// a background, otherwise those its bounds touch, all of them when it has neither.
    /// </summary>
    private PdfIntegerRectangle GetShadingBounds<TGeometry>(TGeometry geometry, PdfShading shading, in PdfMatrix shadingToDevice, PdfColor? background)
        where TGeometry : ISnapGeometry
    {
        PdfIntegerRectangle bounds = PdfIntegerRectangle.Intersect(GetDrawLimits(), geometry.Bounds);
        PdfRectangle? paintedArea = shading.Bounds;

        if (background != null)
        {
            paintedArea = shading.BoundingBox;
        }

        if (paintedArea != null)
        {
            PdfRectangle deviceArea = shadingToDevice.MapRect(paintedArea.Value);
            bounds = PdfIntegerRectangle.Intersect(bounds, PdfSnapGrid.GetTouchedPixels(deviceArea));
        }

        return bounds;
    }

    /// <summary>
    /// Paints <paramref name="geometry"/> within <paramref name="bounds"/> with <paramref name="shading"/>, its colors
    /// converted and composited with <paramref name="paint"/>.
    /// </summary>
    private void PaintShading<TGeometry>(
        TGeometry geometry,
        in PdfIntegerRectangle bounds,
        PdfShading shading,
        in PdfMatrix shadingToDevice,
        PdfColor? background,
        PdfPaint paint)
        where TGeometry : ISnapGeometry
    {
        PdfColorSpaceConverter colorSpace = shading.ColorSpace;
        PdfPalette? palette = null;

        // The colors a mesh gives its corners in an Indexed color space are looked up in its palette before they are
        // interpolated, which happens in the base color space (ISO 32000-2 8.7.4.5.1).
        if (shading.Function == null && colorSpace is PdfIndexedColorSpaceConverter indexedColorSpace)
        {
            palette = indexedColorSpace.Palette;
            colorSpace = indexedColorSpace.BaseColorSpace;
        }

        PdfPaint shadingPaint = paint.WithColorSpace(colorSpace);
        SnapColorConverter converter = GetTargetConverter(shadingPaint);
        SnapElement element = new(shadingPaint, shadingPaint.Alpha, GetKeptComponents(shadingPaint, converter));
        SnapShadingBox? box = null;
        float[]? backgroundColor = null;

        if (shading.BoundingBox != null)
        {
            box = new SnapShadingBox(shading.BoundingBox.Value, shadingToDevice);
        }

        if (background != null)
        {
            SnapColorConverter backgroundConverter = converter;

            if (palette != null)
            {
                backgroundConverter = GetTargetConverter(paint.WithColorSpace(shading.ColorSpace));
            }

            backgroundColor = ConvertShadingColor(background.Value, backgroundConverter);
        }

        SnapShadingDraw<TGeometry> draw = new(this, geometry, bounds, box, backgroundColor, element);
        PdfShadingFunction? function = shading.Function;

        if (shading.Content is PdfAxialGradient axial && function != null)
        {
            PdfMatrix deviceToShading = shadingToDevice.Invert();
            float deviceLength = SnapShadingGeometry.GetAxialDeviceLength(axial, shadingToDevice);
            float filterWidth = SnapShadingGeometry.GetAxialFilterWidth(axial, deviceToShading);
            using SnapGradientRamp ramp = new(function, axial.Domain, deviceLength, shading.AntiAlias, filterWidth, converter, ComponentCount, Scratch.MemoryPool);
            SnapAxialParameter parameter = new(axial);

            draw.Paint(new SnapParametricSampler<SnapAxialParameter>(parameter, ramp, deviceToShading, filtersPerPixel: false, ComponentCount));
        }
        else if (shading.Content is PdfRadialGradient radial && function != null)
        {
            float deviceLength = SnapShadingGeometry.GetRadialDeviceLength(radial, shadingToDevice);
            using SnapGradientRamp ramp = new(function, radial.Domain, deviceLength, shading.AntiAlias, filterWidth: null, converter, ComponentCount, Scratch.MemoryPool);
            SnapRadialParameter parameter = new(radial);

            draw.Paint(new SnapParametricSampler<SnapRadialParameter>(parameter, ramp, shadingToDevice.Invert(), filtersPerPixel: shading.AntiAlias, ComponentCount));
        }
        else if (shading.Content is PdfFunctionDomain functionDomain && function != null)
        {
            PdfMatrix deviceToDomain = shadingToDevice.PreConcat(functionDomain.Matrix).Invert();
            int componentsLength = SnapFunctionSampler.GetComponentsLength(function, converter, bounds.Width);
            using PdfMemoryBlock components = Scratch.MemoryPool.Rent(componentsLength * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);

            draw.Paint(new SnapFunctionSampler(function, functionDomain.Domain, deviceToDomain, converter, shading.AntiAlias, ComponentCount, components));
        }
        else if (shading.Content is PdfTriangleMesh triangles)
        {
            using SnapMeshVertices vertices = SnapMeshVertices.FromTriangles(triangles, shadingToDevice, palette, Scratch.MemoryPool);
            DrawMesh(draw, vertices, shading, converter);
        }
        else if (shading.Content is PdfPatchMesh patches)
        {
            using SnapMeshVertices vertices = SnapPatchTessellator.Tessellate(patches, shadingToDevice, colorSpace.ComponentRanges, palette, Scratch.MemoryPool);
            DrawMesh(draw, vertices, shading, converter);
        }
    }

    /// <summary>
    /// Paints the triangles of <paramref name="vertices"/>: each claims the pixels it touches, and the gathered colors
    /// are painted once per pixel, so shared edges show no seam.
    /// </summary>
    private void DrawMesh<TGeometry>(in SnapShadingDraw<TGeometry> draw, SnapMeshVertices vertices, PdfShading shading, SnapColorConverter converter)
        where TGeometry : ISnapGeometry
    {
        PdfIntegerRectangle meshBounds = PdfIntegerRectangle.Empty;
        PdfRectangle? vertexBounds = vertices.GetBounds();

        if (vertexBounds != null)
        {
            PdfIntegerRectangle touched = PdfIntegerRectangle.Intersect(PdfSnapGrid.GetTouchedPixels(vertexBounds.Value), draw.Bounds);

            if (touched.Width > 0 && touched.Height > 0)
            {
                meshBounds = touched;
            }
        }

        SnapGradientRamp? ramp = null;

        if (vertices.ParameterRange != null && shading.Function != null)
        {
            ramp = new SnapGradientRamp(
                shading.Function,
                vertices.ParameterRange.Value,
                vertices.GetParameterDeviceLength(),
                shading.AntiAlias,
                filterWidth: null,
                converter,
                ComponentCount,
                Scratch.MemoryPool);
        }

        try
        {
            using SnapMeshRows rows = new(vertices, meshBounds, converter, ramp, shading.AntiAlias, ComponentCount, Scratch.MemoryPool);
            draw.Paint(new SnapMeshSampler(rows, ComponentCount));
        }
        finally
        {
            ramp?.Dispose();
        }
    }

    /// <summary>
    /// Returns <paramref name="color"/>, in the shading's color space, converted to the target's.
    /// </summary>
    private float[] ConvertShadingColor(in PdfColor color, SnapColorConverter converter)
    {
        ReadOnlySpan<float> components = color.Components.Span;
        var source = new float[Math.Max(1, Math.Max(components.Length, converter.SourceComponentCount))];
        var converted = new float[ComponentCount];

        components.CopyTo(source);
        converter.Convert(ref source[0], ref converted[0]);

        return converted;
    }

    /// <summary>
    /// The geometry, bounding box, background and element of one shading draw, painted with a sampler.
    /// </summary>
    private readonly struct SnapShadingDraw<TGeometry>
        where TGeometry : ISnapGeometry
    {
        private readonly PdfSnapSurface _surface;
        private readonly TGeometry _geometry;
        private readonly SnapShadingBox? _box;
        private readonly float[]? _background;
        private readonly SnapElement _element;

        public SnapShadingDraw(
            PdfSnapSurface surface,
            TGeometry geometry,
            in PdfIntegerRectangle bounds,
            SnapShadingBox? box,
            float[]? background,
            in SnapElement element)
        {
            _surface = surface;
            _geometry = geometry;
            Bounds = bounds;
            _box = box;
            _background = background;
            _element = element;
        }

        /// <summary>
        /// Gets the pixels the shading can paint.
        /// </summary>
        public PdfIntegerRectangle Bounds { get; }

        public void Paint<TSampler>(TSampler sampler)
            where TSampler : ISnapShadingSampler
        {
            _geometry.Draw(new SnapShadingPainter<TSampler>(_surface, sampler, Bounds, _box, _background, _element), Bounds);
        }
    }
}
