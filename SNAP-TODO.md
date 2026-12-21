# Snap TODO

Items are numbered per section (section.item); removing an item never renumbers the others.

## 4. Snap architecture

- 4.1 Comments say briefly what the code does; a "why" only where we deviate from the spec. Trim doc blocks that explain the implementation: `SnapPatchGrid.Create` (error-bound derivation), `DrawHostWithPaint`, `<param>` lists that repeat the summary (`SnapLayer.ComposeRow`, `PdfSnapSurface` constructors, `DrawImage`, `PdfSnapSurface.Export`, `SnapPatchTessellator`), the tolerance notes in `PdfSnapGrid`, `SnapRasterizer` and `SnapImagePlacement`; shorten the transfer-function deviation in `PdfSnapSurface.Painting`.
- 4.2 Rework every file over 400 lines unless it is one clean task:
  - `SnapRasterizer` (838): area coverage, pixel-center points (mesh triangles) and rectangles apart.
  - `SnapBlendFunctions` (761): 2–3 parts (separable, non-separable, blend math).
  - `PdfSnapSurface.Group` (582): the text object goes to `.Text`; bounds helpers out.
  - `PdfSnapSurface.Image` (486): image setup (area, sample selection, placement, masked painter) out of the surface; four `DrawImage` overloads.
  - `PdfSnapGrid` (428): shape and rectangle pixels, image grids, glyph placement and tolerances apart.
  - `SnapLayer` (407): result creation and rectangle math are not layer work.
  - Check `SnapLayer.Compose` (482: source rows and group rows) and `PdfSnapSurface.Type3` (407: raster and stencil paths).
- 4.3 Compositing kernels write each formula twice, a vector `<TLayout>` body and a scalar `…Components` loop, behind the same component-count switch (`SnapGroupCompositing`, `SnapElementCompositing`, `SnapKnockoutCompositing`, `SnapBlendFunctions`): one body per formula.
- 4.4 `SnapType3RasterCache` and `SnapType3StencilCache` differ only in the value type (`SnapGlyphStencilCache` wraps the same `PdfClockCache`): one cache.
- 4.5 `SnapShadingDraw` carries the same fields as `SnapShadingPainter` only to hand them on.
- 4.6 The nothing-to-paint checks (None color space, Pattern without a pattern) repeat in the group, shading and image paths.

## 6. Other

- 6.8 MAUI on raster targets, then back into `PdfPixel.slnx` (does not build now; `PdfPixel.Demo.Maui` and `PdfPixel.PdfPanel.Maui` are out of the solution and CI).
- 6.9 Restore user graphics, currently not wired in PDF Panel
