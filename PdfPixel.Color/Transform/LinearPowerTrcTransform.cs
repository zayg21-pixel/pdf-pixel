using PdfPixel.Color.Functions;
using PdfPixel.Color.Icc;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Maps each channel through its <see cref="IccLinearPowerTrc"/>.
/// </summary>
internal sealed class LinearPowerTrcTransform : IColorTransform
{
    private readonly int _channelCount;
    private readonly IccLinearPowerTrc _trc0;
    private readonly IccLinearPowerTrc _trc1;
    private readonly IccLinearPowerTrc _trc2;
    private readonly IccLinearPowerTrc _trc3;
    private readonly Vector4 _scale;
    private readonly Vector4 _offset;
    private readonly Vector4 _slope;
    private readonly Vector4 _breakpoint;
    private readonly Vector4 _powerOffset;
    private readonly Vector4 _linearOffset;

    /// <summary>
    /// Initializes a transform from the curve of each channel.
    /// </summary>
    /// <param name="trcs">The curves, at least one. Maximum 4 channels supported.</param>
    public LinearPowerTrcTransform(IccLinearPowerTrc[] trcs)
    {
        _channelCount = trcs.Length;
        _trc0 = trcs[0];
        _trc1 = (_channelCount > 1) ? trcs[1] : _trc0;
        _trc2 = (_channelCount > 2) ? trcs[2] : _trc0;
        _trc3 = (_channelCount > 3) ? trcs[3] : _trc0;

        _scale = ColorVectorUtilities.ToVector4WithZeroPadding(Array.ConvertAll(trcs, trc => trc.Scale));
        _offset = ColorVectorUtilities.ToVector4WithZeroPadding(Array.ConvertAll(trcs, trc => trc.Offset));
        _slope = ColorVectorUtilities.ToVector4WithZeroPadding(Array.ConvertAll(trcs, trc => trc.Slope));
        _breakpoint = ColorVectorUtilities.ToVector4WithZeroPadding(Array.ConvertAll(trcs, trc => trc.Breakpoint));
        _powerOffset = ColorVectorUtilities.ToVector4WithZeroPadding(Array.ConvertAll(trcs, trc => trc.PowerOffset));
        _linearOffset = ColorVectorUtilities.ToVector4WithZeroPadding(Array.ConvertAll(trcs, trc => trc.LinearOffset));
    }

    /// <inheritdoc />
    public bool IsIdentity => false;

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void Transform(Span<Vector4> colors)
    {
        Vector4 scale = _scale;
        Vector4 offset = _offset;
        Vector4 slope = _slope;
        Vector4 breakpoint = _breakpoint;
        Vector4 powerOffset = _powerOffset;
        Vector4 linearOffset = _linearOffset;
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        switch (_channelCount)
        {
            case 1:
            {
                IccLinearPowerTrc trc0 = _trc0;

                for (int i = 0; i < colors.Length; i++)
                {
                    Vector4 clamped = ColorVectorUtilities.Clamp(color, Vector4.Zero, Vector4.One);
                    color = new Vector4(trc0.Evaluate(clamped.X), 1f, 1f, 1f);
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            case 2:
            {
                ref float table0 = ref _trc0.PowTableReference;
                ref float table1 = ref _trc1.PowTableReference;

                for (int i = 0; i < colors.Length; i++)
                {
                    Vector4 clamped = ColorVectorUtilities.Clamp(color, Vector4.Zero, Vector4.One);
                    Vector4 power = PowTable.Evaluate((scale * clamped) + offset, ref table0, ref table1) + powerOffset;
                    Vector4 linear = (slope * clamped) + linearOffset;

                    color = ColorVectorUtilities.SelectAtLeast(clamped, breakpoint, power, linear);
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            case 3:
            {
                ref float table0 = ref _trc0.PowTableReference;
                ref float table1 = ref _trc1.PowTableReference;
                ref float table2 = ref _trc2.PowTableReference;

                for (int i = 0; i < colors.Length; i++)
                {
                    Vector4 clamped = ColorVectorUtilities.Clamp(color, Vector4.Zero, Vector4.One);
                    Vector4 power = PowTable.Evaluate((scale * clamped) + offset, ref table0, ref table1, ref table2) + powerOffset;
                    Vector4 linear = (slope * clamped) + linearOffset;

                    color = ColorVectorUtilities.SelectAtLeast(clamped, breakpoint, power, linear);
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            default:
            {
                ref float table0 = ref _trc0.PowTableReference;
                ref float table1 = ref _trc1.PowTableReference;
                ref float table2 = ref _trc2.PowTableReference;
                ref float table3 = ref _trc3.PowTableReference;

                for (int i = 0; i < colors.Length; i++)
                {
                    Vector4 clamped = ColorVectorUtilities.Clamp(color, Vector4.Zero, Vector4.One);
                    Vector4 power = PowTable.Evaluate((scale * clamped) + offset, ref table0, ref table1, ref table2, ref table3) + powerOffset;
                    Vector4 linear = (slope * clamped) + linearOffset;

                    color = ColorVectorUtilities.SelectAtLeast(clamped, breakpoint, power, linear);
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
        }
    }
}
