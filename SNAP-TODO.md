# Snap TODO

Items are numbered per section (section.item); removing an item never renumbers the others.

## 4. Snap architecture

- 4.1 Before main: split the mega classes: `SnapRasterizer` (867 lines), `SnapLayer` (result creation and rectangle math are not layer work), `SnapBlendFunctions` (558), `PdfSnapSurface.Image` (472).

## 6. Other

- 6.8 MAUI on raster targets, then back into `PdfPixel.slnx` (does not build now; `PdfPixel.Demo.Maui` and `PdfPixel.PdfPanel.Maui` are out of the solution and CI).
- 6.9 Restore user graphics, currently not wired in PDF Panel

## 9. Type 3 text command

- 9.5 Colored glyphs cached: a separate concept, keyed by the parts of `PdfPaint` the glyph inherits.

## 11. Performance

- 11.1 Measure what accounts for the 4 ms median page in the short Gold run, where half the pages are small crops with a few words: fixed per-page and per-document costs (parsing, resources, fonts, color converters, surface and layer setup) against drawing.
