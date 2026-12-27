# RmlUi 6.3 parity tracker

The goal is to cover the public behavior of [RmlUi 6.3](https://github.com/mikke89/RmlUi/tree/6.3/Include/RmlUi) in C#. This is an implementation inventory. Full parity and per-function test coverage are still in progress.

The [public API inventory](api-inventory.md) covers five core headers. The [interface and event inventory](interface-inventory.md) covers eight more and the [control inventory](control-inventory.md) covers seven. They map upstream function names to the managed API. CI checks for missing names against the headers used by the native build. Behavioral tests are tracked separately.

| Area | Available | Remaining work |
| --- | --- | --- |
| Runtime | Single thread-affine session, context registry, [per-context renderers](rendering.md#using-multiple-renderers), renderer-specific texture and geometry release, version, builder and debugger | Advanced installation hooks |
| Documents | Native paths, streams, UTF-8 bytes, RML strings, blank documents, source URL, title, stack order, focus, modality, scrolling flags, tab traversal, stylesheet reload, scripts and detached element ownership | Stylesheet containers, advanced document factory operations |
| Context | Dimensions, scale, theme, cursor, scheduling, [scrolling](scrolling.md), hit tests, hover and focus history, document lookup and unload, keyboard, text, mouse, wheel, touch and [IME composition](text-input.md) | Synthetic root and custom context instancers |
| DOM | Traversal, selectors, classes, pseudo classes, attributes, inner RML, text, styles, forms, select options, text selection, progress, tabs, [detached option and tab transfers](control-inventory.md), [element inspection](element-inspection.md), [layout snapshots and projection](layout.md), scroll offsets, focus, click, cloning, insertion, replacement and removal | Remaining control members, typed properties, computed values and animation methods |
| Events | Registration and dispatch, capture and bubbling, attributed handlers, context and element subscriptions, synchronous propagation control and typed scalar and vector parameters | Remaining variant types and custom event instancers |
| Data binding | Two-way scalars, scalar arrays, [observable collections of objects](data-binding.md#collections-of-objects), attributed properties, Roslyn-generated setters, bound views, change notifications, commands, context transforms, getter and setter delegates, lookup, enumeration and removal of C# models | Nested arrays, nested structures, general variants and custom type registration |
| Platform | File opener backed by .NET streams, system clock, logging, translation, paths, keyboard, clipboard, cursor and input method handlers | Broader stream operations outside loading |
| Rendering | Managed draw and texture callbacks, transforms, scissoring, clip masks, layers, filters, shaders and native backend integration | Complete the [renderer matrix](rendering.md), including host-controlled Vulkan and Direct3D 12 effects |
| Fonts | FreeType, paths, arrays, spans, memory and streams, custom engine with metrics, shaping, effects and geometry | Verify all effect, glyph fallback, invalidation and complex script cases. HarfBuzz is not part of the default build. |
| Plugins | Independently packaged SVG, Lottie and Lua, debugger control | Custom plugin and element factories, decorators, CSS parsers and instancers, broader script lifecycle and debugger inspection |

## Verification standard

For each addition, compare the pinned declaration with its native bridge and managed signature. Preserve the native ownership, dispatch, source resolution and failure behavior. Add XML documentation, a focused xUnit v3 success case, boundary tests where meaningful and Rust tests for new native conversion or lifetime behavior. Graphics tests should verify real outputs. A skipped device test means the corresponding configuration remains unverified.

The managed projects target .NET 11 and .NET 10. Run the [verification commands](building.md) on each platform and validate the clean NuGet consumer before shipping. An available method, a compiled backend and a tested graphics feature are distinct milestones.
