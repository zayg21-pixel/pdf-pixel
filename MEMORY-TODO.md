# Memory

One `PdfMemoryPool` per document for every large buffer, counted per category: 0–31 PdfPixel (`PdfMemoryCategory`), 32–63 Snap (`PdfSnapMemoryCategory`), 64–127 other uses.

Measure with `PdfPixel.PanelDiagnostics <pdf> <script> --profile memory`: peak private memory, live memory after full collections, what is retained at the end, pool statistics, and large object heap allocations by type and caller. Compare two runs each.

## Open

| # | Item |
|---|---|
| 1 | Glyph stencils: `SnapGlyphStencilCache` is one per typeface in `CommandCache`, never evicted, unbounded; move to the pool with a byte capacity and a largest cached glyph size |
| 2 | Color converters: `PdfDeviceProfiles.FromPage` builds a new instance per page and `SnapColorConverterCache` compares by reference, so every page adds a cache; key by value |
| 3 | `PdfSnapCache` in `PdfSnapSurfaceParameters` replaces `CommandCache` (with `ICommandCacheKey`, `ICommandCacheItem`, `PdfCommandExecutionContext.Cache`), holding 1, 2 and the `SnapScratchBuffer` |
| 4 | One locking model for `PdfDocumentObjectCache` and the pool (the pool locks internally, the object cache relies on `DocumentLocker`) |
| 5 | Web on raster targets: canvas targets kept for reuse, `Write` marks dirty and `scheduleFrame` flushes, placeholder requests per visible page (does not build now) |
| 6 | MAUI on raster targets (does not build now) |
