using PdfPixel.Color.ColorSpace;
using PdfPixel.Imaging.Export;
using System.IO;

namespace PdfPixel.Imaging;

/// <summary>
/// Export of <see cref="PdfImageSamples"/> to image files.
/// </summary>
public static class PdfImageSamplesExtensions
{
    /// <inheritdoc cref="PdfImageSamplesPngExport.Write"/>
    public static void WritePng(this PdfImageSamples samples, Stream output, PdfColorSpaceConverter? colorSpace, PdfImageSamplesPngOptions options)
        => PdfImageSamplesPngExport.Write(samples, output, colorSpace, options);

    /// <inheritdoc cref="PdfImageSamplesPsdExport.Write"/>
    public static void WritePsd(this PdfImageSamples samples, Stream output, PdfColorSpaceConverter? colorSpace, PdfImageSamplesPsdOptions options)
        => PdfImageSamplesPsdExport.Write(samples, output, colorSpace, options);
}
