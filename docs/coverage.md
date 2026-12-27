# RmlUi 6.3 parity tracker

The goal is to cover the public behavior of [RmlUi 6.3](https://github.com/mikke89/RmlUi/tree/6.3/Include/RmlUi) in C#. This is an implementation inventory. Full parity and per-function test coverage are still in progress.

The [header audit](header-coverage.md) accounts for all 133 files under `Include/RmlUi`. The automated check matches 1,060 distinct header and declaration-name pairs in 98 files to the inventories below. Another 32 files have manual entries for constructs such as templates, fields, macros and inline implementations. Three files contain third-party containers excluded by the native configuration. An inventory entry can describe a gap. Overloads, ownership, runtime behavior and test coverage need separate verification.

| Area | Detailed inventories |
| --- | --- |
| Session, input, DOM and extensions | [Core](api-inventory.md), [host interfaces and events](interface-inventory.md), [controls](control-inventory.md), [factory and utility interfaces](factory-inventory.md) |
| Styling, rendering and fonts | [Properties and layout](style-inventory.md), [style and input types](style-types-inventory.md), [stylesheets](stylesheet-inventory.md), [effects](effect-inventory.md), [graphics](graphics-inventory.md) |
| Data and supporting APIs | [Data binding and debugger](data-inventory.md), [XML, URLs and optional plugins](extension-inventory.md), [math and values](value-inventory.md), [configuration and ownership](foundation-inventory.md) |

## Implementation status

| Area | Available | Remaining work |
| --- | --- | --- |
| Runtime | Single thread-affine session, context registry, [per-context renderers](rendering.md#using-multiple-renderers), renderer-specific texture and geometry release, version, builder and debugger | Advanced installation hooks |
| Documents | Native paths, streams, UTF-8 bytes, RML strings, blank documents, source URL, title, stack order, focus, modality, scrolling flags, tab traversal, stylesheet reload, scripts and detached element ownership | Advanced document factory operations and header construction |
| Stylesheets | [Native RCSS loading, media queries, cascades, selector matches, keyframes, named decorators, sprites and effect specifications](stylesheets.md) | Custom decorator, filter and font effect instancers |
| Context | Dimensions, scale, theme, cursor, scheduling, [scrolling](scrolling.md), hit tests, hover and focus history, document lookup and unload, keyboard, text, mouse, wheel, touch and [IME composition](text-input.md) | Synthetic root and custom context instancers |
| DOM | Traversal, selectors, direct tag and class searches, pseudo-class snapshots, [typed attributes](attributes.md), inner RML, text, [style snapshots, property IDs, reusable parsed values and unit resolution](styles.md), [native animations](animation.md), forms, select options, text selection, progress, tabs, [detached option and tab transfers](control-inventory.md), [element inspection](element-inspection.md), [layout boxes, offsets and projection](layout.md), scroll offsets, focus, click, cloning, insertion, replacement and removal | Remaining control members and full computed values |
| Events | Registration and dispatch, capture and bubbling, attributed handlers, context and element subscriptions, synchronous propagation control and typed scalar, vector and color parameters | Remaining variant types and custom event instancers |
| Data binding | Two-way scalars, scalar arrays, [observable collections of objects](data-binding.md#collections-of-objects), [nested structures and collections](data-binding.md#nested-structures-and-collections), attributed properties, Roslyn-generated setters, bound views, change notifications, commands, context transforms, getter and setter delegates, lookup, enumeration and removal of C# models | Automatic attributed nested schemas, general variants and context-wide custom type registration |
| Platform | File opener backed by .NET streams, system clock, logging, translation, paths, keyboard, clipboard, cursor and input method handlers | Broader stream operations outside loading |
| Rendering | Managed draw and texture callbacks, transforms, scissoring, clip masks, layers, filters, shaders and native backend integration | Complete the [renderer matrix](rendering.md), including remaining MonoGame effects and wider host/device coverage |
| Fonts | FreeType, paths, arrays, spans, memory and streams, custom engine with metrics, shaping, effects and geometry | Verify all effect, glyph fallback, invalidation and complex script cases. HarfBuzz is not part of the default build. |
| Plugins | Independently packaged SVG, Lottie and Lua, debugger control and [managed plugins](plugins.md) | Live native plugin objects, custom element instancers, decorators, CSS parsers and effect instancers, broader script lifecycle and debugger inspection |

## Verification standard

For each addition, compare the pinned declaration with its native bridge and managed signature. Preserve the native ownership, dispatch, source resolution and failure behavior. Add XML documentation, a focused xUnit v3 success case, boundary tests where meaningful and Rust tests for new native conversion or lifetime behavior. Graphics tests should verify real outputs. A skipped device test means the corresponding configuration remains unverified.

The managed projects target .NET 11 and .NET 10. Run the [verification commands](building.md) on each platform and validate the clean NuGet consumer before shipping. An available method, a compiled backend and a tested graphics feature are distinct milestones.
