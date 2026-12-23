using System;

namespace PdfPixel.Color.Icc;

/// <summary>
/// Samples the inverse of a tone reproduction curve of any type.
/// </summary>
internal static class IccTrcInverseSampler
{
    private const int SampleCount = 4096;
    private const int CurveSampleCount = SampleCount * 4;

    /// <summary>
    /// Samples the inverse of <paramref name="trc"/>, a non-decreasing curve. The inverse maps each output value to
    /// the smallest input the curve reaches it at, values below the curve's start to 0, values above its end to 1.
    /// </summary>
    /// <param name="trc">The curve to invert.</param>
    /// <returns>The inverse curve.</returns>
    public static IccSampledTrc Sample(IIccTrc trc)
    {
        // The curve is evaluated once at a higher density and kept non-decreasing; each output value is then
        // interpolated between the two curve samples around it in one sweep.
        var curve = new float[CurveSampleCount];
        float highest = float.MinValue;

        for (int index = 0; index < CurveSampleCount; index++)
        {
            highest = Math.Max(highest, trc.Evaluate(index / (float)(CurveSampleCount - 1)));
            curve[index] = highest;
        }

        var inverse = new float[SampleCount];
        int curveIndex = 0;

        for (int index = 0; index < SampleCount; index++)
        {
            float value = index / (float)(SampleCount - 1);

            if (value <= curve[0])
            {
                inverse[index] = 0f;
            }
            else if (value >= curve[CurveSampleCount - 1])
            {
                inverse[index] = 1f;
            }
            else
            {
                while (curve[curveIndex + 1] < value)
                {
                    curveIndex++;
                }

                float span = curve[curveIndex + 1] - curve[curveIndex];
                float fraction = (span > 0f) ? (value - curve[curveIndex]) / span : 0f;
                inverse[index] = (curveIndex + fraction) / (CurveSampleCount - 1);
            }
        }

        return new IccSampledTrc(inverse);
    }
}
