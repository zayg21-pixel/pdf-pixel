using PdfPixel.Imaging.Processing.Pipeline;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.Imaging;

/// <summary>
/// Converts pixels from the layout of one <see cref="PdfImageSamples"/> into the layout of another, whole rows or runs
/// of any number of pixels starting on a byte. A source without alpha is opaque; a target without alpha receives
/// premultiplied colors, as composited over black.
/// </summary>
public sealed class PdfImageSamplesConverter
{
    private const int BitsPerByte = 8;
    private const int ShortBitsPerComponent = 16;
    private const int FloatBitsPerComponent = 32;

    private readonly IPdfImageRowProcessingStep[] _steps;
    private byte[] _buffer = [];

    /// <summary>
    /// Initializes a converter from the layout of <paramref name="source"/> to the layout of <paramref name="target"/>:
    /// their format, bit depth, channels and premultiplication.
    /// </summary>
    /// <exception cref="ArgumentException">The target holds a color component or colorant the source does not.</exception>
    public PdfImageSamplesConverter(PdfImageSamples source, PdfImageSamples target)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        if (target == null)
        {
            throw new ArgumentNullException(nameof(target));
        }

        foreach (PdfImageChannel channel in target.Channels)
        {
            if (!channel.IsAlpha && IndexOf(source.Channels, channel) < 0)
            {
                throw new ArgumentException($"The source samples hold no channel {channel}.", nameof(target));
            }
        }

        _steps = CreateSteps(source, target);
    }

    /// <summary>
    /// Converts the pixels of <paramref name="source"/>, in the source layout, into <paramref name="target"/>, in the
    /// target layout: as many as fit both, the padding after the last pixel of a row included.
    /// </summary>
    public void Convert(in ReadOnlySpan<byte> source, in Span<byte> target)
    {
        if (_steps.Length == 0)
        {
            source.Slice(0, Math.Min(source.Length, target.Length)).CopyTo(target);
        }
        else
        {
            RunSteps(source, target);
        }
    }

    /// <summary>
    /// Runs the steps over <paramref name="source"/>: the first reads it, every step but the last writes into the
    /// buffer, its output starting where its input does, and the last writes into <paramref name="target"/>.
    /// </summary>
    private void RunSteps(in ReadOnlySpan<byte> source, in Span<byte> target)
    {
        int lastStep = _steps.Length - 1;
        int length = source.Length;
        int longest = 0;

        for (int stepIndex = 0; stepIndex < lastStep; stepIndex++)
        {
            length = _steps[stepIndex].GetOutputLength(length);
            longest = Math.Max(longest, length);
        }

        if (_buffer.Length < longest)
        {
            _buffer = new byte[longest];
        }

        ReadOnlySpan<byte> input = source;
        length = source.Length;

        for (int stepIndex = 0; stepIndex < lastStep; stepIndex++)
        {
            length = _steps[stepIndex].GetOutputLength(length);
            Span<byte> output = _buffer.AsSpan(0, length);
            _steps[stepIndex].Process(input, output);
            input = output;
        }

        _steps[lastStep].Process(input, target);
    }

    /// <summary>
    /// Returns the steps from the layout of <paramref name="source"/> to the layout of <paramref name="target"/>: to
    /// float, an opaque alpha the source lacks, a change of premultiplication on the target's components followed by
    /// alpha, to integer, and the target's channel order; each only when the layouts need it. Samples that do not fill
    /// whole bytes are put in the target's channel order before they are packed.
    /// </summary>
    private static IPdfImageRowProcessingStep[] CreateSteps(PdfImageSamples source, PdfImageSamples target)
    {
        List<IPdfImageRowProcessingStep> steps = [];
        List<PdfImageChannel> channels = [.. source.Channels];
        bool keepsIntegers = KeepsIntegers(source, target);
        var stepFormat = PdfImageSampleFormat.Float;
        int stepBitsPerComponent = FloatBitsPerComponent;

        if (keepsIntegers)
        {
            stepFormat = PdfImageSampleFormat.Integer;
            stepBitsPerComponent = source.BitsPerComponent;
        }
        else if (source.Format == PdfImageSampleFormat.Integer)
        {
            steps.Add(new PdfImageRowUnpackStep(source.BitsPerComponent));
        }

        if (target.HasAlpha && !source.HasAlpha)
        {
            steps.Add(new PdfImageRowOpaqueAlphaStep(channels.Count, stepFormat, stepBitsPerComponent));
            channels.Add(PdfImageChannel.Alpha);
        }

        if (ChangesPremultiplication(source, target))
        {
            List<PdfImageChannel> componentsAndAlpha = [];

            foreach (PdfImageChannel channel in target.Channels)
            {
                if (!channel.IsAlpha)
                {
                    componentsAndAlpha.Add(channel);
                }
            }

            int componentCount = componentsAndAlpha.Count;
            componentsAndAlpha.Add(PdfImageChannel.Alpha);
            AddChannelMap(steps, channels, componentsAndAlpha, stepFormat, stepBitsPerComponent);

            if (source.IsPremultiplied)
            {
                steps.Add(new PdfImageRowUnpremultiplyStep(componentCount, stepFormat, stepBitsPerComponent));
            }
            else
            {
                steps.Add(new PdfImageRowPremultiplyStep(componentCount, stepFormat, stepBitsPerComponent));
            }
        }

        if (!keepsIntegers && target.Format == PdfImageSampleFormat.Integer)
        {
            if (target.BitsPerComponent % BitsPerByte != 0)
            {
                AddChannelMap(steps, channels, target.Channels, stepFormat, stepBitsPerComponent);
            }

            steps.Add(new PdfImageRowPackStep(target.BitsPerComponent));
        }

        AddChannelMap(steps, channels, target.Channels, target.Format, target.BitsPerComponent);

        return [.. steps];
    }

    /// <summary>
    /// Returns whether the samples stay integers throughout: at the same bit depth on both sides, 8 and 16-bit ones
    /// always, and others when they are only copied.
    /// </summary>
    private static bool KeepsIntegers(PdfImageSamples source, PdfImageSamples target)
    {
        if (source.Format != PdfImageSampleFormat.Integer
            || target.Format != PdfImageSampleFormat.Integer
            || source.BitsPerComponent != target.BitsPerComponent)
        {
            return false;
        }

        return source.BitsPerComponent == BitsPerByte
            || source.BitsPerComponent == ShortBitsPerComponent
            || (source.Channels.SequenceEqual(target.Channels) && !ChangesPremultiplication(source, target));
    }

    /// <summary>
    /// Returns whether the target's color channels need the premultiplication of a source with alpha changed: into the
    /// target's, or into premultiplied colors for a target without alpha.
    /// </summary>
    private static bool ChangesPremultiplication(PdfImageSamples source, PdfImageSamples target)
    {
        bool targetIsPremultiplied = target.IsPremultiplied || !target.HasAlpha;
        bool targetHasColors = target.Channels.Any(channel => !channel.IsAlpha);

        return source.HasAlpha && targetHasColors && source.IsPremultiplied != targetIsPremultiplied;
    }

    /// <summary>
    /// Adds the step reordering <paramref name="channels"/>, the pixels' channels so far, into
    /// <paramref name="targetChannels"/>, unless they are already in that order.
    /// </summary>
    private static void AddChannelMap(
        List<IPdfImageRowProcessingStep> steps,
        List<PdfImageChannel> channels,
        IReadOnlyList<PdfImageChannel> targetChannels,
        PdfImageSampleFormat format,
        int bitsPerComponent)
    {
        var inputChannels = new int[targetChannels.Count];
        bool isIdentity = targetChannels.Count == channels.Count;

        for (int channel = 0; channel < inputChannels.Length; channel++)
        {
            inputChannels[channel] = IndexOf(channels, targetChannels[channel]);
            isIdentity = isIdentity && inputChannels[channel] == channel;
        }

        if (!isIdentity)
        {
            steps.Add(new PdfImageRowChannelMapStep(channels.Count, inputChannels, format, bitsPerComponent));
            channels.Clear();
            channels.AddRange(targetChannels);
        }
    }

    private static int IndexOf(IReadOnlyList<PdfImageChannel> channels, in PdfImageChannel channel)
    {
        for (int index = 0; index < channels.Count; index++)
        {
            if (channels[index] == channel)
            {
                return index;
            }
        }

        return -1;
    }
}
