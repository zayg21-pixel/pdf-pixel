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

Rules, and what exists where the code does not show it. How something works belongs in the code and its comments.

### Projects

- Snap (`PdfPixel.Snap`) rasterizes all content. Use only the core library's public API from it; never add `InternalsVisibleTo`.
- Keep `PdfPixel.Geometry` free of dependencies.
- Keep diagnostics code in the diagnostics projects; a host holds only its script executor.
- Dispose a font substitutor after the documents: their typefaces read through its streams.

### Threading

- Lock `DocumentLocker` for every stream access and every model method that loads lazily. Reading properties of `IPdfDocument` and `IPdfPage` needs no lock.
- Never lock inside Snap. Draw the surfaces of one document, and of one `PdfSnapCache`, on one thread at a time.
- Lock per unit in the panel worker (a tile, a thumbnail, a content extraction) and yield between units.
- Do not lock on the UI thread, except to draw dynamic annotations or handle a rare action: read what the worker loaded, null until then.
- Give a concurrent work queue a thread-safe memory pool.

### Memory

- Rent large buffers from the document's `PdfMemoryPool`, under a category of their own, and return them on `Dispose`.
- Use `PdfClockCache` for a cache with a capacity, and trim it only when data is put into it.
- Never key glyph stencils by the 2×2 matrix: a glyph at another size replaces its stencil.

### Rendering

- Use `PdfSnapGrid.FlatnessTolerance` for every curve, stroke and patch. Geometry without a device takes its tolerance from the caller.
- Record pages and annotations in PDF space only; apply the page transformations to the surface, never into a recording.
- Draw the page group over opaque paper, then the annotations directly on the root, as Acrobat does (`PdfPixel.Gold/TestFiles/AnnotationBackdrop.pdf`). Never clear the root in Snap.
- Record the fill and stroke of one path or text as one command.
- Paint into a `SnapLayer` by whole rows.
- Decode a shading in the core and render it in Snap. Never antialias its edges: AntiAlias filters the function only.

### Color

- Apply overprint only where the blending space is CMYK; never simulate it in RGB.
- Paint process colorants directly only into DeviceCMYK and ICC CMYK; in any other space, use the alternate.
- Mix spot colorants only where the page group composes into the root, and never when the root names colorants: the page then keeps the root's list instead of its own.
- Name the colorants of a root on the channels of its samples (`PdfImageChannel.Colorant`), never in the surface parameters.
- Convert device colors through a `PdfDeviceColorMapping` on each side; never replace a device space with its profile.
- Read device colors through `Default*`, then the nearest group with a CIE-based space of as many components, then the output intent, then the surface (11.7.2), though Acrobat ignores the group.
- Return null for an absent color space, never a guessed device space.

### Images

- Take the `IPdfImage` alone in everything that draws or decodes an image. Never give a decoder the document or the image.
- Log an image with an unknown filter and do not create it: `Decoder` is never null.
- Keep the interpolation on the image, never on a draw command.
- Prefer the image's `/ColorSpace` to the one its data defines.
- Keep samples as integer codes up to the resize, and apply /Decode after it.
- Express what an image file means beyond PDF in the PDF model (inverted inks as /Decode), never in the decode parameters.

### Canvas and text

- Never make the canvas depend on Snap or a document. Prefix types that exist only for it with `PdfCanvas`.
- Keep canvas commands writable as PDF: a pattern's matrix places it in the page, recording or layer it is painted in, and `Concat` never moves it.
- Keep `PdfCanvasResources` to what the canvas types share.
- Put decoders of what is no PDF image in `Canvas/Imaging`, never in `PdfImageDecoder.Create`. Read samples and files in place.
- Throw `PdfCanvasException` for an invalid image file.
- Shape, measure and lay out text outside content streams only in `PdfPixel/Text`.
- Never make a font or `FontProvider` depend on a document; `PdfType3Font` is the exception.

### Forms

- Get the field of a widget from the widget, through the object cache; use `/Fields` only to list fields or find them by name, as it can miss some.
- Resolve inherited field values once, when the field is created from its parent; never walk to the parents later.
- Replace an inherited default appearance string whole; never merge two.
- Run a default appearance through the content operators; never build a parsed model of it.
- Draw field text from Unicode, never through a font's codes.
- Edit field values on the model, from code and the panel alike; keep focus and editing state out of it.
- Never change a field value by drawing, hover or press.

### Panel

- Give each feature of the context its own namespace, never split into public and internal.
- Keep a setting with the logic that uses it. One that only a host draws with goes in `PdfPanelConfiguration`.
- Keep animations out of `PdfPanelContext`; build them on top of it. The blinking of `PdfPanelCaret` is the exception.
- Call `PdfPanelScheduler` only from `PdfPanelContext`, `PdfPanelTileRequests` and `PdfPanelThumbnails`, and decide there what to request.
- Map between PDF coordinates and page space only with `PdfPanelPage.PdfToPageMatrix`; never multiply by `UserUnit` elsewhere.
- Add a gesture as an event of `PdfPanelTouch` and its use as a subscriber that sets `IsHandled`; never put feature code in `PdfPanelTouch`. Create `PdfPanelScroller` last.
- Report the mouse wheel through `PdfPanelInput.Scroll`, in every host; set the offsets of the context directly only for scroll bars and to go to a position.

### Panel rendering

- Draw shadow, paper and thumbnail placeholder in the host, and nothing above the tiles.
- Request tiles for the `RequestedRegion` of a page; rent host targets only for the tiles in its `VisibleRegion`.
- Deliver the tiles of a page's pass together.
- Cancel a tile only when it is removed or its settings change, never because of a new request.
- Keep the tiles of an earlier scale shown until the new ones cover them.
- Read a hand-off raster during its notification only.
- Never share `PdfSnapSurfaceParameters` between the worker and the UI thread.
- Never record annotations again for hover, press, zoom or rotation: pick the appearance with `PdfAnnotationStates`.

### Hosts

- **WPF**: no effects on page-sized visuals (`DropShadowEffect`, `BlurEffect`, custom `ShaderEffect` with a `VisualBrush`): WPF renders them into page-sized textures every frame. Put effects on visuals clipped to what they draw.
- **MAUI**: Android only so far. Draw in device pixels, and tiles on the platform's own canvas: MAUI's scales images without smoothing.
- **Web**: fonts come only from `registerFont`.
