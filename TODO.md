# TODO

Open items by project. Levels in brackets are the ones given in the code comments.

## PdfPixel

- Forms and widget annotations: see [FORMS-TODO.md](FORMS-TODO.md)
- [HIGH] issue18062 renders incorrect characters ([PdfCidFont.cs](PdfPixel/Fonts/PdfCidFont.cs))
- [MEDIUM] Decode JPX color and opacity with one reader, so packet headers are parsed once ([JpxImageDecoder.cs](PdfPixel/Imaging/Decoding/JpxImageDecoder.cs))
- [MEDIUM] Hide action: field-name targets, with widgets ([PdfHideAction.cs](PdfPixel/Actions/PdfHideAction.cs))
- [MEDIUM] File specification: `/CI` collection items, with portable collections ([PdfFileSpecification.cs](PdfPixel/Files/PdfFileSpecification.cs))
- [LOW] Widget annotation is not fully implemented ([PdfAnnotation.cs](PdfPixel/Annotations/PdfAnnotation.cs))
- [LOW] Choice field: measure the option layout with the field's font and appearance ([PdfChoiceFormField.cs](PdfPixel/Forms/PdfChoiceFormField.cs))
- [LOW] Text field: measure the text layout with the field's font and appearance ([PdfTextFormField.cs](PdfPixel/Forms/PdfTextFormField.cs))
- Tint transform: evaluate the function without copying its input and result ([PdfTintColorTransform.cs](PdfPixel/Color/Transform/PdfTintColorTransform.cs))

## PdfPixel.Color

- [LOW] Parse ICC A2B and B2A tags on first use; keep the CLUT once ([IccLutPipeline.cs](PdfPixel.Color/Icc/IccLutPipeline.cs))

## PdfPixel.Jbig2

- [MEDIUM] Random-access organization ([Jbig2SegmentParser.cs](PdfPixel.Jbig2/Parsing/Jbig2SegmentParser.cs))
- [LOW] Symbol dictionary: retained and reused contexts ([Jbig2SymbolDictionaryDecoder.cs](PdfPixel.Jbig2/Decoding/Jbig2SymbolDictionaryDecoder.cs))
- [LOW] Symbol dictionary: Huffman coding with REFAGGNINST > 1 ([Jbig2SymbolDictionaryDecoder.cs](PdfPixel.Jbig2/Decoding/Jbig2SymbolDictionaryDecoder.cs))

## PdfPixel.Jpx

- [HIGH] Apply the COC overrides: precincts, code blocks, decomposition levels ([JpxPrecinctHelper.cs](PdfPixel.Jpx/Packets/JpxPrecinctHelper.cs)) and wavelet ([JpxInverseDwtFactory.cs](PdfPixel.Jpx/Decoding/JpxInverseDwtFactory.cs))
- [HIGH] POC, progression order change ([JpxHeaderParser.cs](PdfPixel.Jpx/Parsing/JpxHeaderParser.cs))
- [HIGH] PPM and PPT, packed packet headers ([JpxHeaderParser.cs](PdfPixel.Jpx/Parsing/JpxHeaderParser.cs))
- [MEDIUM] pclr and cmap boxes, palette-indexed images ([JpxHeaderParser.cs](PdfPixel.Jpx/Parsing/JpxHeaderParser.cs))
- [MEDIUM] RGN, region of interest ([JpxHeaderParser.cs](PdfPixel.Jpx/Parsing/JpxHeaderParser.cs))

## PdfPixel.PostScript

- [LOW] Early binding of `bind` ([PostScriptEvaluator.Flow.cs](PdfPixel.PostScript/PostScriptEvaluator.Flow.cs))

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

## PdfPixel.Tests

- [MEDIUM] JPX: cover RGN ([JpxDecodingTests.cs](PdfPixel.Tests/Imaging/Jpx/JpxDecodingTests.cs))
- [MEDIUM] JPX: cover grayscale, 4-component, signed and non-8-bit images ([JpxDecodingTests.cs](PdfPixel.Tests/Imaging/Jpx/JpxDecodingTests.cs))

## Solution

- CA2000 (dispose objects before losing scope) is suppressed; improve the code instead ([.editorconfig](.editorconfig))
