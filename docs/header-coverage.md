# Pinned RmlUi 6.3 header inventory coverage

This audit covers every `.h`, `.hpp` and `.inl` file under the pinned `Include/RmlUi` tree. CI checks each detected function name against its linked inventory. **Manual** covers files with no names detected by the line-based check, including type definitions and inline implementations. **Dependency** identifies third-party containers excluded by the native configuration. The linked inventories describe available APIs, narrowed implementations and remaining gaps. Review test and ownership evidence there.

Run `dotnet run --file tools/inventory.cs` to verify the inventories and this report. After changing inventory scope or the pinned include tree, regenerate the report with `dotnet run --file tools/inventory.cs -- --write-header-coverage`. The normal check is read-only. Add `-p:NuGetAudit=false` when running offline if NuGet audit is unavailable.

Run `dotnet run --file tools/inventory.cs -- --write-declaration-manifest` to export `artifacts/upstream-parity/header-declarations.json`. It records the scope and inventory pages for each header, and the function name, normalized signature text and one-based source lines for each detected spelling. Multiline parameter lists and trailing qualifiers are retained. Within a header, identical normalized spellings share a row with every occurrence recorded. For exact matching, use the header path and the signature text together. `unresolvedNames` lists detected names without a captured signature.

Each detected spelling can link to matching inventory entries by repository path and line. `familyStatus` reports a table row's explicit Available, Partial, Gap or Internal label for the whole family. A null status links to a name reference without a classified row. Multiple references retain their own labels and context. Use the referenced rows and the exact behavioral evidence to assess individual overloads.

Declaration extraction starts from the same name detector used in CI. It follows balanced function parameters through a declaration or inline body opening. It preserves parameter names, default arguments and qualifiers as written. C++ namespaces, class scopes, preprocessing, equivalent type spellings, constructors, operators, enums and fields still need manual review.

The [behavioral test catalog](header-test-evidence.json) adds selected evidence for custom fonts, renderer effects, computed and authored transforms, native instancers, XML and document headers, scalar data models, text utilities, URL editing, byte colors, property dictionaries, sprite sheets and manual layout. Each row describes the asserted cases in its test and records the exact header signatures. The inventory check verifies that these signatures and xUnit method declarations still exist. The catalog records the tested source revision and platform qualification. Unlisted declarations carry no catalog assessment.

The inventory covers **133 of 133 files**. The automated check tracks **1060 distinct names by file** across **98 files**, with **1277 distinct signature spellings by file** available in the manifest.

**1222 spellings** have at least one linked behavioral test. **55 spellings** have no exact test link yet. A linked test can exercise only part of a declaration. These figures measure catalog coverage and cannot establish API parity.

In manifest schema 4, each declaration's `testEvidenceIndices` contains zero-based positions in `behavioralTestEvidence.entries` for the same header and signature. Native evidence identifies its test kind separately. The last column below counts distinct linked spellings over detected spellings. A dash means no spellings were detected.

## Root

| Header | Inventory status | Linked / detected |
| --- | --- | ---: |
| `Core.h` | Manual · [foundation-inventory.md](foundation-inventory.md) | — |
| `Debugger.h` | Manual · [foundation-inventory.md](foundation-inventory.md) | — |
| `Lua.h` | Manual · [foundation-inventory.md](foundation-inventory.md) | — |

## Config

| Header | Inventory status | Linked / detected |
| --- | --- | ---: |
| `Config/Config.h` | Manual · [foundation-inventory.md](foundation-inventory.md) | — |

## Core

| Header | Inventory status | Linked / detected |
| --- | --- | ---: |
| `Core/Animation.h` | Manual · [style-types-inventory.md](style-types-inventory.md) | — |
| `Core/BaseXMLParser.h` | 9 checked · [extension-inventory.md](extension-inventory.md) | 9 / 9 |
| `Core/Box.h` | 8 checked · [style-inventory.md](style-inventory.md) | 9 / 9 |
| `Core/CallbackTexture.h` | 6 checked · [graphics-inventory.md](graphics-inventory.md) | 6 / 6 |
| `Core/Colour.h` | 2 checked · [value-inventory.md](value-inventory.md) | 3 / 3 |
| `Core/Colour.inl` | Manual · [value-inventory.md](value-inventory.md) | — |
| `Core/CompiledFilterShader.h` | 2 checked · [graphics-inventory.md](graphics-inventory.md) | 2 / 2 |
| `Core/ComputedValues.h` | 101 checked · [style-types-inventory.md](style-types-inventory.md) | 183 / 183 |
| `Core/Context.h` | 51 checked · [api-inventory.md](api-inventory.md) | 56 / 56 |
| `Core/ContextInstancer.h` | 2 checked · [factory-inventory.md](factory-inventory.md) | 2 / 2 |
| `Core/ConvolutionFilter.h` | 2 checked · [style-types-inventory.md](style-types-inventory.md) | 3 / 3 |
| `Core/Core.h` | 27 checked · [api-inventory.md](api-inventory.md) | 30 / 30 |
| `Core/DataModelHandle.h` | 14 checked · [api-inventory.md](api-inventory.md), [data-inventory.md](data-inventory.md) | 11 / 15 |
| `Core/DataStructHandle.h` | 1 checked · [data-inventory.md](data-inventory.md) | 1 / 3 |
| `Core/DataTypeRegister.h` | 5 checked · [data-inventory.md](data-inventory.md) | 4 / 5 |
| `Core/DataTypes.h` | Manual · [style-types-inventory.md](style-types-inventory.md) | — |
| `Core/DataVariable.h` | 8 checked · [data-inventory.md](data-inventory.md) | 15 / 17 |
| `Core/Debug.h` | 1 checked · [foundation-inventory.md](foundation-inventory.md) | 1 / 1 |
| `Core/DecorationTypes.h` | Manual · [style-types-inventory.md](style-types-inventory.md) | — |
| `Core/Decorator.h` | 7 checked · [effect-inventory.md](effect-inventory.md) | 7 / 7 |
| `Core/Dictionary.h` | 2 checked · [foundation-inventory.md](foundation-inventory.md) | 3 / 3 |
| `Core/EffectSpecification.h` | 1 checked · [effect-inventory.md](effect-inventory.md) | 1 / 1 |
| `Core/Element.h` | 117 checked · [api-inventory.md](api-inventory.md) | 128 / 133 |
| `Core/Element.inl` | Manual · [style-types-inventory.md](style-types-inventory.md) | — |
| `Core/ElementDocument.h` | 21 checked · [api-inventory.md](api-inventory.md) | 21 / 21 |
| `Core/ElementInstancer.h` | 4 checked · [factory-inventory.md](factory-inventory.md) | 5 / 7 |
| `Core/ElementScroll.h` | 8 checked · [factory-inventory.md](factory-inventory.md) | 8 / 8 |
| `Core/ElementText.h` | 7 checked · [factory-inventory.md](factory-inventory.md) | 7 / 7 |
| `Core/ElementUtilities.h` | 13 checked · [factory-inventory.md](factory-inventory.md) | 13 / 13 |
| `Core/Event.h` | 15 checked · [interface-inventory.md](interface-inventory.md) | 15 / 15 |
| `Core/EventInstancer.h` | 2 checked · [factory-inventory.md](factory-inventory.md) | 2 / 2 |
| `Core/EventListener.h` | 3 checked · [interface-inventory.md](interface-inventory.md) | 3 / 3 |
| `Core/EventListenerInstancer.h` | 1 checked · [factory-inventory.md](factory-inventory.md) | 1 / 1 |
| `Core/Factory.h` | 31 checked · [stylesheet-inventory.md](stylesheet-inventory.md) | 30 / 31 |
| `Core/FileInterface.h` | 7 checked · [interface-inventory.md](interface-inventory.md) | 7 / 7 |
| `Core/Filter.h` | 3 checked · [effect-inventory.md](effect-inventory.md) | 3 / 3 |
| `Core/FontEffect.h` | 9 checked · [effect-inventory.md](effect-inventory.md) | 9 / 9 |
| `Core/FontEffectInstancer.h` | 2 checked · [effect-inventory.md](effect-inventory.md) | 2 / 2 |
| `Core/FontEngineInterface.h` | 10 checked · [interface-inventory.md](interface-inventory.md) | 12 / 12 |
| `Core/FontGlyph.h` | 1 checked · [style-types-inventory.md](style-types-inventory.md) | 1 / 1 |
| `Core/FontMetrics.h` | Manual · [style-types-inventory.md](style-types-inventory.md) | — |
| `Core/Geometry.h` | 3 checked · [graphics-inventory.md](graphics-inventory.md) | 3 / 3 |
| `Core/Header.h` | Manual · [foundation-inventory.md](foundation-inventory.md) | — |
| `Core/ID.h` | Manual · [style-types-inventory.md](style-types-inventory.md) | — |
| `Core/Input.h` | Manual · [style-types-inventory.md](style-types-inventory.md) | — |
| `Core/Log.h` | 2 checked · [foundation-inventory.md](foundation-inventory.md) | 2 / 2 |
| `Core/Math.h` | 33 checked · [value-inventory.md](value-inventory.md) | 39 / 39 |
| `Core/Matrix4.h` | 42 checked · [value-inventory.md](value-inventory.md) | 37 / 46 |
| `Core/Matrix4.inl` | Manual · [value-inventory.md](value-inventory.md) | — |
| `Core/Mesh.h` | Manual · [graphics-inventory.md](graphics-inventory.md) | — |
| `Core/MeshUtilities.h` | 4 checked · [graphics-inventory.md](graphics-inventory.md) | 5 / 5 |
| `Core/NumericValue.h` | Manual · [value-inventory.md](value-inventory.md) | — |
| `Core/ObserverPtr.h` | 3 checked · [foundation-inventory.md](foundation-inventory.md) | 2 / 3 |
| `Core/Platform.h` | Manual · [foundation-inventory.md](foundation-inventory.md) | — |
| `Core/Plugin.h` | 12 checked · [interface-inventory.md](interface-inventory.md) | 12 / 12 |
| `Core/Profiling.h` | Manual · [foundation-inventory.md](foundation-inventory.md) | — |
| `Core/PropertiesIteratorView.h` | 1 checked · [style-types-inventory.md](style-types-inventory.md) | 1 / 1 |
| `Core/Property.h` | 3 checked · [style-inventory.md](style-inventory.md) | 3 / 3 |
| `Core/PropertyDefinition.h` | 9 checked · [style-inventory.md](style-inventory.md) | 9 / 9 |
| `Core/PropertyDictionary.h` | 18 checked · [effect-inventory.md](effect-inventory.md) | 18 / 18 |
| `Core/PropertyIdSet.h` | 8 checked · [style-types-inventory.md](style-types-inventory.md) | 8 / 9 |
| `Core/PropertyParser.h` | 1 checked · [style-types-inventory.md](style-types-inventory.md) | 1 / 1 |
| `Core/PropertySpecification.h` | 11 checked · [effect-inventory.md](effect-inventory.md) | 14 / 14 |
| `Core/Rectangle.h` | 26 checked · [value-inventory.md](value-inventory.md) | 29 / 29 |
| `Core/RenderBox.h` | 9 checked · [style-inventory.md](style-inventory.md) | 9 / 9 |
| `Core/RenderInterface.h` | 21 checked · [interface-inventory.md](interface-inventory.md) | 21 / 21 |
| `Core/RenderInterfaceCompatibility.h` | 14 checked · [style-types-inventory.md](style-types-inventory.md) | 22 / 22 |
| `Core/RenderManager.h` | 23 checked · [graphics-inventory.md](graphics-inventory.md) | 24 / 24 |
| `Core/ScriptInterface.h` | 1 checked · [extension-inventory.md](extension-inventory.md) | 1 / 1 |
| `Core/ScrollTypes.h` | Manual · [style-types-inventory.md](style-types-inventory.md) | — |
| `Core/Span.h` | 5 checked · [foundation-inventory.md](foundation-inventory.md) | 4 / 5 |
| `Core/Spritesheet.h` | 6 checked · [effect-inventory.md](effect-inventory.md) | 6 / 6 |
| `Core/StableVector.h` | 7 checked · [foundation-inventory.md](foundation-inventory.md) | 3 / 7 |
| `Core/Stream.h` | 17 checked · [factory-inventory.md](factory-inventory.md) | 19 / 22 |
| `Core/StreamMemory.h` | 16 checked · [extension-inventory.md](extension-inventory.md) | 15 / 16 |
| `Core/StringUtilities.h` | 29 checked · [extension-inventory.md](extension-inventory.md) | 30 / 33 |
| `Core/StyleSheet.h` | 8 checked · [stylesheet-inventory.md](stylesheet-inventory.md) | 8 / 8 |
| `Core/StyleSheetContainer.h` | 5 checked · [stylesheet-inventory.md](stylesheet-inventory.md) | 5 / 5 |
| `Core/StyleSheetSpecification.h` | 18 checked · [style-inventory.md](style-inventory.md) | 20 / 20 |
| `Core/StyleSheetTypes.h` | Manual · [style-types-inventory.md](style-types-inventory.md) | — |
| `Core/StyleTypes.h` | 2 checked · [style-types-inventory.md](style-types-inventory.md) | 2 / 2 |
| `Core/SystemInterface.h` | 9 checked · [interface-inventory.md](interface-inventory.md) | 9 / 9 |
| `Core/TextInputContext.h` | 7 checked · [interface-inventory.md](interface-inventory.md) | 7 / 7 |
| `Core/TextInputHandler.h` | 3 checked · [interface-inventory.md](interface-inventory.md) | 3 / 3 |
| `Core/TextShapingContext.h` | Manual · [style-types-inventory.md](style-types-inventory.md) | — |
| `Core/Texture.h` | 4 checked · [graphics-inventory.md](graphics-inventory.md) | 4 / 4 |
| `Core/Traits.h` | 7 checked · [foundation-inventory.md](foundation-inventory.md) | 7 / 11 |
| `Core/Transform.h` | 6 checked · [graphics-inventory.md](graphics-inventory.md) | 7 / 7 |
| `Core/TransformPrimitive.h` | Manual · [value-inventory.md](value-inventory.md) | — |
| `Core/Tween.h` | 2 checked · [style-inventory.md](style-inventory.md) | 1 / 2 |
| `Core/TypeConverter.h` | 3 checked · [value-inventory.md](value-inventory.md) | 20 / 22 |
| `Core/TypeConverter.inl` | 1 checked · [value-inventory.md](value-inventory.md) | 21 / 25 |
| `Core/Types.h` | Manual · [foundation-inventory.md](foundation-inventory.md) | — |
| `Core/URL.h` | 27 checked · [extension-inventory.md](extension-inventory.md) | 27 / 27 |
| `Core/UniqueRenderResource.h` | 1 checked · [foundation-inventory.md](foundation-inventory.md) | 0 / 1 |
| `Core/Unit.h` | 1 checked · [value-inventory.md](value-inventory.md) | 1 / 1 |
| `Core/Utilities.h` | 1 checked · [extension-inventory.md](extension-inventory.md) | 1 / 1 |
| `Core/Variant.h` | 5 checked · [value-inventory.md](value-inventory.md) | 4 / 5 |
| `Core/Variant.inl` | Manual · [value-inventory.md](value-inventory.md) | — |
| `Core/Vector2.h` | 6 checked · [value-inventory.md](value-inventory.md) | 6 / 6 |
| `Core/Vector2.inl` | Manual · [value-inventory.md](value-inventory.md) | — |
| `Core/Vector3.h` | 5 checked · [value-inventory.md](value-inventory.md) | 5 / 5 |
| `Core/Vector3.inl` | Manual · [value-inventory.md](value-inventory.md) | — |
| `Core/Vector4.h` | 5 checked · [value-inventory.md](value-inventory.md) | 5 / 5 |
| `Core/Vector4.inl` | Manual · [value-inventory.md](value-inventory.md) | — |
| `Core/Vertex.h` | Manual · [value-inventory.md](value-inventory.md) | — |
| `Core/XMLNodeHandler.h` | 3 checked · [extension-inventory.md](extension-inventory.md) | 3 / 3 |
| `Core/XMLParser.h` | 10 checked · [extension-inventory.md](extension-inventory.md) | 10 / 10 |

## Core/Containers

| Header | Inventory status | Linked / detected |
| --- | --- | ---: |
| `Core/Containers/robin_hood.h` | Dependency · [foundation-inventory.md](foundation-inventory.md) | — |

## Core/Containers/itlib

| Header | Inventory status | Linked / detected |
| --- | --- | ---: |
| `Core/Containers/itlib/flat_map.hpp` | Dependency · [foundation-inventory.md](foundation-inventory.md) | — |
| `Core/Containers/itlib/flat_set.hpp` | Dependency · [foundation-inventory.md](foundation-inventory.md) | — |

## Core/Elements

| Header | Inventory status | Linked / detected |
| --- | --- | ---: |
| `Core/Elements/ElementForm.h` | 1 checked · [control-inventory.md](control-inventory.md) | 1 / 1 |
| `Core/Elements/ElementFormControl.h` | 7 checked · [control-inventory.md](control-inventory.md) | 7 / 7 |
| `Core/Elements/ElementFormControlInput.h` | 7 checked · [control-inventory.md](control-inventory.md) | 7 / 7 |
| `Core/Elements/ElementFormControlSelect.h` | 13 checked · [control-inventory.md](control-inventory.md) | 14 / 14 |
| `Core/Elements/ElementFormControlTextArea.h` | 15 checked · [control-inventory.md](control-inventory.md) | 15 / 15 |
| `Core/Elements/ElementProgress.h` | 5 checked · [control-inventory.md](control-inventory.md) | 5 / 5 |
| `Core/Elements/ElementTabSet.h` | 7 checked · [control-inventory.md](control-inventory.md) | 9 / 9 |

## Debugger

| Header | Inventory status | Linked / detected |
| --- | --- | ---: |
| `Debugger/Debugger.h` | 5 checked · [data-inventory.md](data-inventory.md) | 5 / 5 |
| `Debugger/Header.h` | Manual · [foundation-inventory.md](foundation-inventory.md) | — |

## Lottie

| Header | Inventory status | Linked / detected |
| --- | --- | ---: |
| `Lottie/ElementLottie.h` | 2 checked · [extension-inventory.md](extension-inventory.md) | 2 / 2 |

## Lua

| Header | Inventory status | Linked / detected |
| --- | --- | ---: |
| `Lua/Header.h` | Manual · [foundation-inventory.md](foundation-inventory.md) | — |
| `Lua/IncludeLua.h` | Manual · [extension-inventory.md](extension-inventory.md) | — |
| `Lua/Interpreter.h` | 7 checked · [extension-inventory.md](extension-inventory.md) | 5 / 7 |
| `Lua/Lua.h` | 1 checked · [extension-inventory.md](extension-inventory.md) | 2 / 2 |
| `Lua/LuaType.h` | 11 checked · [extension-inventory.md](extension-inventory.md) | 11 / 11 |
| `Lua/LuaType.inl` | Manual · [extension-inventory.md](extension-inventory.md) | — |
| `Lua/Utilities.h` | 9 checked · [extension-inventory.md](extension-inventory.md) | 9 / 9 |

## SVG

| Header | Inventory status | Linked / detected |
| --- | --- | ---: |
| `SVG/ElementSVG.h` | 4 checked · [extension-inventory.md](extension-inventory.md) | 4 / 4 |
