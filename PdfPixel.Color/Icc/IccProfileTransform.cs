using PdfPixel.Color.Transform;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Icc;

/// <summary>
/// Provides color transformation functionality using ICC profiles for color space conversion.
/// </summary>
public sealed class IccProfileTransform
{
    private const int IntentCount = 4;
    private const float Lut16LabMaximum = 65280f;
    private const float LabMaximum = 65535f;

    // lut16 tags put Lab 100 at 0xFF00; the PCS transforms take it at 0xFFFF.
    private static readonly MatrixColorTransform Lut16LabToLabTransform = new(Matrix4x4.CreateScale(LabMaximum / Lut16LabMaximum));
    private static readonly MatrixColorTransform LabToLut16LabTransform = new(Matrix4x4.CreateScale(Lut16LabMaximum / LabMaximum));

    // Gray as L*, with neutral a* and b*: 0.5 == 0 in the ICC 8-bit Lab encoding.
    // A matrix because Lab to XYZ, which always follows it, starts with one: the chain multiplies the two into one.
    private static readonly MatrixColorTransform GrayToLabTransform = new(
        new Matrix4x4(1f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0.5f, 0.5f, 1f));

    private static readonly FunctionColorTransform GrayToXyzTransform = new(ConvertGrayToXyz);

    private readonly IccLutPipeline?[] _intentLuts = new IccLutPipeline?[IntentCount];
    private readonly IColorTransform?[] _blackPointCompensationTransforms = new IColorTransform?[IntentCount];
    private readonly IColorTransform?[] _inverseBlackPointCompensationTransforms = new IColorTransform?[IntentCount];
    private readonly IColorTransform _modelTransform;
    private readonly IColorTransform? _modelInverseTransform;
    private readonly IColorTransform? _lutPcsToXyzTransform;
    private readonly IColorTransform? _modelPcsToXyzTransform;
    private readonly IColorTransform _lutXyzToPcsTransform;
    private readonly IColorTransform? _modelXyzToPcsTransform;
    private readonly IccProfile _iccProfile;

    /// <summary>
    /// Initializes a new instance of the <see cref="IccProfileTransform"/> class using the specified ICC profile.
    /// </summary>
    /// <param name="profile">The ICC profile to use for color transformation.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="profile"/> is null.</exception>
    public IccProfileTransform(IccProfile profile)
    {
        _iccProfile = profile ?? throw new ArgumentNullException(nameof(profile));

        var hasTrcModel = false;
        var hasModel = true;

        if (profile.Header.Pcs == IccColorSpace.Lab)
        {
            _lutPcsToXyzTransform = IccTransforms.LabD50ToXyzTransform;
            _modelPcsToXyzTransform = IccTransforms.LabD50ToXyzTransform;
            _lutXyzToPcsTransform = IccTransforms.XyzD50ToLabTransform;
            _modelXyzToPcsTransform = IccTransforms.XyzD50ToLabTransform;
        }
        else
        {
            _lutPcsToXyzTransform = new MatrixColorTransform(Matrix4x4.CreateScale(2f));
            _lutXyzToPcsTransform = new MatrixColorTransform(Matrix4x4.CreateScale(0.5f));
        }

        if (profile.GrayTrc != null)
        {
            if (profile.Header.Pcs == IccColorSpace.Lab)
            {
                _modelTransform = new ChainedColorTransform(TrcTransformFactory.Create([profile.GrayTrc]), GrayToLabTransform);
                _modelInverseTransform = TrcTransformFactory.CreateInverse([profile.GrayTrc]);
            }
            else
            {
                _modelTransform = new ChainedColorTransform(TrcTransformFactory.Create([profile.GrayTrc]), GrayToXyzTransform);
                _modelInverseTransform = new ChainedColorTransform(
                    IccTransforms.XyzToLuminanceTransform,
                    TrcTransformFactory.CreateInverse([profile.GrayTrc]));
            }

            hasTrcModel = true;
        }
        else if (profile.Header.ColorSpace == IccColorSpace.Lab)
        {
            _modelTransform = IccTransforms.LabD50ToXyzTransform;
            _modelInverseTransform = IccTransforms.XyzD50ToLabTransform;
        }
        else if (profile.RedMatrix.HasValue && profile.GreenMatrix.HasValue && profile.BlueMatrix.HasValue)
        {
            List<IColorTransform> matrixTransforms = [];
            IColorTransform? inverseTrcTransform = null;

            if (profile.RedTrc != null && profile.GreenTrc != null && profile.BlueTrc != null)
            {
                IIccTrc[] trcs = [profile.RedTrc, profile.GreenTrc, profile.BlueTrc];
                matrixTransforms.Add(TrcTransformFactory.Create(trcs));
                inverseTrcTransform = TrcTransformFactory.CreateInverse(trcs);
                hasTrcModel = true;
            }

            MatrixColorTransform matrixTransform = new([profile.RedMatrix.Value, profile.GreenMatrix.Value, profile.BlueMatrix.Value]);
            matrixTransforms.Add(matrixTransform);

            _modelTransform = new ChainedColorTransform(matrixTransforms.ToArray());

            MatrixColorTransform inverseMatrixTransform = new([profile.RedMatrix.Value, profile.GreenMatrix.Value, profile.BlueMatrix.Value], inverse: true);
            _modelInverseTransform = new ChainedColorTransform(inverseMatrixTransform, inverseTrcTransform);
        }
        else
        {
            _modelTransform = new ChainedColorTransform();
            hasModel = false;
        }

        for (int intentIndex = 0; intentIndex < IntentCount; intentIndex++)
        {
            IccLutPipeline? intentLut = profile.GetA2BLut((IccRenderingIntent)intentIndex) ?? profile.A2BLut0;
            if (intentLut == null && !hasModel)
            {
                intentLut = profile.A2BLut1 ?? profile.A2BLut2;
            }

            _intentLuts[intentIndex] = intentLut;
        }

        bool hasLut = profile.A2BLut0 != null
            || profile.A2BLut1 != null
            || profile.A2BLut2 != null;

        if (hasLut || hasTrcModel)
        {
            BuildBlackPointCompensationTransforms(hasTrcModel);
        }
    }

    /// <summary>
    /// Gets a chained color transform for the specified PDF rendering intent.
    /// </summary>
    /// <param name="intent">The PDF rendering intent to use for the transformation. In null - default intent from ICC header will be used.</param>
    /// <param name="useBlackPointCompensation">Whether black point compensation is applied.</param>
    /// <returns>A <see cref="ChainedColorTransform"/> representing the color transformation pipeline.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ChainedColorTransform GetIntentTransform(IccRenderingIntent? intent = default, bool useBlackPointCompensation = true)
        => new(GetIntentToXyzTransform(intent, useBlackPointCompensation), IccTransforms.XyzD50ToSrgbTransform);

    /// <summary>
    /// Gets a chained color transform to CIE XYZ D50 for the specified PDF rendering intent.
    /// </summary>
    /// <param name="intent">The PDF rendering intent to use for the transformation. In null - default intent from ICC header will be used.</param>
    /// <param name="useBlackPointCompensation">Whether black point compensation is applied.</param>
    /// <returns>A <see cref="ChainedColorTransform"/> representing the color transformation pipeline.</returns>
    public ChainedColorTransform GetIntentToXyzTransform(IccRenderingIntent? intent = default, bool useBlackPointCompensation = true)
    {
        IccRenderingIntent resolvedIntent = ResolveIntent(intent);
        IColorTransform? blackPointCompensation = null;
        if (useBlackPointCompensation)
        {
            blackPointCompensation = _blackPointCompensationTransforms[(int)resolvedIntent];
        }

        return new ChainedColorTransform(
            GetDeviceToPcsTransform(resolvedIntent),
            GetPcsToXyzTransform(resolvedIntent),
            blackPointCompensation);
    }

    /// <summary>
    /// Gets a chained color transform from CIE XYZ D50 to the profile's color space for the specified PDF rendering
    /// intent: the intent's B2A LUT, otherwise the perceptual one, otherwise the inverted matrix and TRC model. With
    /// black point compensation, zero is mapped back to the profile's black point first.
    /// </summary>
    /// <param name="intent">The PDF rendering intent to use for the transformation. In null - default intent from ICC header will be used.</param>
    /// <param name="useBlackPointCompensation">Whether black point compensation is applied.</param>
    /// <returns>A <see cref="ChainedColorTransform"/> representing the color transformation pipeline, or null when the profile cannot convert from the profile connection space.</returns>
    public ChainedColorTransform? GetXyzToDeviceTransform(IccRenderingIntent? intent = default, bool useBlackPointCompensation = true)
    {
        IccRenderingIntent resolvedIntent = ResolveIntent(intent);
        IColorTransform? blackPointCompensation = null;

        if (useBlackPointCompensation)
        {
            blackPointCompensation = _inverseBlackPointCompensationTransforms[(int)resolvedIntent];
        }

        IccLutPipeline? intentLut = _iccProfile.GetB2ALut(resolvedIntent) ?? _iccProfile.B2ALut0;

        if (intentLut == null && _modelInverseTransform == null)
        {
            intentLut = _iccProfile.B2ALut1 ?? _iccProfile.B2ALut2;
        }

        if (intentLut != null)
        {
            return new ChainedColorTransform(blackPointCompensation, _lutXyzToPcsTransform, GetPcsToLutTransform(intentLut));
        }
        else if (_modelInverseTransform != null)
        {
            return new ChainedColorTransform(blackPointCompensation, _modelXyzToPcsTransform, _modelInverseTransform);
        }
        else
        {
            return null;
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ConvertGrayToXyz(Span<Vector4> colors)
    {
        Vector4 whitePoint = IccTransforms.D50WhitePoint;
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        for (int index = 0; index < colors.Length; index++)
        {
            color = new Vector4(color.X, color.X, color.X, 1f) * whitePoint;
            color = ref Unsafe.Add(ref color, 1);
        }
    }

    private IccRenderingIntent ResolveIntent(IccRenderingIntent? intent)
    {
        IccRenderingIntent resolvedIntent = intent ?? _iccProfile.Header.RenderingIntent;

        if (resolvedIntent < IccRenderingIntent.Perceptual || resolvedIntent > IccRenderingIntent.AbsoluteColorimetric)
        {
            resolvedIntent = IccRenderingIntent.Perceptual;
        }

        return resolvedIntent;
    }


    private IColorTransform GetDeviceToPcsTransform(IccRenderingIntent intent)
    {
        IccLutPipeline? intentLut = _intentLuts[(int)intent];
        if (intentLut != null)
        {
            return GetLutToPcsTransform(intentLut);
        }

        return _modelTransform;
    }

    private IColorTransform GetLutToPcsTransform(IccLutPipeline lut)
    {
        if (HasLut16LabPcs(lut))
        {
            return new ChainedColorTransform(lut.Transform, Lut16LabToLabTransform);
        }
        else
        {
            return lut.Transform;
        }
    }

    private IColorTransform GetPcsToLutTransform(IccLutPipeline lut)
    {
        if (HasLut16LabPcs(lut))
        {
            return new ChainedColorTransform(LabToLut16LabTransform, lut.Transform);
        }
        else
        {
            return lut.Transform;
        }
    }

    private bool HasLut16LabPcs(IccLutPipeline lut) => lut.Type == IccLutPipelineType.Lut16 && _iccProfile.Header.Pcs == IccColorSpace.Lab;

    private IColorTransform? GetPcsToXyzTransform(IccRenderingIntent intent)
    {
        if (_intentLuts[(int)intent] != null)
        {
            return _lutPcsToXyzTransform;
        }

        return _modelPcsToXyzTransform;
    }

    private void BuildBlackPointCompensationTransforms(bool hasTrcModel)
    {
        for (int intentIndex = 0; intentIndex < IntentCount; intentIndex++)
        {
            Vector4? blackPoint = GetBlackPoint((IccRenderingIntent)intentIndex, hasTrcModel);
            if (blackPoint != null)
            {
                _blackPointCompensationTransforms[intentIndex] = IccBlackPoint.BuildBlackPointCompensationTransform(blackPoint.Value, inverse: false);
                _inverseBlackPointCompensationTransforms[intentIndex] = IccBlackPoint.BuildBlackPointCompensationTransform(blackPoint.Value, inverse: true);
            }
        }
    }

    private Vector4? GetBlackPoint(IccRenderingIntent intent, bool hasTrcModel)
    {
        IccDeviceClass deviceClass = _iccProfile.Header.DeviceClass;
        if (deviceClass == IccDeviceClass.DeviceLink
            || deviceClass == IccDeviceClass.Abstract
            || deviceClass == IccDeviceClass.NamedColor)
        {
            return null;
        }

        IccProfileHeader header = _iccProfile.Header;
        IColorTransform relativeDeviceToPcs = GetDeviceToPcsTransform(IccRenderingIntent.RelativeColorimetric);
        IColorTransform? relativePcsToXyz = GetPcsToXyzTransform(IccRenderingIntent.RelativeColorimetric);

        Vector4? blackPoint = null;
        switch (intent)
        {
            case IccRenderingIntent.Perceptual:
            case IccRenderingIntent.Saturation:
                {
                    Version? version = header.Version;
                    if (version == null || version.Major < 4)
                    {
                        if (hasTrcModel || _iccProfile.HasA2BLut(intent))
                        {
                            blackPoint = IccBlackPoint.GetDarkestColorantBlackPoint(header, GetDeviceToPcsTransform(intent), GetPcsToXyzTransform(intent));
                        }
                    }
                    else if (hasTrcModel)
                    {
                        blackPoint = IccBlackPoint.GetDarkestColorantBlackPoint(header, relativeDeviceToPcs, relativePcsToXyz);
                    }
                    else
                    {
                        blackPoint = IccBlackPoint.PerceptualBlack;
                    }

                    break;
                }
            case IccRenderingIntent.RelativeColorimetric:
                {
                    IccLutPipeline? perceptualOutput = _iccProfile.B2ALut0;
                    if (deviceClass == IccDeviceClass.Output && IccBlackPoint.IsInkColorSpace(header))
                    {
                        if (perceptualOutput != null && (hasTrcModel || _iccProfile.HasA2BLut(IccRenderingIntent.Perceptual)))
                        {
                            blackPoint = IccBlackPoint.GetPerceptualBlackPoint(header, GetPcsToLutTransform(perceptualOutput), relativeDeviceToPcs, relativePcsToXyz);
                        }
                    }
                    else if (hasTrcModel || _iccProfile.HasA2BLut(intent))
                    {
                        blackPoint = IccBlackPoint.GetDarkestColorantBlackPoint(header, relativeDeviceToPcs, relativePcsToXyz);
                    }

                    break;
                }
        }

        return blackPoint;
    }
}
