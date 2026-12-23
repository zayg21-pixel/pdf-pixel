using PdfPixel.Color.Icc;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Maps each channel through its ICC tone reproduction curve.
/// </summary>
/// <typeparam name="TTrc">The type of the curves, <see cref="IIccTrc"/> for curves of different types.</typeparam>
internal sealed class PerChannelTrcTransform<TTrc> : IColorTransform
    where TTrc : IIccTrc
{
    private readonly int _channelCount;
    private readonly TTrc _trc0;
    private readonly TTrc _trc1;
    private readonly TTrc _trc2;
    private readonly TTrc _trc3;

    /// <summary>
    /// Initializes a transform from the curve of each channel.
    /// </summary>
    /// <param name="trcs">The curves, at least one. Maximum 4 channels supported.</param>
    public PerChannelTrcTransform(TTrc[] trcs)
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
        TTrc trc0 = _trc0;
        TTrc trc1 = _trc1;
        TTrc trc2 = _trc2;
        TTrc trc3 = _trc3;
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        switch (_channelCount)
        {
            case 1:
            {
                for (int index = 0; index < colors.Length; index++)
                {
                    Vector4 clamped = ColorVectorUtilities.Clamp(color, Vector4.Zero, Vector4.One);
                    color = new Vector4(trc0.Evaluate(clamped.X), 1f, 1f, 1f);
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            case 2:
            {
                for (int index = 0; index < colors.Length; index++)
                {
                    Vector4 clamped = ColorVectorUtilities.Clamp(color, Vector4.Zero, Vector4.One);
                    color = new Vector4(trc0.Evaluate(clamped.X), trc1.Evaluate(clamped.Y), 1f, 1f);
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            case 3:
            {
                for (int index = 0; index < colors.Length; index++)
                {
                    Vector4 clamped = ColorVectorUtilities.Clamp(color, Vector4.Zero, Vector4.One);
                    color = new Vector4(trc0.Evaluate(clamped.X), trc1.Evaluate(clamped.Y), trc2.Evaluate(clamped.Z), 1f);
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            default:
            {
                for (int index = 0; index < colors.Length; index++)
                {
                    Vector4 clamped = ColorVectorUtilities.Clamp(color, Vector4.Zero, Vector4.One);
                    color = new Vector4(trc0.Evaluate(clamped.X), trc1.Evaluate(clamped.Y), trc2.Evaluate(clamped.Z), trc3.Evaluate(clamped.W));
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
        }
    }
}
