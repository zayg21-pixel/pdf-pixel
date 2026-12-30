using PdfPixel.Color.Icc;
using PdfPixel.Color.Transform;
using PdfPixel.Objects;
using System;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// The ICCBased color space: color values are components whose meaning is given by an embedded
/// ICC profile.
/// </summary>
public sealed class PdfIccColorSpaceConverter : PdfColorSpaceConverter
{
    private readonly IccProfileTransform? _iccTransform;
    private readonly IColorTransform? _encodeTransform;
    private readonly IColorTransform? _decodeTransform;

    internal PdfIccColorSpaceConverter(int n, PdfColorSpaceConverter? alternate, IccProfile? profile, float[]? range, PdfMetadata? metadata)
    {
        Profile = profile;
        Metadata = metadata;
        Components = n;

        if (alternate != null && alternate.Components == n)
        {
            Alternate = alternate;
        }
        else
        {
            Alternate = GetDeviceColorSpace(n) ?? PdfDeviceRgbColorSpaceConverter.Instance;
        }

        if (range?.Length == n * 2)
        {
            var componentRanges = new PdfRange[n];

            for (int componentIndex = 0; componentIndex < n; componentIndex++)
            {
                componentRanges[componentIndex] = new PdfRange(range[componentIndex * 2], range[(componentIndex * 2) + 1]);
            }

            ComponentRanges = componentRanges;
        }

        if (profile != null && profile.ChannelsCount == n)
        {
            _iccTransform = new IccProfileTransform(profile);

            if (profile.Header.ColorSpace == IccColorSpace.Lab)
            {
                PdfRange[] ranges = ComponentRanges ?? PdfLabColorSpaceConverter.ProfileRanges;
                _encodeTransform = PdfLabEncoding.CreateEncodeTransform(ranges);
                _decodeTransform = PdfLabEncoding.CreateDecodeTransform(ranges);
            }
        }
    }

    internal PdfIccColorSpaceConverter(int n, PdfColorSpaceConverter? alternate, byte[]? iccProfileBytes, float[]? range, PdfMetadata? metadata)
        : this(n, alternate, GetProfile(iccProfileBytes), range, metadata)
    {
        ProfileData = iccProfileBytes;
    }

    /// <summary>
    /// Initializes an ICCBased color space with the components of <paramref name="profile"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The profile has neither 1, 3 nor 4 channels.</exception>
    public PdfIccColorSpaceConverter(IccProfile profile)
        : this(GetChannelCount(profile), null, profile, range: null, metadata: null)
    {
    }

    /// <summary>
    /// Initializes an ICCBased color space with the components of the ICC profile <paramref name="profileData"/> holds.
    /// </summary>
    /// <exception cref="ArgumentException">The profile has neither 1, 3 nor 4 channels.</exception>
    public PdfIccColorSpaceConverter(byte[] profileData)
        : this(IccProfile.Parse(profileData))
    {
        ProfileData = profileData;
    }

    /// <summary>
    /// Gets the embedded ICC profile, or null when the space carries none or it could not be parsed.
    /// </summary>
    public IccProfile? Profile { get; }

    /// <summary>
    /// Gets the bytes of the embedded ICC profile, or null when the space carries none or was created from a parsed
    /// profile.
    /// </summary>
    public byte[]? ProfileData { get; }

    /// <summary>
    /// Gets the metadata stream of the profile (/Metadata), or <see langword="null"/> when absent.
    /// </summary>
    public PdfMetadata? Metadata { get; }

    /// <inheritdoc />
    public override int Components { get; }

    /// <inheritdoc />
    public override bool IsDevice => false;

    /// <summary>
    /// Gets the alternate color space (/Alternate), or the device space with the same number of components when absent
    /// or of another number of components.
    /// </summary>
    public PdfColorSpaceConverter Alternate { get; }

    /// <summary>
    /// Gets the range of each component (/Range), or null when absent and every component spans [0 1].
    /// </summary>
    public override PdfRange[]? ComponentRanges { get; }

    /// <summary>
    /// Determines whether an ICCBased color space can have <paramref name="componentCount"/> components (/N).
    /// </summary>
    internal static bool IsValidComponentCount(int componentCount)
        => componentCount == 1 || componentCount == 3 || componentCount == 4;

    private static int GetChannelCount(IccProfile profile)
    {
        if (profile == null)
        {
            throw new ArgumentNullException(nameof(profile));
        }

        int channelCount = profile.ChannelsCount;

        if (!IsValidComponentCount(channelCount))
        {
            throw new ArgumentException("An ICCBased color space has 1, 3 or 4 components.", nameof(profile));
        }

        return channelCount;
    }

    private static IccProfile? GetProfile(byte[]? bytes)
    {
        if (bytes == null)
        {
            return null;
        }

#pragma warning disable CA1031
        try
        {
            return IccProfile.Parse(bytes);
        }
        catch (Exception)
        {
#if DEBUG
            throw;
#else
            return null;
#endif
        }
#pragma warning restore RCS1075
    }

    /// <inheritdoc />
    public override ChainedColorTransform? GetProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation)
    {
        if (_iccTransform == null)
        {
            return GetAlternateProfileConnectionTransform(mapping, renderingIntent, useBlackPointCompensation);
        }
        else
        {
            ChainedColorTransform iccPipeline = _iccTransform.GetIntentToXyzTransform(renderingIntent.ToIccRenderingIntent(), useBlackPointCompensation);
            return new ChainedColorTransform(_encodeTransform, iccPipeline);
        }
    }

    /// <inheritdoc />
    public override ChainedColorTransform? GetFromProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation)
    {
        if (_iccTransform == null)
        {
            return GetAlternateFromProfileConnectionTransform(mapping, renderingIntent, useBlackPointCompensation);
        }
        else
        {
            ChainedColorTransform? iccPipeline = _iccTransform.GetXyzToDeviceTransform(renderingIntent.ToIccRenderingIntent(), useBlackPointCompensation);

            if (iccPipeline != null)
            {
                return new ChainedColorTransform(iccPipeline, _decodeTransform);
            }
            else
            {
                return GetAlternateFromProfileConnectionTransform(mapping, renderingIntent, useBlackPointCompensation);
            }
        }
    }

    /// <summary>
    /// Returns the transform of the alternate space to the profile connection space: through the color space
    /// <paramref name="mapping"/> maps it to, which interprets its own device color spaces as they are, otherwise
    /// through the alternate itself.
    /// </summary>
    private ChainedColorTransform? GetAlternateProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation)
    {
        PdfColorSpaceConverter? mappedColorSpace = mapping.Find(Alternate);

        if (mappedColorSpace == null)
        {
            return Alternate.GetProfileConnectionTransform(mapping, renderingIntent, useBlackPointCompensation);
        }
        else
        {
            return mappedColorSpace.GetProfileConnectionTransform(PdfDeviceColorMapping.None, renderingIntent, useBlackPointCompensation);
        }
    }

    /// <summary>
    /// Returns the transform of the profile connection space to the alternate space: through the color space
    /// <paramref name="mapping"/> maps it to, which interprets its own device color spaces as they are, otherwise
    /// through the alternate itself.
    /// </summary>
    private ChainedColorTransform? GetAlternateFromProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation)
    {
        PdfColorSpaceConverter? mappedColorSpace = mapping.Find(Alternate);

        if (mappedColorSpace == null)
        {
            return Alternate.GetFromProfileConnectionTransform(mapping, renderingIntent, useBlackPointCompensation);
        }
        else
        {
            return mappedColorSpace.GetFromProfileConnectionTransform(PdfDeviceColorMapping.None, renderingIntent, useBlackPointCompensation);
        }
    }
}
