# Pinned RmlUi 6.3 header inventory coverage

This audit covers every `.h`, `.hpp` and `.inl` file under the pinned `Include/RmlUi` tree. CI checks each detected function name against its linked inventory. **Manual** covers files with no names detected by the line-based check, including type definitions and inline implementations. **Dependency** identifies third-party containers excluded by the native configuration. The linked inventories describe available APIs, narrowed implementations and remaining gaps. Review test and ownership evidence there.

Run `dotnet run --file tools/inventory.cs` to verify the inventories and this report. After changing inventory scope or the pinned include tree, regenerate the report with `dotnet run --file tools/inventory.cs -- --write-header-coverage`. The normal check is read-only. Add `-p:NuGetAudit=false` when running offline if NuGet audit is unavailable.

Run `dotnet run --file tools/inventory.cs -- --write-declaration-manifest` to export `artifacts/upstream-parity/header-declarations.json`. It records the scope and inventory pages for each header, and the function name, normalized signature text and one-based source lines for each detected spelling. Multiline parameter lists and trailing qualifiers are retained. Within a header, identical normalized spellings share a row with every occurrence recorded. For exact matching, use the header path and the signature text together. `unresolvedNames` lists detected names without a captured signature.

Each detected spelling can link to matching inventory entries by repository path and line. `familyStatus` reports a table row's explicit Available, Partial, Gap or Internal label for the whole family. A null status links to a name reference without a classified row. Multiple references retain their own labels and context. Use the referenced rows and the exact behavioral evidence to assess individual overloads.

Declaration extraction starts from the same name detector used in CI. It follows balanced function parameters through a declaration or inline body opening. It preserves parameter names, default arguments and qualifiers as written. C++ namespaces, class scopes, preprocessing, equivalent type spellings, constructors, operators, enums and fields still need manual review.

The [behavioral test catalog](header-test-evidence.json) adds selected evidence for custom fonts, renderer effects, computed and authored transforms, native instancers, XML and document headers, scalar data models, text utilities, URL editing, byte colors, property dictionaries, sprite sheets and manual layout. Each row describes the asserted cases in its test and records the exact header signatures. The inventory check verifies that these signatures and xUnit method declarations still exist. The catalog records a Windows x64 pass on .NET 10 and 11 and lists the prior macOS arm64 compositor qualification. Unlisted declarations carry no catalog assessment.

The inventory covers **133 of 133 files**. The automated check tracks **1060 distinct names by file** across **98 files**, with **1277 distinct signature spellings by file** available in the manifest.

## Root

| Header | Inventory status |
| --- | --- |
| `Core.h` | Manual · [foundation-inventory.md](foundation-inventory.md) |
| `Debugger.h` | Manual · [foundation-inventory.md](foundation-inventory.md) |
| `Lua.h` | Manual · [foundation-inventory.md](foundation-inventory.md) |

## Config

| Header | Inventory status |
| --- | --- |
| `Config/Config.h` | Manual · [foundation-inventory.md](foundation-inventory.md) |

## Core

| Header | Inventory status |
| --- | --- |
| `Core/Animation.h` | Manual · [style-types-inventory.md](style-types-inventory.md) |
| `Core/BaseXMLParser.h` | 9 checked · [extension-inventory.md](extension-inventory.md) |
| `Core/Box.h` | 8 checked · [style-inventory.md](style-inventory.md) |
| `Core/CallbackTexture.h` | 6 checked · [graphics-inventory.md](graphics-inventory.md) |
| `Core/Colour.h` | 2 checked · [value-inventory.md](value-inventory.md) |
| `Core/Colour.inl` | Manual · [value-inventory.md](value-inventory.md) |
| `Core/CompiledFilterShader.h` | 2 checked · [graphics-inventory.md](graphics-inventory.md) |
| `Core/ComputedValues.h` | 101 checked · [style-types-inventory.md](style-types-inventory.md) |
| `Core/Context.h` | 51 checked · [api-inventory.md](api-inventory.md) |
| `Core/ContextInstancer.h` | 2 checked · [factory-inventory.md](factory-inventory.md) |
| `Core/ConvolutionFilter.h` | 2 checked · [style-types-inventory.md](style-types-inventory.md) |
| `Core/Core.h` | 27 checked · [api-inventory.md](api-inventory.md) |
| `Core/DataModelHandle.h` | 14 checked · [api-inventory.md](api-inventory.md), [data-inventory.md](data-inventory.md) |
| `Core/DataStructHandle.h` | 1 checked · [data-inventory.md](data-inventory.md) |
| `Core/DataTypeRegister.h` | 5 checked · [data-inventory.md](data-inventory.md) |
| `Core/DataTypes.h` | Manual · [style-types-inventory.md](style-types-inventory.md) |
| `Core/DataVariable.h` | 8 checked · [data-inventory.md](data-inventory.md) |
| `Core/Debug.h` | 1 checked · [foundation-inventory.md](foundation-inventory.md) |
| `Core/DecorationTypes.h` | Manual · [style-types-inventory.md](style-types-inventory.md) |
| `Core/Decorator.h` | 7 checked · [effect-inventory.md](effect-inventory.md) |
| `Core/Dictionary.h` | 2 checked · [foundation-inventory.md](foundation-inventory.md) |
| `Core/EffectSpecification.h` | 1 checked · [effect-inventory.md](effect-inventory.md) |
| `Core/Element.h` | 117 checked · [api-inventory.md](api-inventory.md) |
| `Core/Element.inl` | Manual · [style-types-inventory.md](style-types-inventory.md) |
| `Core/ElementDocument.h` | 21 checked · [api-inventory.md](api-inventory.md) |
| `Core/ElementInstancer.h` | 4 checked · [factory-inventory.md](factory-inventory.md) |
| `Core/ElementScroll.h` | 8 checked · [factory-inventory.md](factory-inventory.md) |
| `Core/ElementText.h` | 7 checked · [factory-inventory.md](factory-inventory.md) |
| `Core/ElementUtilities.h` | 13 checked · [factory-inventory.md](factory-inventory.md) |
| `Core/Event.h` | 15 checked · [interface-inventory.md](interface-inventory.md) |
| `Core/EventInstancer.h` | 2 checked · [factory-inventory.md](factory-inventory.md) |
| `Core/EventListener.h` | 3 checked · [interface-inventory.md](interface-inventory.md) |
| `Core/EventListenerInstancer.h` | 1 checked · [factory-inventory.md](factory-inventory.md) |
| `Core/Factory.h` | 31 checked · [stylesheet-inventory.md](stylesheet-inventory.md) |
| `Core/FileInterface.h` | 7 checked · [interface-inventory.md](interface-inventory.md) |
| `Core/Filter.h` | 3 checked · [effect-inventory.md](effect-inventory.md) |
| `Core/FontEffect.h` | 9 checked · [effect-inventory.md](effect-inventory.md) |
| `Core/FontEffectInstancer.h` | 2 checked · [effect-inventory.md](effect-inventory.md) |
| `Core/FontEngineInterface.h` | 10 checked · [interface-inventory.md](interface-inventory.md) |
| `Core/FontGlyph.h` | 1 checked · [style-types-inventory.md](style-types-inventory.md) |
| `Core/FontMetrics.h` | Manual · [style-types-inventory.md](style-types-inventory.md) |
| `Core/Geometry.h` | 3 checked · [graphics-inventory.md](graphics-inventory.md) |
| `Core/Header.h` | Manual · [foundation-inventory.md](foundation-inventory.md) |
| `Core/ID.h` | Manual · [style-types-inventory.md](style-types-inventory.md) |
| `Core/Input.h` | Manual · [style-types-inventory.md](style-types-inventory.md) |
| `Core/Log.h` | 2 checked · [foundation-inventory.md](foundation-inventory.md) |
| `Core/Math.h` | 33 checked · [value-inventory.md](value-inventory.md) |
| `Core/Matrix4.h` | 42 checked · [value-inventory.md](value-inventory.md) |
| `Core/Matrix4.inl` | Manual · [value-inventory.md](value-inventory.md) |
| `Core/Mesh.h` | Manual · [graphics-inventory.md](graphics-inventory.md) |
| `Core/MeshUtilities.h` | 4 checked · [graphics-inventory.md](graphics-inventory.md) |
| `Core/NumericValue.h` | Manual · [value-inventory.md](value-inventory.md) |
| `Core/ObserverPtr.h` | 3 checked · [foundation-inventory.md](foundation-inventory.md) |
| `Core/Platform.h` | Manual · [foundation-inventory.md](foundation-inventory.md) |
| `Core/Plugin.h` | 12 checked · [interface-inventory.md](interface-inventory.md) |
| `Core/Profiling.h` | Manual · [foundation-inventory.md](foundation-inventory.md) |
| `Core/PropertiesIteratorView.h` | 1 checked · [style-types-inventory.md](style-types-inventory.md) |
| `Core/Property.h` | 3 checked · [style-inventory.md](style-inventory.md) |
| `Core/PropertyDefinition.h` | 9 checked · [style-inventory.md](style-inventory.md) |
| `Core/PropertyDictionary.h` | 18 checked · [effect-inventory.md](effect-inventory.md) |
| `Core/PropertyIdSet.h` | 8 checked · [style-types-inventory.md](style-types-inventory.md) |
| `Core/PropertyParser.h` | 1 checked · [style-types-inventory.md](style-types-inventory.md) |
| `Core/PropertySpecification.h` | 11 checked · [effect-inventory.md](effect-inventory.md) |
| `Core/Rectangle.h` | 26 checked · [value-inventory.md](value-inventory.md) |
| `Core/RenderBox.h` | 9 checked · [style-inventory.md](style-inventory.md) |
| `Core/RenderInterface.h` | 21 checked · [interface-inventory.md](interface-inventory.md) |
| `Core/RenderInterfaceCompatibility.h` | 14 checked · [style-types-inventory.md](style-types-inventory.md) |
| `Core/RenderManager.h` | 23 checked · [graphics-inventory.md](graphics-inventory.md) |
| `Core/ScriptInterface.h` | 1 checked · [extension-inventory.md](extension-inventory.md) |
| `Core/ScrollTypes.h` | Manual · [style-types-inventory.md](style-types-inventory.md) |
| `Core/Span.h` | 5 checked · [foundation-inventory.md](foundation-inventory.md) |
| `Core/Spritesheet.h` | 6 checked · [effect-inventory.md](effect-inventory.md) |
| `Core/StableVector.h` | 7 checked · [foundation-inventory.md](foundation-inventory.md) |
| `Core/Stream.h` | 17 checked · [factory-inventory.md](factory-inventory.md) |
| `Core/StreamMemory.h` | 16 checked · [extension-inventory.md](extension-inventory.md) |
| `Core/StringUtilities.h` | 29 checked · [extension-inventory.md](extension-inventory.md) |
| `Core/StyleSheet.h` | 8 checked · [stylesheet-inventory.md](stylesheet-inventory.md) |
| `Core/StyleSheetContainer.h` | 5 checked · [stylesheet-inventory.md](stylesheet-inventory.md) |
| `Core/StyleSheetSpecification.h` | 18 checked · [style-inventory.md](style-inventory.md) |
| `Core/StyleSheetTypes.h` | Manual · [style-types-inventory.md](style-types-inventory.md) |
| `Core/StyleTypes.h` | 2 checked · [style-types-inventory.md](style-types-inventory.md) |
| `Core/SystemInterface.h` | 9 checked · [interface-inventory.md](interface-inventory.md) |
| `Core/TextInputContext.h` | 7 checked · [interface-inventory.md](interface-inventory.md) |
| `Core/TextInputHandler.h` | 3 checked · [interface-inventory.md](interface-inventory.md) |
| `Core/TextShapingContext.h` | Manual · [style-types-inventory.md](style-types-inventory.md) |
| `Core/Texture.h` | 4 checked · [graphics-inventory.md](graphics-inventory.md) |
| `Core/Traits.h` | 7 checked · [foundation-inventory.md](foundation-inventory.md) |
| `Core/Transform.h` | 6 checked · [graphics-inventory.md](graphics-inventory.md) |
| `Core/TransformPrimitive.h` | Manual · [value-inventory.md](value-inventory.md) |
| `Core/Tween.h` | 2 checked · [style-inventory.md](style-inventory.md) |
| `Core/TypeConverter.h` | 3 checked · [value-inventory.md](value-inventory.md) |
| `Core/TypeConverter.inl` | 1 checked · [value-inventory.md](value-inventory.md) |
| `Core/Types.h` | Manual · [foundation-inventory.md](foundation-inventory.md) |
| `Core/URL.h` | 27 checked · [extension-inventory.md](extension-inventory.md) |
| `Core/UniqueRenderResource.h` | 1 checked · [foundation-inventory.md](foundation-inventory.md) |
| `Core/Unit.h` | 1 checked · [value-inventory.md](value-inventory.md) |
| `Core/Utilities.h` | 1 checked · [extension-inventory.md](extension-inventory.md) |
| `Core/Variant.h` | 5 checked · [value-inventory.md](value-inventory.md) |
| `Core/Variant.inl` | Manual · [value-inventory.md](value-inventory.md) |
| `Core/Vector2.h` | 6 checked · [value-inventory.md](value-inventory.md) |
| `Core/Vector2.inl` | Manual · [value-inventory.md](value-inventory.md) |
| `Core/Vector3.h` | 5 checked · [value-inventory.md](value-inventory.md) |
| `Core/Vector3.inl` | Manual · [value-inventory.md](value-inventory.md) |
| `Core/Vector4.h` | 5 checked · [value-inventory.md](value-inventory.md) |
| `Core/Vector4.inl` | Manual · [value-inventory.md](value-inventory.md) |
| `Core/Vertex.h` | Manual · [value-inventory.md](value-inventory.md) |
| `Core/XMLNodeHandler.h` | 3 checked · [extension-inventory.md](extension-inventory.md) |
| `Core/XMLParser.h` | 10 checked · [extension-inventory.md](extension-inventory.md) |

## Core/Containers

| Header | Inventory status |
| --- | --- |
| `Core/Containers/robin_hood.h` | Dependency · [foundation-inventory.md](foundation-inventory.md) |

## Core/Containers/itlib

| Header | Inventory status |
| --- | --- |
| `Core/Containers/itlib/flat_map.hpp` | Dependency · [foundation-inventory.md](foundation-inventory.md) |
| `Core/Containers/itlib/flat_set.hpp` | Dependency · [foundation-inventory.md](foundation-inventory.md) |

## Core/Elements

| Header | Inventory status |
| --- | --- |
| `Core/Elements/ElementForm.h` | 1 checked · [control-inventory.md](control-inventory.md) |
| `Core/Elements/ElementFormControl.h` | 7 checked · [control-inventory.md](control-inventory.md) |
| `Core/Elements/ElementFormControlInput.h` | 7 checked · [control-inventory.md](control-inventory.md) |
| `Core/Elements/ElementFormControlSelect.h` | 13 checked · [control-inventory.md](control-inventory.md) |
| `Core/Elements/ElementFormControlTextArea.h` | 15 checked · [control-inventory.md](control-inventory.md) |
| `Core/Elements/ElementProgress.h` | 5 checked · [control-inventory.md](control-inventory.md) |
| `Core/Elements/ElementTabSet.h` | 7 checked · [control-inventory.md](control-inventory.md) |

## Debugger

| Header | Inventory status |
| --- | --- |
| `Debugger/Debugger.h` | 5 checked · [data-inventory.md](data-inventory.md) |
| `Debugger/Header.h` | Manual · [foundation-inventory.md](foundation-inventory.md) |

## Lottie

| Header | Inventory status |
| --- | --- |
| `Lottie/ElementLottie.h` | 2 checked · [extension-inventory.md](extension-inventory.md) |

## Lua

| Header | Inventory status |
| --- | --- |
| `Lua/Header.h` | Manual · [foundation-inventory.md](foundation-inventory.md) |
| `Lua/IncludeLua.h` | Manual · [extension-inventory.md](extension-inventory.md) |
| `Lua/Interpreter.h` | 7 checked · [extension-inventory.md](extension-inventory.md) |
| `Lua/Lua.h` | 1 checked · [extension-inventory.md](extension-inventory.md) |
| `Lua/LuaType.h` | 11 checked · [extension-inventory.md](extension-inventory.md) |
| `Lua/LuaType.inl` | Manual · [extension-inventory.md](extension-inventory.md) |
| `Lua/Utilities.h` | 9 checked · [extension-inventory.md](extension-inventory.md) |

## SVG

| Header | Inventory status |
| --- | --- |
| `SVG/ElementSVG.h` | 4 checked · [extension-inventory.md](extension-inventory.md) |
