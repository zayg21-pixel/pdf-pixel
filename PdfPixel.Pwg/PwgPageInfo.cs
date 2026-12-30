using System;

namespace PdfPixel.Pwg;

/// <summary>
/// A page of a PWG Raster file: its bitmap, and how it is printed.
/// </summary>
public sealed class PwgPageInfo
{
    /// <summary>
    /// Width of the page in pixels.
    /// </summary>
    public int Width { get; set; }

    /// <summary>
    /// Height of the page in pixels.
    /// </summary>
    public int Height { get; set; }

    /// <summary>
    /// Samples each pixel carries. Defaults to sRGB.
    /// </summary>
    public PwgColorType ColorType { get; set; }

    /// <summary>
    /// Bit depth of each sample: 8 or 16, or 1 for gray and black. Defaults to 8.
    /// </summary>
    public int BitDepth { get; set; } = 8;

    /// <summary>
    /// Pixels per inch across the page. Defaults to 300.
    /// </summary>
    public int HorizontalResolution { get; set; } = 300;

    /// <summary>
    /// Pixels per inch down the page. Defaults to 300.
    /// </summary>
    public int VerticalResolution { get; set; } = 300;

    /// <summary>
    /// Width of the page in points, or <see langword="null"/> for the width its pixels take at its resolution.
    /// </summary>
    public int? PageWidth { get; set; }

    /// <summary>
    /// Height of the page in points, or <see langword="null"/> for the height its pixels take at its resolution.
    /// </summary>
    public int? PageHeight { get; set; }

    /// <summary>
    /// PWG name of the media size, such as iso_a4_210x297mm, or <see langword="null"/> for the default of the printer.
    /// </summary>
    public string? PageSizeName { get; set; }

    /// <summary>
    /// Sides of the sheet printed on. Defaults to one.
    /// </summary>
    public PwgSides Sides { get; set; }

    /// <summary>
    /// Whether the page is on the back of its sheet. Ignored for a sheet printed on one side.
    /// </summary>
    public bool IsBackSide { get; set; }

    /// <summary>
    /// How the printer expects the bitmaps of back sides. Defaults to upright.
    /// </summary>
    public PwgSheetBack SheetBack { get; set; }

    /// <summary>
    /// Pixels holding content, or <see langword="null"/> when they are not known.
    /// </summary>
    public PwgContentBounds? ContentBounds { get; set; }

    /// <summary>
    /// Color black samples are printed in, or <see langword="null"/> for black.
    /// </summary>
    public PwgRgbColor? BlackColor { get; set; }

    /// <summary>
    /// Quality the page is printed at. Defaults to that of the printer.
    /// </summary>
    public PwgPrintQuality PrintQuality { get; set; }

    /// <summary>
    /// Number of copies of the page, or <see langword="null"/> for the default of the printer.
    /// </summary>
    public int? CopyCount { get; set; }

    /// <summary>
    /// Orientation of the page. Defaults to portrait.
    /// </summary>
    public PwgOrientation Orientation { get; set; }

    /// <summary>
    /// Name of the media color, or <see langword="null"/> for the default of the printer.
    /// </summary>
    public string? MediaColor { get; set; }

    /// <summary>
    /// Name of the media type, or <see langword="null"/> for the default of the printer.
    /// </summary>
    public string? MediaType { get; set; }

    /// <summary>
    /// Weight of the media in grams per square meter, or <see langword="null"/> for the default of the printer.
    /// </summary>
    public int? MediaWeight { get; set; }

    /// <summary>
    /// Source the media is taken from. Defaults to one the printer selects.
    /// </summary>
    public PwgMediaPosition MediaPosition { get; set; }

    /// <summary>
    /// Edge of the media fed first. Defaults to the short one.
    /// </summary>
    public PwgLeadingEdge LeadingEdge { get; set; }

    /// <summary>
    /// Whether a blank sheet is inserted before the page.
    /// </summary>
    public bool InsertSheet { get; set; }

    /// <summary>
    /// When the media is cut. Defaults to never.
    /// </summary>
    public PwgFinishingMoment CutMedia { get; set; }

    /// <summary>
    /// When the output is offset. Defaults to never.
    /// </summary>
    public PwgFinishingMoment OffsetOutput { get; set; }

    /// <summary>
    /// Name of the kind of content the printer optimizes for, or <see langword="null"/> for its default.
    /// </summary>
    public string? ContentOptimization { get; set; }

    /// <summary>
    /// Name of the rendering intent, or <see langword="null"/> for the default of the printer.
    /// </summary>
    public string? RenderingIntent { get; set; }

    /// <summary>
    /// USB identifier of the vendor <see cref="VendorData"/> is for, or <see langword="null"/> for none.
    /// </summary>
    public int? VendorIdentifier { get; set; }

    /// <summary>
    /// Data for the printers of a vendor, at most 1088 bytes.
    /// </summary>
    public ReadOnlyMemory<byte> VendorData { get; set; }

    /// <summary>
    /// Gets whether the printer expects the rows of the page mirrored left to right, as it may for a back side.
    /// </summary>
    public bool IsMirroredHorizontally
    {
        get
        {
            if (!IsBackSide)
            {
                return false;
            }

            switch (Sides)
            {
                case PwgSides.OneSided:
                {
                    return false;
                }
                case PwgSides.TwoSidedLongEdge:
                {
                    return SheetBack == PwgSheetBack.Rotated;
                }
                case PwgSides.TwoSidedShortEdge:
                {
                    return SheetBack == PwgSheetBack.Flipped || SheetBack == PwgSheetBack.ManualTumble;
                }
                default:
                {
                    throw new InvalidOperationException($"{Sides} is no valid value of {nameof(Sides)}.");
                }
            }
        }
    }

    /// <summary>
    /// Gets whether the printer expects the rows of the page from the bottom up, as it may for a back side.
    /// </summary>
    public bool IsMirroredVertically
    {
        get
        {
            if (!IsBackSide)
            {
                return false;
            }

            switch (Sides)
            {
                case PwgSides.OneSided:
                {
                    return false;
                }
                case PwgSides.TwoSidedLongEdge:
                {
                    return SheetBack == PwgSheetBack.Flipped || SheetBack == PwgSheetBack.Rotated;
                }
                case PwgSides.TwoSidedShortEdge:
                {
                    return SheetBack == PwgSheetBack.ManualTumble;
                }
                default:
                {
                    throw new InvalidOperationException($"{Sides} is no valid value of {nameof(Sides)}.");
                }
            }
        }
    }
}
