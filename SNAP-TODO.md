# Snap TODO

Item numbers are stable: removing an item never renumbers the others.

## Memory

1. Glyph stencils: `SnapGlyphStencilCache` is one per typeface in `PdfSnapCache`, unbounded until `Trim`; move to the pool with a byte capacity and a largest cached glyph size, `PdfSnapSurfaceParameters` disposing them. Glyph stencil cost on text-heavy pages (083014_hanrei).
2. One locking model for `PdfDocumentObjectCache` and the pool (the pool locks internally, the object cache relies on `DocumentLocker`).
49. Thumbnails are never let go: scrolling the thumbnails of an 800+ page document drains all memory. A thumbnail's cache is dropped when it becomes invisible. `PdfThumbnailViewModel.IsVisible = false` disposes its request; the WPF demo sets it only from the item's `Unloaded` (`DocumentTabView.xaml.cs`), which fires only when the ListBox virtualizes its items and never when the side panel is collapsed. Report invisibility from the viewport instead.

10 memory hungry page(s):
bug1791583.pdf.pdf                                           page 1       0.629 s peak     136.0 MB managed     126.6 MB | retained     94.9 MB
issue1905.pdf                                                page 1       0.257 s peak      99.7 MB managed     104.7 MB | retained     80.3 MB
issue12810.pdf                                               page 1       0.175 s peak      97.3 MB managed     104.2 MB | retained     75.6 MB
bug1077808.pdf.pdf                                           page 1       0.527 s peak      91.9 MB managed     104.2 MB | retained     87.2 MB
bug1753983.pdf.pdf                                           page 1       0.524 s peak      65.2 MB managed      70.7 MB | retained     42.4 MB
tiling-pattern-large-steps.pdf                               page 1       0.035 s peak      65.2 MB managed      72.3 MB | retained     66.0 MB
issue17981.pdf                                               page 1       0.187 s peak      58.2 MB managed      83.3 MB | retained     46.8 MB
issue14982.pdf                                               page 1       0.067 s peak      57.7 MB managed      62.2 MB | retained     52.0 MB
issue12295.pdf                                               page 1       0.257 s peak      56.7 MB managed      59.6 MB | retained     21.5 MB
issue9418.pdf                                                page 1       0.056 s peak      52.0 MB managed      66.4 MB | retained     52.2 MB

## Color

3. Separation `/None` paints nothing; Separation `/All` complements the tint on an additive output (gray `1 - tint`), both ignoring `alternateSpace` and `tintTransform`; a DeviceN whose names are all `/None` paints nothing, one mixing `/None` with other names stays as is (ISO 32000-2 8.6.6.4, 8.6.6.5). Test pages for all three.
4. ICCBased: parse and expose `/Range` (`PdfRange[]`, default [0 1] per component), used as the decode of images without `Decode` (Table 88) as Lab does; expose `/Metadata`.
5. DeviceN attributes (Table 70): `Subtype` (DeviceN, NChannel), `Colorants`, `Process` (`ColorSpace`, `Components`), `MixingHints` (`Solidities`, `PrintingOrder`, `DotGain`). Rendering keeps the alternate space and tint transform.
6. Missing `/ColorSpace` resolved from the component count the data defines: JPX from its header, JPEG from its SOF instead of DeviceRGB, CCITT and JBIG2 as 1 component; raw images are not drawn. `RawImageDecoder` guessing DeviceGray or DeviceRGB and the resolver's `defaultComponents = 3` go away.
7. Shadings and transparency groups expose their resolved color space, and against which resources it is resolved (`PdfShading.ColorSpaceReference` is internal, `PdfTransparencyGroup.ColorSpaceReference` cannot be resolved by a user). `PdfShading.GetContent` needs the resolved color space for meshes without a function and is cached per color space until then.
8. `PdfOutlineItem.Color` and the `PdfLayoutAttribute` colors (BackgroundColor, BorderColor, Color, TextDecorationColor) expose the components as written, converted only where drawn; `PdfRgbaColor` moves to the panel; `ParseHexColor` splits into the icon parser's and the Web interop's formats.
9. CMYK targets: black generation and undercolor removal on `PdfPaint`, DeviceRGB → DeviceCMYK (10.3.5) and DeviceGray → DeviceCMYK (10.3.4).
10. Black point compensation compensates toward a zero black inside the source half; its join between the source and destination halves gets a shape when a target needs it.
11. Transfer function applied only where the topmost object is fully opaque (alpha 1, Normal blend, no soft mask), the default one elsewhere.
12. One model for the transfer function on `PdfPaint`.
13. Transfer function through a lookup; 16-bit precision of the ICC TRC lookup.
14. Images: clamp Matte-recovered colors.
50. Overprint simulation (8.6.7): `OP`, `op` and `OPM` are parsed onto `PdfPaint.Overprint` and `PdfGraphicsState.OverprintMode` but never read; on an additive output a page using overprint renders in DeviceCMYK (or the output intent) and converts at the end, as `mutool draw` does.

## Performance

15. Against Skia, timings to refresh: 1-bit scans (issue1015, issue3999, issue10491, vesta, issue4872); pages without images (issue8019, issue4387, issue9418); paths (bug1791583); large inline image (bug1077808); other images (issue18208, issue1905, bug1703683_page2_reduced, bug1749563).
16. Type 3 image stencils rasterized once per quarter-pixel position.
17. Type 3 glyph recordings cached.
18. Knockout groups: pixels of an opaque Normal element composited as source over.
19. Group shape plane only for layers with a knockout ancestor.
20. Cache mask recordings.
21. Shading cache per execution context.
22. Cache source work repeated per tile (tiling period cells, shading grids).
23. `PdfImageRowResizeStep`: integer sums for codes, float sums for floats, instead of `double` for every format.
25. General vectorization of compositing for RGB and CMYK; storage layout.

## Snap architecture

26. Before main: split the mega classes: `SnapRasterizer` (867 lines), `SnapLayer` (result creation and rectangle math are not layer work), `SnapBlendFunctions` (558), `PdfSnapSurface.Image` (472).
27. Sources behind one interface; shading pattern as a shading source without a group layer.
28. `ExecuteCommandAsync` steps into recordings but not groups: a page group replays without yielding (thumbnails).
29. Page group as the surface's root.
30. Surface owns its root space, output conversion (in `ToImageSamples`) and converter cache.
31. `PdfSnapGrid` tolerance from float precision; reason for `CoordinateLimit`.

## Verification and testing

32. Before main: add the general compositor test beside the source-over one.
33. Before main: check Snap against the Gold goldens.
34. Before main: issue19624: Type 3 glyph bounds still computed wrong; an earlier "fix" removed the TODO without verifying.
35. Gray and CMYK blend path tests.
36. Device colors of objects (not groups) inside an ICC group convert through the device profile, not as the nearest ICC ancestor space with as many components (`SnapLayer.GetConverter`).
37. Gold differences not caused by the color work: issue18030 page 1, pr19449 page 1.
38. Verify that `IPdfExecutionObserver` is still used correctly: passed into the decoders, yielding between commands and between tile decodes.
51. issue14562, page 1: the mask renders with the wrong intensity/gradient.
52. issue16395: only pages 1–2 of 5 are rendered (mutool reports 5), with no failure; pages 3–5 keep their old RGBA goldens.
53. issue17061: wrong rendering found while eyeballing the full-run goldens; not investigated yet.

## Other

39. Before main: soft-mask content never reaches the content tree (`IsLocal` keeps it out; the zero-size surface skips `SetSoftMask`), so `IncludeSoftMaskContent` has no effect.
40. Before main: tiling pattern cells have no `Pattern` stream scope: in-place cells add page content once per cell position, window cells add none.
41. Before main: `DrawGroupContent` keeps an open text object: a `BT` inside group or pattern-cell content closes the outer one.
42. Quarter-turned images as the aligned case, in alignment (`GetImageArea`) and in sample placement, reading sample columns as rows.
43. Stroke adjustment (`SA`).
44. Fonts to substitute in the browser (Web panel), which has no system fonts.
45. Web on raster targets: canvas targets kept for reuse, `Write` marks dirty and `scheduleFrame` flushes, placeholder requests per visible page (does not build now).
46. MAUI on raster targets (does not build now).
47. `WpfPdfPanel` does not expose its `PdfPanelContext`; `WpfPanelScriptExecutor` reads `_context` by reflection for the state log.
48. Tiling windows are always isolated; cells with a non-Normal blend mode must be drawn in place (11.6.7 NOTE 1).
