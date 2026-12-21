# Snap TODO

Items are numbered per section (section.item); removing an item never renumbers the others.

## 4. Snap architecture

- 4.1 Before main: split the mega classes: `SnapRasterizer` (867 lines), `SnapLayer` (result creation and rectangle math are not layer work), `SnapBlendFunctions` (558), `PdfSnapSurface.Image` (472).

## 6. Other

- 6.8 MAUI on raster targets, then back into `PdfPixel.slnx` (does not build now; `PdfPixel.Demo.Maui` and `PdfPixel.PdfPanel.Maui` are out of the solution and CI).
- 6.9 Restore user graphics, currently not wired in PDF Panel
