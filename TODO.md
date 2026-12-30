# TODO

Open items by project. Levels in brackets are the ones given in the code comments.

## PdfPixel

- Forms and widget annotations: see [FORMS-TODO.md](FORMS-TODO.md)
- [MEDIUM] User text: ligatures, kerning, right-to-left text, vertical alignment and vertical writing ([PdfTextShaper.cs](PdfPixel/Text/PdfTextShaper.cs))
- [MEDIUM] File specification: `/CI` collection items, with portable collections ([PdfFileSpecification.cs](PdfPixel/Files/PdfFileSpecification.cs))

## PdfPixel.Fonts

- Investigate a single source for the resources that require a copyright notice, now in both [PdfPixel](PdfPixel/NOTICE.txt) and [PdfPixel.Fonts](PdfPixel.Fonts/NOTICE.txt): probably only PdfPixel.Fonts needs them, as they are used for fonts
- Investigate replacing the bundled URW++ fonts, the Standard 14 substitutes, with fonts under simpler license terms

## PdfPixel.Jpx

- [LOW] RGN, region of interest ([JpxHeaderParser.Codestream.cs](PdfPixel.Jpx/Parsing/JpxHeaderParser.Codestream.cs))

## PdfPixel.Tiff

- [LOW] Old-style JPEG: interchange streams holding tables only ([TiffOldJpegStreamBuilder.cs](PdfPixel.Tiff/Decoding/TiffOldJpegStreamBuilder.cs))
- [LOW] Old-style lossless JPEG, JPEGProc 14 ([TiffRowDecoder.Validation.cs](PdfPixel.Tiff/TiffRowDecoder.Validation.cs))
- [LOW] Planar YCbCr with subsampled chroma ([TiffRowDecoder.Validation.cs](PdfPixel.Tiff/TiffRowDecoder.Validation.cs))

## Export

- PNG as an extension method of `PdfImageSamples`, in place of `PdfImageSamplesPngEncoder`
- PWG Raster as an extension method of `PdfImageSamples`: sRGB, gray and CMYK
- PSD as an extension method of `PdfImageSamples`: gray, RGB and CMYK, with spot colorants as named channels and their display colors

## Printing

Printing on a device through the API of the platform, implemented by each panel.

- WPF: Windows printing
- MAUI: Android printing
- Web: browser printing
