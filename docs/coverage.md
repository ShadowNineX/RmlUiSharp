# RmlUi 6.3 parity tracker

The goal is to cover the public behavior of [RmlUi 6.3](https://github.com/mikke89/RmlUi/tree/6.3/Include/RmlUi) in C#. This is an implementation inventory. Full parity and per-function test coverage are still in progress.

The [header audit](header-coverage.md) accounts for all 133 files under `Include/RmlUi`. The automated check matches 1,060 distinct header and declaration-name pairs in 98 files to the inventories below. Another 32 files have manual entries for constructs such as templates, fields, macros and inline implementations. Three files contain third-party containers excluded by the native configuration. An inventory entry can describe a gap. Overloads, ownership, runtime behavior and test coverage need separate verification.

Run `dotnet run --file tools/inventory.cs -- --write-declaration-manifest` for a JSON record of the 1,277 detected signature spellings and their source locations. The verification workflow uploads this file as `rmlui-header-declarations`. See the [header audit](header-coverage.md) for the extraction limits and links to the behavioral inventories.

| Area | Detailed inventories |
| --- | --- |
| Session, input, DOM and extensions | [Core](api-inventory.md), [host interfaces and events](interface-inventory.md), [controls](control-inventory.md), [factory and utility interfaces](factory-inventory.md) |
| Styling, rendering and fonts | [Properties and layout](style-inventory.md), [style and input types](style-types-inventory.md), [stylesheets](stylesheet-inventory.md), [effects](effect-inventory.md), [graphics](graphics-inventory.md) |
| Data and supporting APIs | [Data binding and debugger](data-inventory.md), [XML, URLs and optional plugins](extension-inventory.md), [math and values](value-inventory.md), [configuration and ownership](foundation-inventory.md) |

## Continuous upstream tracking

The [Upstream parity tracker](https://github.com/ShadowNineX/RmlUiSharp/actions/workflows/upstream-parity.yml) runs weekly, on inventory/pin changes, and on demand. It reads the pinned release directly from `native/rmlui-rs/CMakeLists.txt` and compares its entire public include tree with both the latest stable RmlUi release and the upstream development branch. Git blob hashes detect added, removed and changed headers, including changes to same-named overloads, enums, templates and inline bodies. It intentionally reports all header changes for review, not just inferred new method names. It never upgrades the native dependency or executes upstream code.

Run `pwsh -File tools/upstream-parity.ps1` from the repository root with an authenticated `gh` CLI. Use `-Offline` to generate the porting backlog without contacting GitHub, or `-SelfTest` to exercise the extraction and diff logic. The Actions run summary shows totals and drift; the `upstream-parity` artifact contains Markdown and JSON under `artifacts/upstream-parity/`:

- `porting-backlog.md` / `.json`: explicitly classified Available, Partial, Gap and Internal table rows, plus links to manual-only header sections. The Markdown prioritizes all Gap and Partial rows and manual reviews. Manual prose still needs inspection; these are counts of documented API families, not percentages of individual declarations or test coverage.
- `upstream-drift.md` / `.json`: exact candidate commits, changed/added/removed paths and links to the upstream comparison. Stable and development drift are separate so we can retain a stable native dependency while planning future support.

On an upstream update, inspect the header and source changes, update the version/checksum together, update the inventory mappings (including overloads, ownership and tests), regenerate the [header audit](header-coverage.md), and run the complete verification matrix. Never mark a family Available solely because a matching method name exists. Keep remaining gaps explicit and classify native-only internals as such. New upstream APIs are review items until implemented and tested.

## Implementation status

| Area | Available | Remaining work |
| --- | --- | --- |
| Runtime | Single thread-affine session, context registry, [per-context renderers](rendering.md#using-multiple-renderers), renderer-specific texture and geometry release, version, builder and debugger | Advanced installation hooks |
| Documents | Native paths, streams, UTF-8 bytes, RML strings, blank documents, source URL, title, stack order, focus, modality, scrolling flags, tab traversal, stylesheet reload, scripts and detached element ownership | Advanced document factory operations and header construction |
| Stylesheets | [Native RCSS loading, media queries, cascades, selector matches, keyframes, named decorators, sprites and effect specifications](stylesheets.md), [custom property definitions, shorthands and managed RCSS parsers](styles.md#registering-custom-properties-and-parsers) | Remaining custom decorator overloads, arbitrary filter parameters and multiple parsers per property |
| Context | Dimensions, scale, theme, cursor, scheduling, [scrolling](scrolling.md), hit tests, hover and focus history, document lookup and unload, keyboard, text, mouse, wheel, touch and [IME composition](text-input.md) | Synthetic root and custom context instancers |
| DOM | Traversal, selectors, direct tag and class searches, pseudo-class snapshots, [typed attributes](attributes.md), inner RML, text, [style snapshots, property IDs, reusable parsed values and unit resolution](styles.md), [native animations](animation.md), forms, select options, text selection, progress, tabs, [detached option and tab transfers](control-inventory.md), [element inspection](element-inspection.md), [layout boxes, offsets and projection](layout.md), scroll offsets, focus, click, cloning, insertion, replacement and removal | Remaining control members and opaque computed native objects |
| Events | Registration and dispatch, capture and bubbling, attributed handlers, context and element subscriptions, synchronous propagation control and typed scalar, vector and color parameters | Remaining variant types and custom event instancers |
| Data binding | Two-way scalars, scalar arrays, [observable collections of objects](data-binding.md#collections-of-objects), [nested structures and collections](data-binding.md#nested-structures-and-collections), attributed properties, Roslyn-generated setters, bound views, change notifications, commands, context transforms, getter and setter delegates, lookup, enumeration and removal of C# models | Remaining automatic private/open-generic schemas, general variants and arbitrary native type registration |
| Platform | File opener backed by .NET streams, system clock, logging, translation, paths, keyboard, clipboard, cursor and input method handlers | Broader stream operations outside loading |
| Rendering | Managed draw and texture callbacks, transforms, scissoring, clip masks, layers, filters, shaders and native backend integration. MonoGame DesktopGL has opt-in layers, capture, built-in filters, gradients and `shader("creation")`. | Complete the [renderer matrix](rendering.md), including wider MonoGame host/device coverage and the other backend gaps |
| Fonts | FreeType, paths, arrays, spans, memory and streams, custom engine with metrics, shaping, effects and geometry | Verify all effect, glyph fallback, invalidation and complex script cases. HarfBuzz is not part of the default build. |
| Plugins | Independently packaged SVG, Lottie and Lua, debugger control and [managed plugins](plugins.md) | Live native plugin objects, custom event/context instancers, decorators and effect instancers, broader script lifecycle and debugger inspection |

## Remaining implementation milestones

These are implementation gates, not percentage estimates. Keep the detailed inventories as the source of truth for individual declarations.

- [x] Typed nested structures and collections, change tracking, and two-way scalar edits through native data addresses.
- [x] Core packaged .NET 11 Native AOT smoke with generated and handwritten row metadata; reusable host AOT verification command.
- [x] Session RCSS registration for longhands, shorthands and managed scalar property parsers.
- [x] Generated attributed nested object and collection schemas, typed two-way edits, notifications, root replacement and AOT consumer.
- [x] Reusable context-scoped typed structure registry, nested schema reuse, cycle protection, and independent model ownership.
- [ ] Native custom type registration beyond managed structures, private/open-generic automatic schema generation, broader variants.
- [x] Managed custom element instancers: session registration, native ownership, per-instance lifecycle/attribute/intrinsic-size and default-action observations, and immediate-mode custom geometry with native clipping and textures.
- [ ] Remaining custom element hooks (including retained custom geometry), event and context instancers. Define safe native ownership and managed hook semantics.
- [x] Managed custom decorator registration, native parsed properties, retained per-element geometry and textured/untextured rendering.
- [x] Managed native filter instancers, native length resolution, overflow extension and renderer-owned compiled handles (verified opacity and blur pixels).
- [x] Managed native font effect registration, shared and unique glyph textures, metrics and bounded atlas rows; verified FreeType and Skia outline pixels.
- [ ] Remaining decorator instancer texture/sprite access, arbitrary filter parameter dictionaries, multiple-parser effect schemas and additional effect failure/renderer coverage.
- [x] Native computed style snapshots for layout, typography, flex, interaction, transforms and rendering flags; preserve unresolved percent/auto lengths.
- [ ] Opaque computed animation/transition/transform data and mutable property specifications. Verify parser chains, property IDs, custom values and shorthand expansion against upstream semantics.
- [ ] Remaining native XML, scripting, geometry, utility and lifetime operations. Preserve stream/handle ownership and distinguish engine-owned internals from a useful managed equivalent.
- [x] MonoGame DesktopGL advanced effects and Windows GPU pixel tests. See [MonoGame support](monogame.md#offscreen-layers-and-filters) for the qualified host target and effect behavior.
- [ ] Qualify other MonoGame backends and complete remaining renderer-specific gaps. Establish physical-device qualification separately from build coverage.
- [ ] Cross-platform behavioral qualification for all supported RIDs and both TFMs, including package consumers, Native AOT, and explicit handling of skipped device tests. Audit overloads independently of declaration-name coverage.

## Verification standard

For each addition, compare the pinned declaration with its native bridge and managed signature. Preserve the native ownership, dispatch, source resolution and failure behavior. Add XML documentation, a focused xUnit v3 success case, boundary tests where meaningful and Rust tests for new native conversion or lifetime behavior. Graphics tests should verify real outputs. A skipped device test means the corresponding configuration remains unverified.

The managed projects target .NET 11 and .NET 10. Run the [verification commands](building.md) on each platform and validate the clean NuGet consumer before shipping. An available method, a compiled backend and a tested graphics feature are distinct milestones.
