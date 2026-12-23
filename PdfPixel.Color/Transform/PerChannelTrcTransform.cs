using PdfPixel.Color.Icc;
using System.Numerics;
using System.Runtime.CompilerServices;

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
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public Vector4 Transform(Vector4 color)
    {
        color = Vector4.Clamp(color, Vector4.Zero, Vector4.One);

        switch (_channelCount)
        {
            case 1:
                return new Vector4(_trc0.Evaluate(color.X), 1f, 1f, 1f);

            case 2:
                return new Vector4(_trc0.Evaluate(color.X), _trc1.Evaluate(color.Y), 1f, 1f);

            case 3:
                return new Vector4(_trc0.Evaluate(color.X), _trc1.Evaluate(color.Y), _trc2.Evaluate(color.Z), 1f);

            default:
                return new Vector4(_trc0.Evaluate(color.X), _trc1.Evaluate(color.Y), _trc2.Evaluate(color.Z), _trc3.Evaluate(color.W));
        }
    }
}
