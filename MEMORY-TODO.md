# Memory

One `PdfMemoryPool` per document for every large buffer, counted per category: 0–31 PdfPixel (`PdfMemoryCategory`), 32–63 Snap (`PdfSnapMemoryCategory`), 64–127 other uses.

Measure with `PdfPixel.PanelDiagnostics <pdf> <script> --profile memory`: peak private memory, live memory after full collections, what is retained at the end, pool statistics, and large object heap allocations by type and caller. Compare two runs each.

## Open

| # | Item |
|---|---|
| 1 | Glyph stencils: `SnapGlyphStencilCache` is one per typeface in `CommandCache`, never evicted, unbounded; move to the pool with a byte capacity and a largest cached glyph size |
| 2 | Color converters: `PdfDeviceProfiles.FromPage` builds a new instance per page and `SnapColorConverterCache` compares by reference, so every page adds a cache; key by value |
| 3 | `PdfSnapCache` in `PdfSnapSurfaceParameters` replaces `CommandCache` (with `ICommandCacheKey`, `ICommandCacheItem`, `PdfCommandExecutionContext.Cache`), holding 1, 2 and the `SnapScratchBuffer` |
| 4 | Text cache, kept for every visited page: rework to about half its size. 3i end-and-back: ~50 MB alive at the end (`PdfCharacter[]` 28.9 MB in 22,921 arrays beside 22,725 `PdfContentCommand<PdfCharacter[]>`, `PdfWord` 8.5 MB, `PdfWordPart` 8.5 MB) |
| 5 | Content items kept for every visited page; clear them with the page content. KLM 2019 after deep zoom and scroll: ~100 MB alive (`PdfPanelContentItem` 15.5 MB, `PdfContentCommand<PdfPath>` 10.7 MB, `PdfContentItem` 9.9 MB, `PdfPath` 9.5 MB and its data 52.7 MB in 142,749 plain `byte[]`); 3i end-and-back: ~4.5 MB |
| 6 | Decoded shadings kept in the document cache, unbounded. BAM 2019 page 37: 190 MB alive at the end with 36 MB in the pool; patch mesh vertices 82 MB and colors 48 MB on the large object heap (`MeshEvaluator.CreateVerticesForPatches`, `CreateColors`) |
| 7 | issue10717 (peak now 187 MB): 89 MB stays rented from the pool while idle after zoom, holder not identified |
| 8 | KLM 2019: ~1 GB peak private in the WPF demo on rapid scrolls and zooms. PanelDiagnostics (`size 1600 1000`, zoom 1.25× and 0.8×, fast scrolls, `--placeholders`) peaks at 304 MB, 222 MB alive at the end: pool 72 MB, content items ~100 MB (item 5); the rest of the WPF peak is not reproduced |
| 9 | `PdfPath` data is plain `byte[]`, not on the pool (KLM 2019: 52.7 MB alive in content items) |
| 10 | One locking model for `PdfDocumentObjectCache` and the pool (the pool locks internally, the object cache relies on `DocumentLocker`) |
| 11 | Web on raster targets: canvas targets kept for reuse, `Write` marks dirty and `scheduleFrame` flushes, placeholder requests per visible page (does not build now) |
| 12 | MAUI on raster targets (does not build now) |
