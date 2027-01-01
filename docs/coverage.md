# RmlUi 6.3 parity tracker

The goal is to cover the public behavior of [RmlUi 6.3](https://github.com/mikke89/RmlUi/tree/6.3/Include/RmlUi) in C#. This is an implementation inventory. Full parity and per-function test coverage are still in progress.

The [header audit](header-coverage.md) accounts for all 133 files under `Include/RmlUi`. The automated check matches 1,060 distinct header and declaration-name pairs in 98 files to the inventories below. Another 32 files have manual entries for constructs such as templates, fields, macros and inline implementations. Three files contain third-party containers excluded by the native configuration. An inventory entry can describe a gap. Overloads, ownership, runtime behavior and test coverage need separate verification.

Use the [public parity checklist](parity-checklist.md) to pick a batch by header, find declarations that need exact evidence, and track manual reviews and exclusions.

Run `dotnet run --file tools/inventory.cs -- --write-declaration-manifest` for a JSON record of the 1,277 detected signature spellings, their source locations, matching inventory rows and selected exact test evidence. The scanner uses the pristine upstream headers whose location CMake records before applying the native patches. The verification workflow uploads this file as `rmlui-header-declarations`. See the [header audit](header-coverage.md) for the extraction limits and links to the behavioral inventories.

The header audit lists how many distinct signatures in each header have linked tests. In schema 4, follow a declaration's `testEvidenceIndices` into `behavioralTestEvidence.entries` in the same manifest. An empty array identifies a candidate for evidence review. Each entry describes the assertions it covers. The optional `testKind` identifies a native fixture, an upstream native test, or a compile-rejection test. Entries without that field refer to C# xUnit tests. Regenerate the report with `--write-header-coverage` when adding evidence.

## Managed equivalents and native boundaries

The source audit covers the pinned public spellings and the 32 manual header entries. The generated checklist distinguishes managed, native runtime and native compile evidence. [Public parity checklist](parity-checklist.md) · [Evidence manifest](header-test-evidence.json)

- Managed wheel deltas and scroll alignment reach the native vector and options overloads. The upstream Lua context's wheel method exercises the scalar overload, and autofocus with document scrolling exercises Boolean trailing alignment. File stylesheet loading checks the stream open before calling the native stream factory. `RmlMemoryStream` handles closure, truncation and length-delimited writes through .NET. [Scrolling tests](../tests/RmlUiSharp.Tests/ScrollingTests.cs) · [Document focus tests](../tests/RmlUiSharp.Tests/DocumentFocusTests.cs) · [Lua tests](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · [Stylesheet tests](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs) · [Stream tests](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs)
- Typed style and attribute reads use supported owned values and checked conversions with fallback. Property-set cardinality is available as `RmlPropertyIdSet.Count`, and `RmlTween.Reverse()` returns an immutable reversed value. For valid managed text, ordinal `string.Replace` with a nonempty search and `Rune.Utf8SequenceLength` supply the corresponding text operations. Those contracts leave the native empty-search and raw character-code behavior outside the managed text API. [Element style tests](../tests/RmlUiSharp.Tests/ElementStyleTests.cs) · [Property-set tests](../tests/RmlUiSharp.Tests/PropertyIdSetTests.cs) · [Animation tests](../tests/RmlUiSharp.Tests/AnimationTests.cs) · [String utility inventory](extension-inventory.md#stringutilitiesh)
- Data-model delegates, reusable structure schemas, collections and scalar codecs cover the managed counterparts of native member bindings. Arbitrary C++ `VariableDefinition` subclasses and borrowed definition pointers require the native API. Captured Lua calls own the call lifecycle and restore the stack. The separate `BeginCall` and `EndCall` operations use raw native registry references and stack positions. [Data binding inventory](data-inventory.md) · [Data variable tests](../tests/RmlUiSharp.Tests/DataVariableTests.cs) · [Lua call inventory](extension-inventory.md#luainterpreterh) · [Lua call tests](../tests/RmlUiSharp.Extensions.Tests/LuaFunctionArgumentTests.cs)
- Native dictionary pointers, matrix layout proxies, span iterators, stable slots, observer reset, RTTI IDs and casts, and invalid resource sentinels are implementation and lifetime mechanisms. The managed boundary uses snapshot dictionaries with `TryGetValue`, spans, numerics and lifetime-checked handles. Variant clearing, same-type list copies and raw pointer-to-string conversion remain native operations. The native legacy adapter uses immediate host draws by default. Its compiled mode exercises the upstream adapter's draw and release dispatch through managed callbacks. [Foundation inventory](foundation-inventory.md) · [Value inventory](value-inventory.md) · [Legacy renderer tests](../tests/RmlUiSharp.Tests/LegacyRendererAdapterTests.cs)

### Manual headers

The [manual header review](manual-header-review.md) records the managed equivalents and limitations for each of the 32 entries.

- The Core, Debugger and Lua umbrella headers, export and platform macros, build configuration, native aliases and Lua C includes describe native compilation and linkage. Package qualification checks the packaged linkage and interpreter choice. Native instrumentation still requires a profiling-enabled build to exercise individual zones. [Foundation inventory](foundation-inventory.md) · [Lua native headers](extension-inventory.md#luaincludeluah)
- Math and rendering headers map to managed color, vector and matrix values, mesh and vertex buffers, numeric units, and owned transform operands. Native packed and strided references, mutable unions and buffer ownership remain at the implementation boundary. Font metrics and text shaping inputs have managed values. Shaping results depend on the active engine. [Value inventory](value-inventory.md) · [Graphics inventory](graphics-inventory.md) · [Transform tests](../tests/RmlUiSharp.Tests/TransformAuthoringTests.cs) · [Font measurement tests](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs)
- The style, input, data and scripting headers map to animation and transition values, owned decoration and stylesheet snapshots, named IDs, input flags, scrolling options, and checked element and variant access. Native stylesheet nodes, instancer pointers and Lua metatable templates stay in the engine. Managed Lua exposure uses explicit userdata schemas or generated bindings for annotated members. [Style and input inventory](style-types-inventory.md) · [Stylesheet tests](../tests/RmlUiSharp.Tests/CompiledStyleSheetTests.cs) · [Lua attribute tests](../tests/RmlUiSharp.Extensions.Tests/LuaAttributeTests.cs)

| Area | Detailed inventories |
| --- | --- |
| Session, input, DOM and extensions | [Core](api-inventory.md), [host interfaces and events](interface-inventory.md), [controls](control-inventory.md), [factory and utility interfaces](factory-inventory.md) |
| Styling, rendering and fonts | [Properties and layout](style-inventory.md), [style and input types](style-types-inventory.md), [stylesheets](stylesheet-inventory.md), [effects](effect-inventory.md), [graphics](graphics-inventory.md) |
| Data and supporting APIs | [Data binding and debugger](data-inventory.md), [XML, URLs and optional plugins](extension-inventory.md), [math and values](value-inventory.md), [configuration and ownership](foundation-inventory.md) |

## Documented 6.3 behavior

The [pinned 6.3 release notes](https://github.com/mikke89/RmlUi/blob/6.3/changelog.md#rmlui-63) and [pinned feature overview](https://github.com/mikke89/RmlUi/blob/6.3/readme.md) describe features that may have no additional public declaration. These checks complement the header inventory.

| Documented behavior | Managed coverage and evidence |
| --- | --- |
| RCSS variables and custom properties | The native engine resolves variables in properties and shorthands. Managed callers can inspect authored and resolved styles and edit named custom properties. [Style guide](styles.md) · [Element style tests](../tests/RmlUiSharp.Tests/ElementStyleTests.cs) · [Local dictionary tests](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) |
| Direct3D 11 and 12, Wayland and SDL backends | Managed Direct3D adapters cover Windows graphics. The application creates the window and graphics context. Upstream standalone GLFW and Wayland host wrappers and the SDL 2D renderer are outside the packaged host adapters. [Backend capabilities](rendering.md) |
| IME composition | Hosts send composition updates through the managed input API. The managed tests exercise the engine and host callback contracts. [Text input](text-input.md) · [Text input tests](../tests/RmlUiSharp.Tests/TextInputContextTests.cs) |
| Text input placeholders and RCSS font faces | Tests cover placeholder state on text inputs and textareas and the managed font engine receiving the RCSS-declared face paths from a linked stylesheet. [Input and DOM tests](../tests/RmlUiSharp.Tests/InputAndDomTests.cs) · [Font tests](../tests/RmlUiSharp.Tests/FontTests.cs) |
| Adaptive scroll, document show flags and tree-order navigation | Tests cover adaptive alignment, show-time focus scrolling, and RCSS tree-order navigation crossing scroll containers and stopping at document boundaries. [Scrolling guide](scrolling.md) · [Scrolling tests](../tests/RmlUiSharp.Tests/ScrollingTests.cs) · [Document loading tests](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs) · [Navigation tests](../tests/RmlUiSharp.Tests/DocumentTabNavigationTests.cs) |
| Escaped RCSS selectors | Tests cover escaped punctuation in IDs, classes, attribute values and selector lists, and check the corresponding matched rule names. [Input and DOM tests](../tests/RmlUiSharp.Tests/InputAndDomTests.cs) |
| Late variables and data-model lifecycle events | The native model can load a document before every binding is registered. Managed plugins receive create and destroy callbacks. Native pointer definitions still lack a general managed authoring API. [Data model tests](../tests/RmlUiSharp.Tests/DataModelTests.cs) · [Plugin tests](../tests/RmlUiSharp.Tests/PluginTests.cs) |
| Lua-authored models and debugger reinitialization | The Lua packages support native models, managed variable-kind snapshots and removal through the Lua context. Debugger operations cover initialization, visibility, context switching and shutdown. Tests exercise debugger reinitialization after the host closes. [Lua tests](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · [Debugger tests](../tests/RmlUiSharp.Tests/ContextTests.cs) |
| Layout, transform, parsing and renderer fixes | These run in pinned native paths. The local inventories and linked tests record verified cases, including animation and transform snapshots, formatting, scrolling and clipping. A native bug-fix entry alone is not test evidence. [Layout](layout.md) · [Graphics inventory](graphics-inventory.md) |
| Build options and native custom RTTI | The bridge builds with pinned native dependencies and C++17 or newer. Managed callers can compare native element types, including inheritance. Class identifiers and native build instrumentation remain private. [Build guide](building.md) · [Foundation inventory](foundation-inventory.md) |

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
| Documents | Native paths, streams, UTF-8 bytes, RML strings, blank documents, [named native roots](dom-and-events.md#named-document-roots), [header processing](dom-and-events.md#document-headers), source URL, title, stack order, focus, modality, scrolling flags, tab traversal, stylesheet reload, scripts and detached element ownership | Custom native document subclasses |
| Stylesheets | [Native RCSS loading, media queries, cascades, selector matches, keyframes, named decorators, sprites and effect specifications](stylesheets.md), [custom property definitions, shorthands and ordered RCSS parser chains](styles.md#registering-custom-properties-and-parsers), [owned property dictionaries, typed parsing, global defaults and native formatting](styles.md), [sprite sheet authoring](effect-inventory.md#spritesheeth) and [local property and shorthand metadata](effect-inventory.md#propertyspecificationh) for custom effects | Remaining native style mutation and custom effect instancer overloads |
| Context | Dimensions, scale, theme, cursor, scheduling, [scrolling](scrolling.md), root-aware hit tests and hover and focus targets, [read-only synthetic root](hit-testing.md#context-root), document lookup and unload, keyboard, text, mouse, wheel, touch, [IME composition](text-input.md) and [managed context instancing](factory-inventory.md#contextinstancerh) | Custom native context subclasses |
| DOM | Traversal, selectors, direct tag and class searches, pseudo-class snapshots, [typed attributes](attributes.md), inner RML, text, [style snapshots including animation, transition and transform values](styles.md), [native animations](animation.md), forms, select options, text selection, progress, tabs, [detached option and tab transfers](control-inventory.md), [element inspection](element-inspection.md), [text lines](factory-inventory.md#elementtexth), [text measurement, layout boxes, manual formatting, projected bounds and scissoring](layout.md), scroll offsets, focus, click, cloning, insertion, replacement and removal | Direct default actions beyond [tab clicks](control-inventory.md#elementselementtabseth) and native style mutation |
| Events | Registration and dispatch by name or ID, capture and bubbling, attributed handlers, context and element subscriptions, deferred live endpoints, [managed inline listeners and event instancers](event-attributes.md), synchronous propagation control, endpoint class and attribute queries, and owned parameter conversions | Remaining variant types and broader synchronous DOM inspection |
| Data binding | Two-way scalars and arrays, [registered scalar codecs at roots, in structures and in collections](data-inventory.md#datamodelhandleh), [nested structures and collections](data-binding.md#nested-structures-and-collections), value-structure roots and lists, attributed properties, generated schemas in supported private scopes and selected closed generic forms, bound views, notifications, commands, [native transform registration and invocation](data-inventory.md#datatyperegisterh), [custom structural and nonstructural views and event controllers](data-binding.md#custom-native-data-views-and-controllers), getter and setter delegates, C# model management, and read-only addresses for named native models | Broader extension-owned variant access, including Lua tables, recursive schemas, and reapplying structural bindings |
| Platform | File opener backed by .NET streams, whole-file callback, [owned memory streams](extension-inventory.md#streammemoryh), system clock, logging, translation, asset path and [URL inspection and editing](extension-inventory.md#urlh), keyboard, clipboard, cursor and input method handlers | Native stream internals |
| Rendering | [Byte color conversions](value-inventory.md#colourh), managed draw, texture and [compiled geometry callbacks](interface-inventory.md#renderinterfaceh), [native mesh generation](graphics-inventory.md#meshutilitiesh), [custom element scissor and transform overrides](rendering.md), clip masks, layers, and typed named filter and shader callbacks. MonoGame DesktopGL and WindowsDX HiDef have opt-in layers, capture, built-in filters, gradients and `shader("creation")`. SDL GPU has opt-in stencil masks, layers, texture capture, opacity, alpha masks, color transforms, blur, drop shadow, linear, radial and conic gradients, and `shader("creation")`. | Extend [renderer qualification](rendering.md) to additional hosts and devices, including Intel Mac Metal hardware |
| Fonts | Pinned FreeType, paths and memory sources, [custom engine lifecycle, shaping, metrics, native glyph effects, generated atlases, renderer texture transfer, layer capture and multiline meshes](fonts.md#custom-engine) | Effect-specific property introspection. Verify fallback and complex-script cases. |
| Plugins and parsing | Independently packaged SVG, Lottie and Lua, [typed Lua chunks](lua.md), [eager SVG and Lottie source loading](extensions.md), debugger control, [managed plugins](plugins.md), [native XML parsing with managed events](extension-inventory.md#basexmlparserh) and [custom XML tag handlers](extension-inventory.md#xmlparserh) | Live native plugin objects, XML parser internals, broader script lifecycle and debugger inspection |

## Remaining implementation milestones

These are implementation gates, not percentage estimates. Keep the detailed inventories as the source of truth for individual declarations.

- [x] Typed nested structures and collections, change tracking, and two-way scalar edits through native data addresses.
- [x] Core Windows package smoke on .NET 10 and 11 Native AOT with generated and handwritten row metadata and reusable host verification.
- [x] Session RCSS registration for longhands, shorthands and ordered parser chains.
- [x] Generated attributed nested object and collection schemas in public and supported private scopes and selected closed generic forms, typed two-way edits, notifications, root replacement and AOT consumer.
- [x] Reusable context-scoped typed structure registry, nested schema reuse, cycle protection, and independent model ownership.
- [x] Context-scoped native scalar registrations with managed typed accessors and a packaged consumer.
- [x] Writable arrays and lists of value-type rows, including registered scalar members and full-row replacement.
- [x] Nested value-type row collections through fluent reference and value schemas, including checked write-back through current list paths.
- [x] Detached, programmatically constructed structural binding hosts for native `data-for` and managed structural views.
- [x] Read-only named model addresses for typed native structures and arrays, including scalar reads from Lua-created models.
- [x] Owned recursive data snapshots with writable scalar leaves, reusable value-type schema recipes, and scalar updates that preserve fields from the caller's current value.
- [x] Live scalar leaves in runtime-shaped trees, with exact variant reads and writes to caller storage. Replacing the shape releases the old leaf callbacks after native publication.
- [x] Caller-owned dynamic array lengths, member lookup, reflection and writable scalar leaves with `BindDynamicDataTree`.
- [ ] Remaining native data-definition types, schema scopes and broader variants.
- [x] Managed custom element instancers with native ownership, retained and immediate geometry, clipping, textures, and lifecycle, attribute, property, pseudo-class, child and default-action callbacks.
- [x] Managed custom elements can supply baseline offsets for native inline layout.
- [x] Managed custom elements can supply or consume inner markup through the native element hooks.
- [x] [Explicit custom layout invalidation](layout.md#boxes-and-offsets) reflows the owning document after managed intrinsic dimensions or baseline change.
- [x] Managed listener instancing for inline event attributes, with synchronous propagation control and attach/detach observations.
- [x] Managed event and context instancers with native ownership and lifecycle notifications. Event instancing can replace typed custom parameters.
- [ ] Remaining custom element hooks and native subclass extension points.
- [x] Managed custom decorator registration, native parsed properties, retained per-element geometry, stylesheet-relative textures and sprite lookup.
- [x] Custom decorators can retain and release managed data with each native paint box and read it during frame rendering.
- [x] Retained decorator draws can borrow callback textures and same-manager compiled shaders for a single frame operation.
- [x] Retained decorator draws can combine an explicit file or callback texture with a same-manager compiled shader, including failure recovery and replay of the retained mesh.
- [x] Ordered native parser chains for custom decorator, filter and font-effect properties.
- [x] Managed native filter instancers, native length resolution, overflow extension and renderer-owned compiled handles, including typed named filter parameters for opt-in managed renderers.
- [x] Managed native font effect registration, shared and unique glyph textures, metrics and bounded atlas rows; verified FreeType and Skia outline pixels.
- [x] Replacement font engines can evaluate native glyph effects and supply generated glyph atlases with per-render-manager caching and resource release. Regression tests cover multiline geometry and retry after callback failure.
- [x] Native glyph effects can write directly into a strided atlas rectangle. Tests cover padding preservation and cleanup after an effect callback fails.
- [x] [Font measurement without a document](fonts.md#measure-a-run), with copied metrics, explicit shaping hints, previous-scalar kerning, and tests for FreeType and custom engines.
- [x] Custom font face versions refresh fallback glyph textures without replacing the face handle. Non-finite custom metrics are rejected before reaching native layout.
- [x] Failed custom font effect preparation defers the affected text and retries on render. A successful zero handle draws without effects.
- [x] Owned native font-effect summaries expose color, layer, fingerprint, and unique-texture requirements on parsed and inherited properties.
- [ ] Remaining decorator resource overloads and additional effect failure and renderer coverage.
- [x] Native computed style snapshots for layout, typography, flex, interaction, animation, transitions, transform primitives and rendering flags. Preserve unresolved percent and `auto` lengths.
- [x] Typed authoring for RmlUi's transform primitives and native property application.
- [x] Owned parsed transform snapshots preserve primitive order and units before property application.
- [x] Independent mutable property specifications with ordered parser chains and local property and shorthand IDs. The [effect inventory](effect-inventory.md#propertyspecificationh) tracks remaining native registration overloads and dictionary operations.
- [x] Append parsers and change relative targets on registered custom properties and independent property specifications. Existing parsed defaults and concrete declarations retain their values.
- [x] Native XML event parsing, persistent CDATA tags and custom tag handlers. Native text measurement and line layout, projected bounds, rectangular clipping and typed color-stop and box-shadow variants.
- [x] Native manual formatting and anchored positioning and owned managed memory streams.
- [x] Managed access to native data variable addresses, including current array indices, scalar definitions and writable leaves. See [data binding](data-binding.md) for conversion and lifetime behavior.
- [x] Element style inspection and owned copies of inline declarations, stylesheet decorator instancing, and manager-owned callback textures. See [styles](styles.md) and the [graphics inventory](graphics-inventory.md).
- [x] Registered native child handlers and owned XML parser snapshots, with explicit tag handlers taking precedence. See the [extension inventory](extension-inventory.md).
- [x] Explicit XML handler lookup and Lua vector and color userdata writes with native lifetime handling. See the [extension inventory](extension-inventory.md).
- [x] Managed script associations for custom elements and reflection-free Lua property and method schemas. See the [extension inventory](extension-inventory.md) and [Lua guide](lua.md).
- [x] Scoped clip masks, layer captures, scripted alpha masks, and reusable native geometry for custom drawing. Recorder tests exercise lifetime and routing. A Skia pixel test checks the alpha mask result. See the [rendering guide](rendering.md).
- [x] Scoped custom backdrop filters with separate read and write clipping. Recorder and Skia pixel tests cover two-pass compositing and clip restoration. See the [rendering guide](rendering.md#composite-a-filtered-backdrop).
- [x] Native document header processing, guarded template cycles, and RML entity handling, splitting, ASCII case operations, decimal zero trimming and UTF-8 offsets and seeking.
- [x] [Math and pixel-grid helpers](value-inventory.md#mathh), including distinct midpoint rules and native random functions.
- [x] [Pinned vector math and matrix construction](value-inventory.md#matrix4h), including native shear composition and the managed renderer's row-vector layout.
- [x] [Local property dictionaries](effect-inventory.md#propertyspecificationh), including transactional parsing, local defaults, pending declarations, and native formatting.
- [x] Same-specification local dictionary import and merge, across ordinary properties, custom properties, and pending shorthands.
- [x] Named local dictionary lookup, copy, removal and source metadata for longhands, custom properties and pending shorthands.
- [x] Local dictionary lookup, copy and removal by longhand or pending shorthand ID. Authored decorator and filter declarations have ordered argument snapshots.
- [x] Atomic application of inline property dictionaries with custom properties, pending shorthand expressions and inherited variable invalidation.
- [x] Stylesheet reload with preserved compiled contents on failure, explicit ownership of displaced rules, and recompilable live views.
- [x] [Late data-model bindings](data-binding.md#bind-variables-after-loading-a-document) and [checked variant parsing](value-inventory.md#typeconverterh) for Boolean, floating-point, vector, and floating-point color values.
- [x] Native data-model name and variable-kind snapshots, checked integral variant parsing, and native numeric unit formatting.
- [x] Optional compiled geometry handles for clip-mask and shader draws, with borrowed-mesh fallback.
- [x] Manager-owned geometry for scoped clip masks, with draw-state restoration and handle reuse across frames.
- [x] Ordered retained clip-mask lists with per-mask transforms and validation before the active mask changes.
- [x] Retained draws at content-relative offsets with the same geometry across ordinary, shader, and callback-texture draws.
- [x] [Filtered retained decorator meshes](rendering.md#filter-a-custom-element-drawing-layer) preserve texture and inherited clipping, and recover the enclosing layer on renderer callback failure.
- [x] [Raw text-node access](dom-and-events.md#raw-text-nodes), including native layout invalidation, retained child nodes and layout suppression.
- [x] [Read-only context roots](hit-testing.md#context-root), with native bounds and selectors across loaded documents.
- [x] Owned child snapshots with native ordering and DOM membership, including native widget children.
- [x] Inline SVG operations that check source mode and live attachment before reading or writing XML.
- [x] Eager SVG and Lottie source loading that checks attachment before opening the source.
- [x] Native property-definition formatting with separate text and conversion status.
- [x] Typed RCSS declaration snapshots by longhand and shorthand ID, including pending variable expressions.
- [x] Standalone registered parser invocation and guarded color channels shared across direct colors, stops and shadows.
- [x] Lua model alias and table-proxy retirement across contexts and shutdown, with stable references after assigning `nil`.
- [x] Lua context and document-collection wrappers detect a closed context and remain distinct from later replacements.
- [x] Lua document, element and control wrappers and their live-access proxies check native lifetime. Registered Lua tag instancers stay owned through replacement and session shutdown.
- [x] Debugger detachment while keeping host tools open, factory restoration, and managed callback failure cleanup.
- [x] Parsed document headers can be replayed after the source document closes. Replay preserves resolved links and skips empty unavailable links.
- [x] Standalone RML head parsing produces owned dependency and source snapshots without mounting a document or executing scripts.
- [x] Offscreen-only layer capture with restoration of the enclosing target after success or callback failure.
- [x] FreeType fallback for missing glyphs, verified against the pinned Latin and emoji font fixtures before and after releasing font resources.
- [x] Custom font ellipsis shaping with whole UTF-8 scalars, native suffix choice, and abbreviated geometry reuse.
- [x] Owned native form submission values that can be inspected before dispatch.
- [x] Deferred event targets and current elements, including anonymous elements and the read-only context root.
- [x] Typed owned event parameter reads with checked numeric conversions and exact vector, color and decoration-list types.
- [x] Synchronous event endpoints expose event-time tags and focus pseudo-class state alongside identity, and can inspect native ancestors during dispatch.
- [x] Per-dispatch event flags that preserve registered settings and native default actions.
- [x] Byte-color variants use the pinned RCSS converter. Floating-point colors retain their separate native component syntax.
- [x] Lua listeners resolve the owner's document on every dispatch, including retained elements between detach and reattach.
- [x] [Native variant formatting](value-inventory.md#typeconverterh) and [diagnostic logging](foundation-inventory.md#logh) through session APIs.
- [x] Native quad, line, rounded background and border generation with owned mesh data.
- [x] Cross-document import of native progress elements recreates each fill and preserves the source's value, maximum and direction.
- [x] Cross-document import of native forms preserves supported controls and rebuilds submission fields from the destination tree.
- [x] Eligible textareas preserve authored attributes and literal text in fresh destination editors. Active composition and unsupported editor states are rejected.
- [x] Managed XML handlers can be removed or reconfigured between parses, including validation of child dependencies and preservation of the active registration on failure.
- [x] Captured Lua functions preserve closure identity. Element liveness follows native observer ownership, and ordinary subscriptions can request an exactly-once detach notification.
- [ ] Remaining native XML handlers, scripting, geometry, layout and lifetime operations. Preserve stream and handle ownership and distinguish engine-owned internals from a useful managed equivalent.
- [x] MonoGame advanced effects and pixel tests on Windows x64 with DesktopGL and WindowsDX HiDef. Earlier DesktopGL pixel checks also passed on macOS arm64. See [MonoGame support](monogame.md#offscreen-layers-and-filters).
- [x] Opt-in SDL GPU stencil clip masks, layers, texture and mask capture, filters, gradients and the creation shader. Windows device tests cover both SDL Direct3D 12 and Vulkan. Direct3D 11 built-in filter and host-state pixel tests pass on WARP.
- [x] OpenGL 3 readback on Windows and Linux x64 under WSL covers a gradient processed by a color filter and its unfiltered redraw.
- [x] Hosted macOS arm64 verifies OpenGL pixel output through Cocoa and managed SDL GPU Metal presentation and pixel output on .NET 10 and 11. Hosted Linux x64 and arm64 verify native SDL GPU effects through Mesa software Vulkan. [ABI 76 Verify](https://github.com/ShadowNineX/RmlUiSharp/actions/runs/53120283209)
- [ ] Qualify other MonoGame backends and complete remaining renderer-specific gaps. Establish physical-device qualification separately from build coverage.
- [ ] Cross-platform behavioral qualification for all supported RIDs and both TFMs, including package consumers, Native AOT, and explicit handling of skipped device tests. Audit overloads independently of declaration-name coverage.

## Verification standard

For each addition, compare the pinned declaration with its native bridge and managed signature. Preserve the native ownership, dispatch, source resolution and failure behavior. Add XML documentation, a focused xUnit v3 success case, boundary tests where meaningful and Rust tests for new native conversion or lifetime behavior. Graphics tests should verify real outputs. A skipped device test means the corresponding configuration remains unverified.

The managed projects target .NET 11 and .NET 10. Run the [verification commands](building.md) on each platform and validate the clean NuGet consumer before shipping. An available method, a compiled backend and a tested graphics feature are distinct milestones.

All 146 pinned RmlUi 6.3 unit cases passed on Linux x64. The main runner used the exact staged ABI 79 Core and Debugger libraries for 144 cases and 8,235 assertions. A separate runner exercised the two cases that compile internal data-model and data-expression sources directly, using the guarded data-model source from the same build. Both cases and all 71 assertions passed. The managed suites and renderer pixel tests verify the C# routes and graphics output independently. [Pinned upstream unit sources](https://github.com/mikke89/RmlUi/tree/6.3/Tests/Source/UnitTests)

The official, unmodified RmlUi 6.3 source passed all 146 cases and 8,306 assertions on Windows x64 with MSVC Release and FreeType 2.15.0. To reproduce, configure the [pinned upstream source](../native/rmlui-rs/CMakeLists.txt) with `BUILD_TESTING=ON`, `BUILD_SHARED_LIBS=OFF` and `RMLUI_BACKEND=Win32_GL2`. Build the `rmlui_unit_tests` target with `--config Release` and run the executable from the upstream `Samples` directory. [Official RmlUi 6.3 source](https://github.com/mikke89/RmlUi/tree/6.3)

The Windows result covers the official static source build. The [staged upstream runner](../tools/verify-upstream-native-tests.sh) runs on Linux x64. On Windows, the packaged DLLs omit private C++ symbols the upstream suite references, including `TransformState::GetTransform` and `Debugger::ElementInfo::GetStaticClassIdentifier`. The [managed verification and package smoke checks](building.md) exercise the staged Windows DLLs.
