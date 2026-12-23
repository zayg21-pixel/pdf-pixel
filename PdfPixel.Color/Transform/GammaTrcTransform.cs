using PdfPixel.Color.Functions;
using PdfPixel.Color.Icc;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Maps each channel through its <see cref="IccGammaTrc"/>.
/// </summary>
internal sealed class GammaTrcTransform : IColorTransform
{
    private readonly int _channelCount;
    private readonly IccGammaTrc _trc0;
    private readonly IccGammaTrc _trc1;
    private readonly IccGammaTrc _trc2;
    private readonly IccGammaTrc _trc3;

    /// <summary>
    /// Initializes a transform from the curve of each channel.
    /// </summary>
    /// <param name="trcs">The curves, at least one. Maximum 4 channels supported.</param>
    public GammaTrcTransform(IccGammaTrc[] trcs)
    {
        _channelCount = trcs.Length;
        _trc0 = trcs[0];
        _trc1 = (_channelCount > 1) ? trcs[1] : _trc0;
        _trc2 = (_channelCount > 2) ? trcs[2] : _trc0;
        _trc3 = (_channelCount > 3) ? trcs[3] : _trc0;
    }

    /// <inheritdoc />
    public bool IsIdentity => false;

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void Transform(Span<Vector4> colors)
    {
        ref float table0 = ref _trc0.PowTableReference;
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        switch (_channelCount)
        {
            case 1:
            {
                for (int i = 0; i < colors.Length; i++)
                {
                    Vector4 clamped = ColorVectorUtilities.Clamp(color, Vector4.Zero, Vector4.One);
                    color = new Vector4(PowTable.Evaluate(clamped.X, ref table0), 1f, 1f, 1f);
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            case 2:
            {
                ref float table1 = ref _trc1.PowTableReference;

                for (int i = 0; i < colors.Length; i++)
                {
                    Vector4 clamped = ColorVectorUtilities.Clamp(color, Vector4.Zero, Vector4.One);
                    color = PowTable.Evaluate(clamped, ref table0, ref table1);
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            case 3:
            {
                ref float table1 = ref _trc1.PowTableReference;
                ref float table2 = ref _trc2.PowTableReference;

                for (int i = 0; i < colors.Length; i++)
                {
                    Vector4 clamped = ColorVectorUtilities.Clamp(color, Vector4.Zero, Vector4.One);
                    color = PowTable.Evaluate(clamped, ref table0, ref table1, ref table2);
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            default:
            {
                ref float table1 = ref _trc1.PowTableReference;
                ref float table2 = ref _trc2.PowTableReference;
                ref float table3 = ref _trc3.PowTableReference;

                for (int i = 0; i < colors.Length; i++)
                {
                    Vector4 clamped = ColorVectorUtilities.Clamp(color, Vector4.Zero, Vector4.One);
                    color = PowTable.Evaluate(clamped, ref table0, ref table1, ref table2, ref table3);
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
        }
    }
}
