using PdfPixel.Color.Paint;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Paints a row of a closed group as an element's source over its backdrop, painted first through the same shape;
/// where both replace the target's pixels, they are written at once without reading them.
/// </summary>
internal readonly struct SnapBackdropGroupRowPainter : ISnapRowPainter
{
    private readonly PdfSnapSurface _surface;
    private readonly SnapLayer _group;
    private readonly SnapColorConverter? _converter;
    private readonly PdfPaint _paint;
    private readonly float[] _backdropColor;
    private readonly SnapElement _backdropElement;
    private readonly float[] _backdropPixel;
    private readonly bool _writesOverBackdrop;

    /// <summary>
    /// Initializes a painter compositing <paramref name="group"/> with <paramref name="paint"/> over the backdrop of
    /// <paramref name="backdropColor"/>, in the target's color space, and <paramref name="backdropAlpha"/>, painted
    /// with <paramref name="backdropPaint"/>.
    /// </summary>
    public SnapBackdropGroupRowPainter(PdfSnapSurface surface, SnapLayer group, PdfPaint paint, float[] backdropColor, float backdropAlpha, PdfPaint backdropPaint)
    {
        SnapLayer target = surface.Target;
        int componentCount = target.ComponentCount;

        _surface = surface;
        _group = group;
        _converter = target.GetGroupConverter(group, paint);
        _paint = paint;
        _backdropColor = backdropColor;
        _backdropElement = new SnapElement(backdropPaint, backdropAlpha, keptComponents: 0);
        _backdropPixel = new float[componentCount + 1];
        _writesOverBackdrop = backdropAlpha == 1
            && backdropPaint.BlendMode.IsNormal()
            && paint.BlendMode.IsNormal()
            && !target.Knockout;

        for (int component = 0; component < componentCount; component++)
        {
            _backdropPixel[component] = backdropColor[component];
        }

        _backdropPixel[componentCount] = 1f;
    }

    /// <inheritdoc />
    public void PaintRow(in SnapCoverageRow row)
    {
        SnapRowValues mask = _surface.GetMaskRow(row);

        if (_writesOverBackdrop && mask.IsOne)
        {
            ReadOnlySpan<SnapCoverageRun> runs = row.Runs;

            for (int index = 0; index < runs.Length; index++)
            {
                SnapCoverageRun run = runs[index];

                if (run.IsFull)
                {
                    _surface.Target.ComposeGroupRowOverBackdrop(row.Y, run.Left, run.Count, _group, _converter, _backdropPixel, _paint);
                }
                else
                {
                    PaintBackdropAndGroup(new SnapCoverageRow(row.Y, row.Left, runs.Slice(index, 1), row.Values), mask);
                }
            }
        }
        else
        {
            PaintBackdropAndGroup(row, mask);
        }
    }

    /// <summary>
    /// Paints the backdrop, then composites the group over it, through the runs of <paramref name="row"/>.
    /// </summary>
    private void PaintBackdropAndGroup(in SnapCoverageRow row, in SnapRowValues mask)
    {
        _surface.Target.ComposeRow(row, new SnapRowValues(_backdropColor, true), SnapRowValues.One, SnapRowValues.One, mask, _backdropElement);
        _surface.Target.ComposeGroupRow(row, _group, _converter, mask, _paint);
    }
}
