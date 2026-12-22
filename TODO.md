# TODO

Open items by project. Levels in brackets are the ones given in the code comments.

## PdfPixel

- Forms and widget annotations: see [FORMS-TODO.md](FORMS-TODO.md)
- [MEDIUM] File specification: `/CI` collection items, with portable collections ([PdfFileSpecification.cs](PdfPixel/Files/PdfFileSpecification.cs))
- bug1978317.pdf fails to open: "catalog root not found" ([PdfDocument.cs](PdfPixel/PdfDocument.cs))
- ICCBased sRGB and gray profiles taken as standard: their colors go through the output intent or default color space of the device space instead of sRGB ([PdfIccColorSpaceConverter.cs](PdfPixel/Color/ColorSpace/PdfIccColorSpaceConverter.cs))
- ICCBased profiles taken as standard count as device spaces: ignored as DefaultRGB or DefaultGray, and replaced by an ancestor's color space as a group's `/CS` ([PdfResourceNode.cs](PdfPixel/Resources/PdfResourceNode.cs), [SnapLayerGroup.cs](PdfPixel.Snap/Transparency/SnapLayerGroup.cs))
- ICCBased: take the component count and the Lab scaling from `/N` and the profile, not from the alternate space ([PdfIccColorSpaceConverter.cs](PdfPixel/Color/ColorSpace/PdfIccColorSpaceConverter.cs))
- Transfer functions: DeviceGray painted into CMYK uses the gray function only and leaves C, M and Y alone ([SnapColorConverter.cs](PdfPixel.Snap/Color/SnapColorConverter.cs))

## PdfPixel.Color

- Standard sRGB and gray check is too loose: gamma 2.2 profiles are up to 9 levels off, the profile of issue17671.pdf up to 30 ([IccProfileAnalyzer.cs](PdfPixel.Color/Icc/IccProfileAnalyzer.cs))
- ICC lut8 and lut16: apply the matrix before the input tables ([IccLutTablePipeline.cs](PdfPixel.Color/Icc/IccLutTablePipeline.cs))
- ICC curves: inputs above 1 give 1 instead of the curve's end value ([PerChannelTrcTransform.cs](PdfPixel.Color/Transform/PerChannelTrcTransform.cs))

## PdfPixel.Jpx

- [MEDIUM] pclr and cmap boxes, palette-indexed images ([JpxHeaderParser.Boxes.cs](PdfPixel.Jpx/Parsing/JpxHeaderParser.Boxes.cs))
- [MEDIUM] RGN, region of interest ([JpxHeaderParser.Codestream.cs](PdfPixel.Jpx/Parsing/JpxHeaderParser.Codestream.cs))

## PdfPixel.PostScript

- [LOW] Early binding of `bind` ([PostScriptEvaluator.Flow.cs](PdfPixel.PostScript/PostScriptEvaluator.Flow.cs))
- Interpreter is about 20 times slower than a compiled function: 260 ns against 11 ns for `{ 360 mul sin 2 div exch 360 mul sin 2 div add }`; find out why ([PostScriptEvaluator.cs](PdfPixel.PostScript/PostScriptEvaluator.cs))
- `bitshift`: a shift by 32 or more gives the wrong result, and a right shift of a negative number shifts in ones instead of zeros; the compiler too ([PostScriptEvaluator.Math.cs](PdfPixel.PostScript/PostScriptEvaluator.Math.cs), [PostScriptExpressionCompiler.Logic.cs](PdfPixel.PostScript/Compiler/PostScriptExpressionCompiler.Logic.cs))
- `exit` and `stop`: the rest of the procedure still runs, and `exit` leaves all nested loops instead of the innermost ([PostScriptEvaluator.Flow.cs](PdfPixel.PostScript/PostScriptEvaluator.Flow.cs))
- `eq`: a string compared with a name or a number throws ([PostScriptString.cs](PdfPixel.PostScript/Tokens/PostScriptString.cs))
- `cvi` and `cvr`: a string operand throws instead of being read as a number ([PostScriptEvaluator.Math.cs](PdfPixel.PostScript/PostScriptEvaluator.Math.cs))
- `rand` gives 0 to 1 instead of an integer from 0 to 2147483647; `rrand` is missing ([PostScriptEvaluator.Math.cs](PdfPixel.PostScript/PostScriptEvaluator.Math.cs))
- Radix numbers (`16#FF`, `8#17`) are read as names ([PostScriptEvaluator.Tokenization.cs](PdfPixel.PostScript/PostScriptEvaluator.Tokenization.cs))
- Integers above 16777216 lose precision, being held as `float` ([PostScriptNumber.cs](PdfPixel.PostScript/Tokens/PostScriptNumber.cs))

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
