using PdfPixel.Commands;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// Returns the graphics to draw over a page, in its content coordinates, or <see langword="null"/> for none.
/// The page is drawn again when another recording is returned than the last time; a returned recording must not change.
/// </summary>
/// <param name="page">The page to draw over.</param>
public delegate PdfCommandRecorder? PdfPanelPageGraphicsProvider(PdfPanelFramePage page);
