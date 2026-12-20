using PdfPixel.Color;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Memory;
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

        PrepareTextObjectDraw(paint);

        PdfShadingSource source = command.Source;
        PdfIntegerRectangle limits = GetDrawLimits();

        if (source.Bounds != null)
        {
            PdfRectangle deviceBounds = _state.DeviceMatrix.MapRect(source.Bounds.Value);
            limits = PdfIntegerRectangle.Intersect(limits, PdfSnapGrid.GetTouchedPixels(deviceBounds));
        }

        if (limits.Width > 0 && limits.Height > 0)
        {
            DrawShadingSource(new SnapRectangleGeometry(this, limits), source, _state.DeviceMatrix, background: null, paint);
        }
    }

    /// <summary>
    /// Draws <paramref name="geometry"/> with the shading of <paramref name="pattern"/> as its source, placed in the
    /// content space of the host painting it (ISO 32000-2 8.7.4).
    /// </summary>
    private void DrawShadingPatternWithPaint<TGeometry>(TGeometry geometry, PdfPaint paint, PdfShadingPatternContent pattern)
        where TGeometry : ISnapGeometry
    {
        DrawShadingSource(geometry, pattern.Source, _state.PatternBase.PreConcat(pattern.Matrix), pattern.Background, paint);
    }

    /// <summary>
    /// Draws <paramref name="geometry"/> with <paramref name="source"/>, placed on the device by
    /// <paramref name="shadingToDevice"/>, over <paramref name="background"/> when it has one, its colors converted
    /// and composited with <paramref name="paint"/> in the shading's color space.
    /// </summary>
    private void DrawShadingSource<TGeometry>(
        TGeometry geometry,
        PdfShadingSource source,
        in PdfMatrix shadingToDevice,
        PdfColor? background,
        PdfPaint paint)
        where TGeometry : ISnapGeometry
    {
        PdfIntegerRectangle bounds = GetShadingBounds(geometry, source, shadingToDevice, background);

        if (source.ColorSpace.PaintsNothing)
        {
            // Painting in the color space has no effect (ISO 32000-2 8.6.6.4).
        }
        else if (bounds.Width > 0 && bounds.Height > 0)
        {
            PaintShadingSource(geometry, bounds, source, shadingToDevice, background, paint.WithColorSpace(source.ColorSpace));
        }
    }

    /// <summary>
    /// Returns the pixels of <paramref name="geometry"/> within the draw limits that <paramref name="source"/>, placed
    /// on the device by <paramref name="shadingToDevice"/>, can paint: those its bounding box touches when it has a
    /// background, otherwise those its bounds touch, all of them when it has neither.
    /// </summary>
    private PdfIntegerRectangle GetShadingBounds<TGeometry>(TGeometry geometry, PdfShadingSource source, in PdfMatrix shadingToDevice, PdfColor? background)
        where TGeometry : ISnapGeometry
    {
        PdfIntegerRectangle bounds = PdfIntegerRectangle.Intersect(GetDrawLimits(), geometry.Bounds);
        PdfRectangle? paintedArea = source.Bounds;

        if (background != null)
        {
            paintedArea = source.BoundingBox;
        }

        if (paintedArea != null)
        {
            PdfRectangle deviceArea = shadingToDevice.MapRect(paintedArea.Value);
            bounds = PdfIntegerRectangle.Intersect(bounds, PdfSnapGrid.GetTouchedPixels(deviceArea));
        }

        return bounds;
    }

    /// <summary>
    /// Paints <paramref name="geometry"/> within <paramref name="bounds"/> with <paramref name="source"/>, its colors
    /// converted and composited with <paramref name="shadingPaint"/>.
    /// </summary>
    private void PaintShadingSource<TGeometry>(
        TGeometry geometry,
        in PdfIntegerRectangle bounds,
        PdfShadingSource source,
        in PdfMatrix shadingToDevice,
        PdfColor? background,
        PdfPaint shadingPaint)
        where TGeometry : ISnapGeometry
    {
        SnapColorConverter converter = _state.Target.GetConverter(shadingPaint, _state.DeviceColorMapping);
        SnapElement element = new(shadingPaint, shadingPaint.Alpha, GetKeptComponents(shadingPaint, converter));
        SnapShadingBox? box = null;
        float[]? backgroundColor = null;

        if (source.BoundingBox != null)
        {
            box = new SnapShadingBox(source.BoundingBox.Value, shadingToDevice);
        }

        if (background != null)
        {
            backgroundColor = ConvertShadingColor(background.Value, converter);
        }

        SnapShadingDraw<TGeometry> draw = new(this, geometry, bounds, box, backgroundColor, element);

        if (source.Axial != null && source.Function != null)
        {
            PdfMatrix deviceToShading = shadingToDevice.Invert();
            float deviceLength = SnapShadingGeometry.GetAxialDeviceLength(source.Axial, shadingToDevice);
            float filterWidth = SnapShadingGeometry.GetAxialFilterWidth(source.Axial, deviceToShading);
            using SnapGradientRamp ramp = new(source.Function, source.Axial.Domain, deviceLength, source.AntiAlias, filterWidth, converter, ComponentCount, Scratch.MemoryPool);
            SnapAxialParameter parameter = new(source.Axial);

            draw.Paint(new SnapParametricSampler<SnapAxialParameter>(parameter, ramp, deviceToShading, filtersPerPixel: false, ComponentCount));
        }
        else if (source.Radial != null && source.Function != null)
        {
            float deviceLength = SnapShadingGeometry.GetRadialDeviceLength(source.Radial, shadingToDevice);
            using SnapGradientRamp ramp = new(source.Function, source.Radial.Domain, deviceLength, source.AntiAlias, filterWidth: null, converter, ComponentCount, Scratch.MemoryPool);
            SnapRadialParameter parameter = new(source.Radial);

            draw.Paint(new SnapParametricSampler<SnapRadialParameter>(parameter, ramp, shadingToDevice.Invert(), filtersPerPixel: source.AntiAlias, ComponentCount));
        }
        else if (source.FunctionDomain != null && source.Function != null)
        {
            PdfMatrix deviceToDomain = shadingToDevice.PreConcat(source.FunctionDomain.Matrix).Invert();
            int componentsLength = SnapFunctionSampler.GetComponentsLength(source.Function, converter, bounds.Width);
            using PdfMemoryBlock components = Scratch.MemoryPool.Rent(componentsLength * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);

            draw.Paint(new SnapFunctionSampler(source.Function, source.FunctionDomain.Domain, deviceToDomain, converter, source.AntiAlias, ComponentCount, components));
        }
        else if (source.Triangles != null)
        {
            using SnapMeshVertices vertices = SnapMeshVertices.FromTriangles(source.Triangles, shadingToDevice, Scratch.MemoryPool);
            DrawMesh(draw, vertices, source, converter);
        }
        else if (source.Patches != null)
        {
            using SnapMeshVertices vertices = SnapPatchTessellator.Tessellate(source.Patches, shadingToDevice, source.ColorSpace.ComponentRanges, Scratch.MemoryPool);
            DrawMesh(draw, vertices, source, converter);
        }
    }

    /// <summary>
    /// Paints the triangles of <paramref name="vertices"/>: each claims the pixels it touches, and the gathered colors
    /// are painted once per pixel, so shared edges show no seam.
    /// </summary>
    private void DrawMesh<TGeometry>(in SnapShadingDraw<TGeometry> draw, SnapMeshVertices vertices, PdfShadingSource source, SnapColorConverter converter)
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

        if (vertices.ParameterRange != null && source.Function != null)
        {
            ramp = new SnapGradientRamp(
                source.Function,
                vertices.ParameterRange.Value,
                vertices.GetParameterDeviceLength(),
                source.AntiAlias,
                filterWidth: null,
                converter,
                ComponentCount,
                Scratch.MemoryPool);
        }

        try
        {
            using SnapMeshRows rows = new(vertices, meshBounds, converter, ramp, source.AntiAlias, ComponentCount, Scratch.MemoryPool);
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
