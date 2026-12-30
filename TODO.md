# TODO

Open items by project. Levels in brackets are the ones given in the code comments.

## PdfPixel

- Forms and widget annotations: see [FORMS-TODO.md](FORMS-TODO.md)
- [MEDIUM] User text: ligatures, kerning, right-to-left text, vertical alignment and vertical writing ([PdfTextShaper.cs](PdfPixel/Text/PdfTextShaper.cs))
- [MEDIUM] File specification: `/CI` collection items, with portable collections ([PdfFileSpecification.cs](PdfPixel/Files/PdfFileSpecification.cs))
- Draw our own annotation icons in place of the Material Symbols ones, which require a notice ([AnnotationIcons.xml](PdfPixel/EmbeddedData/AnnotationIcons.xml))

## PdfPixel.Fonts

- Investigate a single source for the resources that require a copyright notice, now in both [PdfPixel](PdfPixel/NOTICE.txt) and [PdfPixel.Fonts](PdfPixel.Fonts/NOTICE.txt): probably only PdfPixel.Fonts needs them, as they are used for fonts
- Investigate generating our own Standard 14 substitutes in place of the bundled URW++ fonts, which would drop their notice

## PdfPixel.Jpx

- [LOW] RGN, region of interest ([JpxHeaderParser.Codestream.cs](PdfPixel.Jpx/Parsing/JpxHeaderParser.Codestream.cs))

## PdfPixel.Tiff

- [LOW] Old-style JPEG: interchange streams holding tables only ([TiffOldJpegStreamBuilder.cs](PdfPixel.Tiff/Decoding/TiffOldJpegStreamBuilder.cs))
- [LOW] Old-style lossless JPEG, JPEGProc 14 ([TiffRowDecoder.Validation.cs](PdfPixel.Tiff/TiffRowDecoder.Validation.cs))
- [LOW] Planar YCbCr with subsampled chroma ([TiffRowDecoder.Validation.cs](PdfPixel.Tiff/TiffRowDecoder.Validation.cs))

## Printing

Printing on a device through the API of the platform, implemented by each panel.

- WPF: Windows printing
- MAUI: Android printing
- Web: browser printing
