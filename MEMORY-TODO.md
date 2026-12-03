# Memory

One `PdfMemoryPool` per document for every large buffer, counted per category: 0–31 PdfPixel (`PdfMemoryCategory`), 32–63 Snap (`PdfSnapMemoryCategory`), 64–127 other uses.

Measure with `PdfPixel.PanelDiagnostics <pdf> <script> --profile memory`: peak private memory, live memory after full collections, what is retained at the end, pool statistics, and large object heap allocations by type and caller. Compare two runs each.

## Open

| # | Item |
|---|---|
| 1 | Glyph stencils: `SnapGlyphStencilCache` is one per typeface in `CommandCache`, never evicted, unbounded; move to the pool with a byte capacity and a largest cached glyph size |
| 2 | Color converters: `PdfDeviceProfiles.FromPage` builds a new instance per page and `SnapColorConverterCache` compares by reference, so every page adds a cache; key by value |
| 3 | `PdfSnapCache` in `PdfSnapSurfaceParameters` replaces `CommandCache` (with `ICommandCacheKey`, `ICommandCacheItem`, `PdfCommandExecutionContext.Cache`), holding 1, 2 and the `SnapScratchBuffer` |
| 4 | Text cache, kept for every visited page and for every page once searched. pdf.pdf.pdf (1,310 pages) after `search the`: ~150 MB of words alive (`PdfCharacter[]` 65.7 MB, `PdfWordPart` 33.5 MB in 879 k, `PdfWord` 33.5 MB in 879 k, part and word arrays 11 MB); character strings are shared (1 MB) |
| 5 | Decoded shadings kept in the document cache, unbounded. BAM 2019 page 37: 190 MB alive at the end with 36 MB in the pool; patch mesh vertices 82 MB and colors 48 MB on the large object heap (`MeshEvaluator.CreateVerticesForPatches`, `CreateColors`) |
| 6 | issue10717 (peak now 187 MB): 89 MB stays rented from the pool while idle after zoom, holder not identified |
| 7 | `PdfPath` data is plain `byte[]`, not on the pool: make `PdfPath` disposable with large data from the pool (disposable chain `PdfPath` → `PdfContentCommand` → recordings and content items); decoded shadings the same (item 5). KLM 2019 from page 110 (500 px scroll every 0.4 s, 25 s): 1.26 GB allocated |
| 8 | Experiment: pool arrays as unmanaged memory (needs `unsafe`), so a trim frees memory at once instead of leaving large object heap garbage until gen2 |
| 9 | One locking model for `PdfDocumentObjectCache` and the pool (the pool locks internally, the object cache relies on `DocumentLocker`) |
| 10 | Web on raster targets: canvas targets kept for reuse, `Write` marks dirty and `scheduleFrame` flushes, placeholder requests per visible page (does not build now) |
| 11 | MAUI on raster targets (does not build now) |
