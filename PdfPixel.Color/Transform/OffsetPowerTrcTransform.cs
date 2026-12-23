using PdfPixel.Color.Functions;
using PdfPixel.Color.Icc;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Maps each channel through its <see cref="IccOffsetPowerTrc"/>.
/// </summary>
internal sealed class OffsetPowerTrcTransform : IColorTransform
{
    private readonly int _channelCount;
    private readonly IccOffsetPowerTrc _trc0;
    private readonly IccOffsetPowerTrc _trc1;
    private readonly IccOffsetPowerTrc _trc2;
    private readonly IccOffsetPowerTrc _trc3;
    private readonly Vector4 _scale;
    private readonly Vector4 _offset;
    private readonly Vector4 _breakpoint;
    private readonly Vector4 _outputOffset;

    /// <summary>
    /// Initializes a transform from the curve of each channel.
    /// </summary>
    /// <param name="trcs">The curves, at least one. Maximum 4 channels supported.</param>
    public OffsetPowerTrcTransform(IccOffsetPowerTrc[] trcs)
    {
        _channelCount = trcs.Length;
        _trc0 = trcs[0];
        _trc1 = (_channelCount > 1) ? trcs[1] : _trc0;
        _trc2 = (_channelCount > 2) ? trcs[2] : _trc0;
        _trc3 = (_channelCount > 3) ? trcs[3] : _trc0;

        _scale = ColorVectorUtilities.ToVector4WithZeroPadding(Array.ConvertAll(trcs, trc => trc.Scale));
        _offset = ColorVectorUtilities.ToVector4WithZeroPadding(Array.ConvertAll(trcs, trc => trc.Offset));
        _breakpoint = ColorVectorUtilities.ToVector4WithZeroPadding(Array.ConvertAll(trcs, trc => trc.Breakpoint));
        _outputOffset = ColorVectorUtilities.ToVector4WithZeroPadding(Array.ConvertAll(trcs, trc => trc.OutputOffset));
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
        Vector4 breakpoint = _breakpoint;
        Vector4 outputOffset = _outputOffset;
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        switch (_channelCount)
        {
            case 1:
            {
                IccOffsetPowerTrc trc0 = _trc0;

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
                    Vector4 power = PowTable.Evaluate((scale * clamped) + offset, ref table0, ref table1);

                    color = ColorVectorUtilities.SelectAtLeast(clamped, breakpoint, power, Vector4.Zero) + outputOffset;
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
                    Vector4 power = PowTable.Evaluate((scale * clamped) + offset, ref table0, ref table1, ref table2);

                    color = ColorVectorUtilities.SelectAtLeast(clamped, breakpoint, power, Vector4.Zero) + outputOffset;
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
                    Vector4 power = PowTable.Evaluate((scale * clamped) + offset, ref table0, ref table1, ref table2, ref table3);

                    color = ColorVectorUtilities.SelectAtLeast(clamped, breakpoint, power, Vector4.Zero) + outputOffset;
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
        }
    }
}
