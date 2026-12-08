# PdfPixel — Claude Code Guide

## Formatting

The project uses Roslynator with rules enforced as warnings. Write code the linter has nothing to change in.

- **Braces** on every `if`, `else`, `for`, `foreach`, `while` body, even single-line.
- **Expression bodies** (`=>`) for single-expression members; block bodies when the body spans lines.
- **`var`** only when the type is obvious from the right-hand side (`var surface = SKSurface.Create(info);`), otherwise the explicit type.
- **Target-typed `new()`** when the type is obvious: `using SKPaint paint = new();`.
- **Flags enums**: test with `(flags & PageDrawFlags.Shadow) != 0`, never `HasFlag`; declare values as `1 << n`.
- **Null checks** with `== null`, never `is null`.
- **Never `!`** (null-forgiving): handle nullability with checks, conditional access or restructuring.
- **Nullable types for absent values** (`SKRect?`, `int?`), never a sentinel (`SKRect.Empty`, `0`, `string.Empty`).
- **Descriptive names**, never short ones (`el`, `d`, `p`, `s`).
- **No wrappers** around a framework method that only add noise.
- **No task-tracking comments** ("added for X", "do not touch"): they belong in commit messages.
- **No inline object initializers in arguments**: assign `new SKPaint { ... }` to a named variable first.
- **`string.Empty`**, never `""`.
- **Private fields** prefixed with `_`.
- **Method groups** over lambdas when the signature matches.
- **Binary operators** start the continuation line:
  ```csharp
  bool result = a
      && b;
  ```
- **TODO comments** are load-bearing: never remove one when moving or editing code, only when its work is done.
- **Documentation comments**: multi-line summary style; `/// <inheritdoc />` on interface and override implementations.

## Architecture

- **Projects**: Snap (`PdfPixel.Snap`, entry point `PdfSnapSurface`) is the only content rasterizer and depends on PdfPixel through its public API only (no `InternalsVisibleTo`); the core library has no Skia. What Snap reuses across draws (glyph stencils, color converters) lives in its `PdfSnapSurfaceParameters`, one per document. Glyph stencils are one `PdfClockCache` across typefaces in `PdfSnapCache`, keyed by glyph, 2×2 matrix and subpixel offset, each stencil one block in `PdfSnapMemoryCategory.GlyphStencils`, capped by `PdfSnapCache.GlyphStencilCapacity`; glyphs over `MaximumGlyphStencilArea` pixels rasterize straight into the sink. Size-capped caches use `PdfClockCache` (CLOCK eviction: a hit sets a flag, nothing moves). System fonts come from `PdfFontSubstitutor` (`PdfFontSubstitutorFactory.Create(loggerFactory)`).
- **Panel namespaces** mirror the core library and never split public from internal: the root holds `PdfPanelContext`, `PdfPanelDocument`, `PdfPanelPage`, their extensions and the execution observers; each context feature is its own namespace (`Actions`, `Annotations`, `Content`, `Input`, `Layers`, `Layout`, `Rendering`, `Text`, `Thumbnails`, `Mvvm`); `Scheduling` and `Caching` hold the jobs. The panel has no animations.
- **Threading**: property reads on `IPdfDocument`/`IPdfPage` are thread-safe; every model method that loads lazily (`GetAnnotations`, `CreatePageGroup`, `Render`, image decoding, resource resolution…) and every stream access locks `DocumentLocker`, which also guards the document's memory pool: the host owns pool and locker together, passes the locker to `PdfPanelDocument.FromDocument`, and reads, disposes and trims under it. Methods that only compute from loaded properties need no lock. Snap takes no lock and has no async path: the surfaces of one document (and one `PdfSnapCache`) draw on one thread at a time, the caller synchronizes. The panel worker holds `DocumentLocker` per unit (one tile, one thumbnail, one content-extraction replay) and yields between units, never inside Snap. The UI thread reads what the worker loaded (annotations and popups on `PdfPageCacheEntry`, null until loaded; a page's first tiles draw its annotations with none under the pointer, then `PdfPanelAnnotations.AnnotationsLoaded` tells the host, which renders only when the pointer is over that page. Each request page carries its `PdfPageTileSettings` (antialias, optional content, the page's annotation states, null while not loaded, which the worker then fills); tiles record the settings they were rasterized with, a batch tile out of date for its page's current settings is dropped, and an annotation state change sends a request at once only when it changes a tile still to rasterize); only rare action handling still locks there. Panel data may hold live model objects (`PdfImage`, annotations).
- **Panel rendering**: the panel draws no frame. Workers rasterize tiles through the work queue (`IWorkQueue`) onto hand-off rasters rented from the document pool and post them to the UI thread; `PdfPanelTiles` writes them into raster targets rented from the host's `IPdfPanelRasterTargetFactory` and raises `TilesChanged`. The UI never returns a hand-off raster: it reads it during the notification only, then `PdfPanelDocument` hands it to the scheduler, whose release work item returns it to the pool on the worker; the host draws `GetTiles(framePage)` and everything above the tiles (highlights, bubbles, selection) natively from plain data. The host's draw path never reads producer state (cache entries, lockers); tiles reach it by event and are its own from then on. Thumbnails work the same way: each `PdfPanelThumbnailRequest` is one production onto a target rented from the requester's factory.
- **WPF**: no effects on page-sized visuals (`DropShadowEffect`, `BlurEffect`, custom `ShaderEffect` with a `VisualBrush`): WPF renders them into page-sized textures every frame. Effects go on visuals clipped to what they draw.
- **Diagnostics tools**: `PdfPixel.Diagnostics` holds the profiling and memory tools (`Profiler`, `MemorySampler`, `ProcessMemory`; pool state comes from `PdfMemoryPoolStatistics`); `PdfPixel.PanelDiagnostics` holds the panel tools and the script replay: `PanelScriptExecutor` parses and logs a script, and each host overrides what the commands do (`PanelContextScriptExecutor` for a bare context, `WpfPanelScriptExecutor` in the WPF demo). No diagnostics code lives in a host beyond its executor.
- **Web and MAUI** are not migrated to raster targets and do not build (SNAP-TODO).
- **Scheduler and context**: only `PdfPanelContext` and `PdfPanelThumbnails` talk to `PdfPanelScheduler`, which processes requests and never compares them; `PdfPanelContext` decides when a `ContentUpdateRequest` is sent, from the tiles no request built since they were created or rasterized asks for (`PdfPageTile.IsRequested`); `PdfPanelRenderer` holds settings only.
- **Pages**: `PdfPanelPage` is the page model, holding the `IPdfPage` and the `PdfPageCacheEntry` with everything produced for it. `Rotation` is editable (multiple of 90, normalized to 0–359), starting from the PDF's rotation. Page space is top-left, unrotated, with `UserUnit` folded in: nothing else in the panel multiplies by `UserUnit`.
- **Page group**: `IPdfPage.Render` emits the content commands only; `CreatePageGroup(recording)` wraps the content alone in the page group. A host draws on paper: `PdfSnapSurface.DrawRectangle(surface bounds, paper)` (paper is opaque; the surface has no clear), the page group, then the annotations directly on the root (Acrobat's model, `PdfPixel.Tests/Snap/SnapAnnotationBackdropTest.pdf`). Snap never clears the root itself. Content and word extraction do not wrap.
- **Annotations** are recorded once with one appearance per state; `PdfAnnotationStates` picks the state at replay, so hover, press, zoom, rotation and hiding never re-record; a state change re-rasterizes only the tiles it overlaps. Bubbles are a panel feature only, drawn by the host in `PdfAnnotationPopup.GetBubbleRectangle`.
- **Memory**: every large buffer rents from the document's `PdfMemoryPool` (`IPdfDocument.MemoryPool`) and is returned on `Dispose`. Categories: 0–31 PdfPixel (`PdfMemoryCategory`), 32–63 Snap (`PdfSnapMemoryCategory`), 64–127 other uses (`PdfPanelMemoryCategory`). The pool never trims itself: its owner calls `Trim()` (down to the initial capacity) or `Trim(capacity)`; the panel's scheduler queues a trim after each work item it queues, which waits a second and is cancelled by the next item, so the pool is trimmed once the worker is idle. Decoded image data lives in `IPdfDocument.ImageCache` (`Tiles`, `WholeImages`).
- **Images**: reading an image source is core and public (`PdfImageTileRowReader`, `PdfImageRowSource`, `PdfImageSourceSteps`), shared by Snap and whole-image decoding.
