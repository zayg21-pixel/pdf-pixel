# TODO

Open items by project. Levels in brackets are the ones given in the code comments.

## PdfPixel

- Forms and widget annotations: see [FORMS-TODO.md](FORMS-TODO.md)
- [MEDIUM] File specification: `/CI` collection items, with portable collections ([PdfFileSpecification.cs](PdfPixel/Files/PdfFileSpecification.cs))

## PdfPixel.Jpx

- [MEDIUM] pclr and cmap boxes, palette-indexed images ([JpxHeaderParser.Boxes.cs](PdfPixel.Jpx/Parsing/JpxHeaderParser.Boxes.cs))
- [MEDIUM] RGN, region of interest ([JpxHeaderParser.Codestream.cs](PdfPixel.Jpx/Parsing/JpxHeaderParser.Codestream.cs))

## PdfPixel.Tiff

- [LOW] Aperio YCbCr JPEG 2000, compression 33003 ([TiffChunkDecoder.cs](PdfPixel.Tiff/Decoding/TiffChunkDecoder.cs))
- [LOW] Old-style JPEG: interchange streams holding tables only ([TiffOldJpegStreamBuilder.cs](PdfPixel.Tiff/Decoding/TiffOldJpegStreamBuilder.cs))
- [LOW] Old-style lossless JPEG, JPEGProc 14 ([TiffRowDecoder.Validation.cs](PdfPixel.Tiff/TiffRowDecoder.Validation.cs))
- [LOW] 24-bit floating-point samples ([TiffRowDecoder.Validation.cs](PdfPixel.Tiff/TiffRowDecoder.Validation.cs))
- [LOW] Planar YCbCr with subsampled chroma ([TiffRowDecoder.Validation.cs](PdfPixel.Tiff/TiffRowDecoder.Validation.cs))

## Printing

- Snap export target: the root keeps the color components of the page, spots included, instead of mixing the spots
- Public ink list of a page: name and display color of each component, in channel order, available before the surface is created
- Choice of components: all inks of the page, or only those the device has, the other spots mixed
- PWG Raster writer over the export target (8 and 16 bits; sRGB, gray, CMYK, DeviceN)
- IPP Everywhere client: read the printer's capabilities, stream the pages
- Test: a page with spots drawn onto a root with the same spots

## PdfPixel.Snap

- Separations preview: turn individual color components (process and spot) on and off
- A render cancelled while a colored Type 3 glyph is drawn leaks the glyph's memory block ([PdfSnapSurface.Type3.cs](PdfPixel.Snap/PdfSnapSurface.Type3.cs))

## PdfPixel.PdfPanel

- Restore user graphics: `OnPanelPageRendered` and `OnPanelRendered` are never called ([PdfPanelRenderer.cs](PdfPixel.PdfPanel/Rendering/PdfPanelRenderer.cs))
- [MEDIUM] Draw dynamic annotations without the document locker when their recording reads nothing from the document ([PdfPanelTiles.cs](PdfPixel.PdfPanel/Rendering/PdfPanelTiles.cs))

## PdfPixel.PdfPanel.Wpf

- Draw the user graphics of `PanelInterface` as native overlays, also on `RequestRedraw` and `RequestPresent` ([WpfPdfPanel.cs](PdfPixel.PdfPanel.Wpf/WpfPdfPanel.cs))

## PdfPixel.PdfPanel.Web

- [MEDIUM] Supply fonts to substitute; the browser has no system fonts ([PdfPanelInterop.cs](PdfPixel.PdfPanel.Web/PdfPanelInterop.cs))

## PdfPixel.PdfPanel.Maui, PdfPixel.Demo.Maui

- Migrate to raster targets (does not build now)
- Return both projects to `PdfPixel.slnx` and CI

## PdfPixel.Diagnostics

- Remove the temporary issue17190 memory probe ([MemorySampler.cs](PdfPixel.Diagnostics/MemorySampler.cs))

## PdfPixel.Diagnostics.Cli

- Remove the temporary font resolution check ([FontResolutionCheck.cs](PdfPixel.Diagnostics.Cli/FontResolutionCheck.cs)) and its hook ([Program.cs](PdfPixel.Diagnostics.Cli/Program.cs))

## PdfPixel.PanelDiagnostics

- Rework to the shape of `PdfPixel.Diagnostics`: a library and a CLI project
- Remove the temporary `PDFPIXEL_TILE_SIZE` override ([PanelOpenDocument.cs](PdfPixel.PanelDiagnostics/Utilities/PanelOpenDocument.cs))

## PdfPixel.Gold

- Compare snapshots in any pixel layout ([ImageUtilities.cs](PdfPixel.Gold/Utilities/ImageUtilities.cs))

## PdfPixel.ResourceGenerator

- Does not build, which breaks the solution build and CI: `PdfCMapScanner.Scan` takes a span ([CmapSourceParser.cs](PdfPixel.ResourceGenerator/Cmaps/CmapSourceParser.cs), [CidToUnicodeFromPdfCMapGenerator.cs](PdfPixel.ResourceGenerator/Encodings/CidToUnicodeFromPdfCMapGenerator.cs))

## PdfPixel.Tests

- Split into dedicated test projects

## PdfPixel.Jpx.Test

- [MEDIUM] Cover RGN ([JpxDecodingTests.cs](PdfPixel.Jpx.Test/JpxDecodingTests.cs))
- [MEDIUM] Cover grayscale, 4-component, signed and non-8-bit images ([JpxDecodingTests.cs](PdfPixel.Jpx.Test/JpxDecodingTests.cs))

## Solution

- CA2000 (dispose objects before losing scope) is suppressed; improve the code instead ([.editorconfig](.editorconfig))
