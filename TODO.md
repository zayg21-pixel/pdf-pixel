# TODO

Open items by project. Levels in brackets are the ones given in the code comments.

## PdfPixel

- Forms and widget annotations: see [FORMS-TODO.md](FORMS-TODO.md)
- User text: the canvas draws none, and `DrawShapedTextCommand` takes shaped glyphs only, so the caller shapes and scales the text; add high-level text drawing to `PdfCanvas`, connected to font substitution ([PdfCanvas.cs](PdfPixel/Canvas/PdfCanvas.cs))
- `PdfCanvas`: add the missing layers API ([PdfCanvas.cs](PdfPixel/Canvas/PdfCanvas.cs))
- [MEDIUM] File specification: `/CI` collection items, with portable collections ([PdfFileSpecification.cs](PdfPixel/Files/PdfFileSpecification.cs))

## PdfPixel.Jpx

- [LOW] RGN, region of interest ([JpxHeaderParser.Codestream.cs](PdfPixel.Jpx/Parsing/JpxHeaderParser.Codestream.cs))

## PdfPixel.Tiff

- [LOW] Old-style JPEG: interchange streams holding tables only ([TiffOldJpegStreamBuilder.cs](PdfPixel.Tiff/Decoding/TiffOldJpegStreamBuilder.cs))
- [LOW] Old-style lossless JPEG, JPEGProc 14 ([TiffRowDecoder.Validation.cs](PdfPixel.Tiff/TiffRowDecoder.Validation.cs))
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

- [MEDIUM] Draw dynamic annotations without the document locker when their recording reads nothing from the document ([PdfPanelTiles.cs](PdfPixel.PdfPanel/Rendering/PdfPanelTiles.cs))

## PdfPixel.PdfPanel.Maui, PdfPixel.Demo.Maui

- Migrate to raster targets (does not build now)
- Return both projects to `PdfPixel.slnx` and CI

## PdfPixel.Examples

- Canvas example: record multiple graphics, text and layers included, through `PdfCanvas`, then draw the recording on a Snap surface; blocked by the text and layers of `PdfCanvas`

## PdfPixel.Tests

- Feature tests of the canvas, geometry, Snap, core and panel: one small case per feature with an exact expected result
