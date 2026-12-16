namespace PdfPixel.Jpx.Packets;

/// <summary>
/// Pre-computed layout for one (component, resolution, subbandIndex) within the precinct state array.
/// </summary>
internal struct JpxSubbandLayout
{
    public int BaseOffset;
    public int PrecinctsX;
    public int PrecinctsY;
}
