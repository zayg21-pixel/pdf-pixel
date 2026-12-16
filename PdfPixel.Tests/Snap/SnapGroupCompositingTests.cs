using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Snap;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Transparency;
using PdfPixel.Transparency;
using System;
using System.Collections.Generic;
using Xunit;

namespace PdfPixel.Tests.Snap;

/// <summary>
/// Tests for the group compositing of ISO 32000-2 11.4.8 as <see cref="SnapLayer"/> applies it: elementary
/// objects, isolated and non-isolated groups, knockout groups, and factoring the backdrop out of a group.
/// </summary>
public class SnapGroupCompositingTests
{
    private const float Tolerance = 1e-5f;
    private static readonly PdfIntegerRectangle Pixel = new(0, 0, 1, 1);
    private static readonly SnapCoverageRun[] PixelRuns = [new SnapCoverageRun(0, 1, isFull: true)];

    [Fact]
    public void Element_Normal_IsSourceOver()
    {
        using LayerFactory layers = new();
        SnapLayer page = layers.CreatePage([0.2f, 0.4f, 0.6f]);

        Composite(page, [1, 0, 0], 1, 0.5f, PdfBlendMode.Normal);

        AssertResult(page, [0.6f, 0.2f, 0.3f], 1, 1);
    }

    [Fact]
    public void Element_PartialShape_WeighsLikeOpacity()
    {
        using LayerFactory layers = new();
        SnapLayer page = layers.CreatePage([0, 0, 1]);

        Composite(page, [1, 0, 0], 0.25f, 0.25f, PdfBlendMode.Normal);

        AssertResult(page, [0.25f, 0, 0.75f], 1, 1);
    }

    [Fact]
    public void Element_Multiply_MultipliesOpaqueBackdrop()
    {
        using LayerFactory layers = new();
        SnapLayer page = layers.CreatePage([0.5f, 1, 0.2f]);

        Composite(page, [0.5f, 0.5f, 1], 1, 1, PdfBlendMode.Multiply);

        AssertResult(page, [0.25f, 0.5f, 0.2f], 1, 1);
    }

    [Fact]
    public void NonIsolatedGroup_BlendsWithItsBackdrop()
    {
        using LayerFactory layers = new();
        SnapLayer page = layers.CreatePage([0.5f, 1, 0.2f]);
        SnapLayer group = layers.Open(isolated: false, knockout: false, page);

        Composite(group, [0.5f, 0.5f, 1], 1, 1, PdfBlendMode.Multiply);
        CompositeInto(page, group, 1);

        AssertResult(page, [0.25f, 0.5f, 0.2f], 1, 1);
    }

    [Fact]
    public void IsolatedGroup_DoesNotBlendWithItsBackdrop()
    {
        using LayerFactory layers = new();
        SnapLayer page = layers.CreatePage([0.5f, 1, 0.2f]);
        SnapLayer group = layers.Open(isolated: true, knockout: false, page);

        Composite(group, [0.5f, 0.5f, 1], 1, 1, PdfBlendMode.Multiply);
        CompositeInto(page, group, 1);

        AssertResult(page, [0.5f, 0.5f, 1], 1, 1);
    }

    [Fact]
    public void NonIsolatedGroup_FactorsItsBackdropOut()
    {
        using LayerFactory layers = new();
        SnapLayer page = layers.CreatePage([0, 0, 1]);
        SnapLayer group = layers.Open(isolated: false, knockout: false, page);

        Composite(group, [1, 0, 0], 1, 0.4f, PdfBlendMode.Normal);

        var color = new float[3];
        (float alpha, float shape) = GetResult(group, color);

        Assert.Equal(0.4f, alpha, Tolerance);
        Assert.Equal(1f, shape, Tolerance);
        Assert.Equal(1f, color[0], Tolerance);
        Assert.Equal(0f, color[2], Tolerance);

        // Composited back, the group gives what painting its element directly would.
        CompositeInto(page, group, 1);
        AssertResult(page, [0.4f, 0, 0.6f], 1, 1);
    }

    [Fact]
    public void KnockoutGroup_LaterElementReplacesEarlierOne()
    {
        using LayerFactory layers = new();
        SnapLayer page = layers.CreatePage([1, 1, 1]);
        SnapLayer knockout = layers.Open(isolated: true, knockout: true, page);
        SnapLayer ordinary = layers.Open(isolated: true, knockout: false, page);

        foreach (SnapLayer group in new[] { knockout, ordinary })
        {
            Composite(group, [1, 0, 0], 1, 0.5f, PdfBlendMode.Normal);
            Composite(group, [0, 0, 1], 1, 0.5f, PdfBlendMode.Normal);
        }

        var color = new float[3];

        Assert.Equal(0.5f, GetResult(knockout, color).Alpha, Tolerance);
        Assert.Equal(0f, color[0], Tolerance);
        Assert.Equal(1f, color[2], Tolerance);

        Assert.Equal(0.75f, GetResult(ordinary, color).Alpha, Tolerance);
    }

    [Fact]
    public void KnockoutGroup_PartialShape_KnocksOutInProportion()
    {
        using LayerFactory layers = new();
        SnapLayer page = layers.CreatePage([1, 1, 1]);
        SnapLayer group = layers.Open(isolated: true, knockout: true, page);

        Composite(group, [1, 0, 0], 1, 1, PdfBlendMode.Normal);
        Composite(group, [0, 0, 1], 0.5f, 0.5f, PdfBlendMode.Normal);

        var color = new float[3];

        Assert.Equal(1f, GetResult(group, color).Alpha, Tolerance);
        Assert.Equal(0.5f, color[0], Tolerance);
        Assert.Equal(0.5f, color[2], Tolerance);
    }

    [Fact]
    public void SoftMask_ScalesTheGroupOpacity()
    {
        using LayerFactory layers = new();
        SnapLayer page = layers.CreatePage([0, 0, 0]);
        SnapLayer group = layers.Open(isolated: true, knockout: false, page);

        Composite(group, [1, 1, 1], 1, 1, PdfBlendMode.Normal);

        PdfPaint paint = new(PdfPaintStyle.Fill);
        SnapRowValues mask = new([0.25f], false);
        page.ComposeGroupRow(CreatePixelRow(), group, page.GetGroupConverter(group, paint), mask, paint);

        AssertResult(page, [0.25f, 0.25f, 0.25f], 1, 1);
    }

    private static void Composite(SnapLayer layer, float[] color, float shape, float alpha, PdfBlendMode blendMode)
    {
        SnapRowValues colors = new(color, false);
        SnapRowValues shapes = new([shape], false);
        SnapRowValues alphas = new([alpha], false);
        PdfPaint paint = new PdfPaint(PdfPaintStyle.Fill).WithBlendMode(blendMode);
        SnapElement element = new(paint, constantAlpha: 1, keptComponents: 0);

        layer.ComposeRow(new SnapElementRow(CreatePixelRow(), colors, shapes, alphas, SnapRowValues.One), element);
    }

    /// <summary>
    /// Returns a coverage row of the single pixel the tests composite, fully covered.
    /// </summary>
    private static SnapCoverageRow CreatePixelRow() => new(0, 0, PixelRuns, ReadOnlySpan<float>.Empty);

    /// <summary>
    /// Reads the layer's pixel, its color divided by its alpha into <paramref name="color"/>.
    /// </summary>
    private static (float Alpha, float Shape) GetResult(SnapLayer layer, float[] color)
    {
        ReadOnlySpan<float> values = layer.ReadRow(0, 0, 1);
        float alpha = values[color.Length];

        for (int component = 0; component < color.Length; component++)
        {
            if (alpha > 0)
            {
                color[component] = values[component] / alpha;
            }
            else
            {
                color[component] = 0;
            }
        }

        return (alpha, layer.ReadShapeRow(0, 0, 1)[0]);
    }

    private static void CompositeInto(SnapLayer parent, SnapLayer group, float constantAlpha)
    {
        var color = new float[3];
        (float alpha, float shape) = GetResult(group, color);
        Composite(parent, color, shape, alpha * constantAlpha, PdfBlendMode.Normal);
    }

    private static void AssertResult(SnapLayer layer, float[] expectedColor, float expectedAlpha, float expectedShape)
    {
        var color = new float[3];
        (float alpha, float shape) = GetResult(layer, color);

        Assert.Equal(expectedAlpha, alpha, Tolerance);
        Assert.Equal(expectedShape, shape, Tolerance);

        for (int component = 0; component < 3; component++)
        {
            Assert.Equal(expectedColor[component], color[component], Tolerance);
        }
    }

    /// <summary>
    /// Opens one-pixel RGB layers that keep their shape, over memory returned when disposed.
    /// </summary>
    private sealed class LayerFactory : IDisposable
    {
        private readonly PdfMemoryPool _memoryPool = new();
        private readonly SnapScratchBuffer _scratch;
        private readonly PdfSnapCache _cache = new();
        private readonly List<PdfMemoryBlock> _blocks = [];
        private readonly List<SnapLayer> _layers = [];

        public LayerFactory() => _scratch = new SnapScratchBuffer(_memoryPool);

        /// <summary>
        /// Opens an isolated layer filled with <paramref name="opaqueColor"/>.
        /// </summary>
        public SnapLayer CreatePage(float[] opaqueColor)
        {
            SnapLayer page = Open(isolated: true, knockout: false, parent: null);
            Composite(page, opaqueColor, 1, 1, PdfBlendMode.Normal);

            return page;
        }

        public SnapLayer Open(bool isolated, bool knockout, SnapLayer? parent)
        {
            PdfTransparencyGroupContext context = new(null, isolated, knockout);
            SnapLayerGroup group = SnapLayerGroup.Resolve(context, parent, PdfDeviceColorMapping.None);
            PdfMemoryBlock block = _memoryPool.Rent(SnapLayer.GetResultLength(Pixel, group));
            _blocks.Add(block);

            SnapLayer layer = SnapLayer.OpenElement(SnapLayer.CreateResult(Pixel, group, block.Segment), Pixel, group, parent, keepsShape: true, _scratch, _cache);
            _layers.Add(layer);

            return layer;
        }

        public void Dispose()
        {
            foreach (SnapLayer layer in _layers)
            {
                layer.Dispose();
            }

            foreach (PdfMemoryBlock block in _blocks)
            {
                block.Dispose();
            }

            _memoryPool.Dispose();
        }
    }
}
