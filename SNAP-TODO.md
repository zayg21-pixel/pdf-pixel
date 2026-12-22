# Snap TODO

Items are numbered per section (section.item); removing an item never renumbers the others.

## 4. Snap architecture

- 4.1 Comments say briefly what the code does; a "why" only where we deviate from the spec. Sweep every Snap comment (`///` and `//`) over two lines: trim it to the "what" unless it explains a spec deviation. Drop the comments on private methods whose name and signature already say it. Known long ones: `SnapPatchGrid.Create` (error-bound derivation), `DrawHostWithPaint`, `<param>` lists that repeat the summary (`SnapLayer.ComposeRow`, `PdfSnapSurface` constructors, `DrawImage`, `PdfSnapSurface.Export`, `SnapPatchTessellator`), the tolerance notes in `PdfSnapGrid`, `SnapRasterizer` and `SnapImagePlacement`; shorten the transfer-function deviation in `PdfSnapSurface.Painting`.

## 6. Other

- 6.8 MAUI on raster targets, then back into `PdfPixel.slnx` (does not build now; `PdfPixel.Demo.Maui` and `PdfPixel.PdfPanel.Maui` are out of the solution and CI).
- 6.9 Restore user graphics, currently not wired in PDF Panel
