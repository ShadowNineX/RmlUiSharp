# RmlUi 6.3 XML, utilities and optional extension inventory

This inventory compares the pinned headers with the managed surface. Available means a corresponding managed operation exists. Partial means an overload, signature, ownership or behavior differs. Gap means no public managed equivalent was found. These labels do not imply test coverage or complete behavioral parity. Constructors, destructors, operators, protected hooks and private members are outside the ordinary declaration-name check. Free functions, templates, macros and public structs are described manually where the line-based checker cannot reliably classify them.

## BaseXMLParser.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/BaseXMLParser.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `RegisterCDATATag`, `IsCDATATag`, `RegisterInnerXMLAttribute` | Gap for configuring a native parser instance. |
| `Parse` | Partial through document loading and `RmlElement.InstanceElementStream`, which parse RML for a specific managed operation rather than exposing a parser or its callbacks. |
| `GetLineNumber`, `GetLineNumberOpenTag`, `HandleElementStart`, `HandleElementEnd`, `HandleData` | Gap for direct parser state and managed parser subclass callbacks. |

`XMLDataType` and native XML attribute dictionaries are part of the parser extension surface, not a managed parser object.

## ScriptInterface.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ScriptInterface.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetScriptObject` | Gap. Native script object pointers and a general managed `ScriptInterface` extension point are not exposed. The optional Lua package provides specific scripting operations instead. |

## StreamMemory.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StreamMemory.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Close`, `IsEOS`, `Length`, `Tell`, `Seek`, `Read`, `Peek`, `Write`, `Truncate`, `PushFront`, `PopFront`, `RawStream`, `Erase`, `IsReadReady`, `IsWriteReady`, `SetSourceURL` | Gap as operations on a native `StreamMemory` object. Document and stylesheet APIs accept managed streams or memory and can associate a source URL, but do not expose this native buffer, its mutation methods or raw pointer. |

## StringUtilities.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StringUtilities.h). These free functions and helper types are not a managed `RmlUi` utility API. .NET string and encoding methods are alternatives with their own semantics, not guaranteed native equivalents.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `CreateString`, `FormatString`, `ExpandString`, `JoinString`, `ToLower`, `ToUpper`, `EncodeRml`, `DecodeRml`, `Replace`, `IsWhitespace`, `StripWhitespace`, `TrimTrailingDotZeros`, `StartsWith`, `EndsWith`, `StringCompareCaseInsensitive` | Gap for direct native utility calls. Overloads, quote rules and byte-oriented behavior are not mapped. |
| `ToCharacter`, `BytesUTF8`, `ToUTF8`, `LengthUTF8`, `SeekForwardUTF8`, `SeekBackwardUTF8`, `ConvertCharacterOffsetToByteOffset`, `ConvertByteOffsetToCharacterOffset` | Gap for direct native UTF-8 conversion and pointer-walking helpers. Native selection APIs use their documented character offsets. |
| `begin`, `end`, `empty`, `size`, `get`, `offset` | Gap for native `StringView` and `StringIteratorU8` methods. Constructors, conversion and iterator operators are not listed. |

## URL.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/URL.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `SetURL`, `GetProtocol`, `GetLogin`, `GetPassword`, `GetHost`, `GetPort`, `GetPath`, `GetFileName`, `GetExtension`, `GetParameters`, `GetPathedFileName` | Partial through `RmlUi.TryParseUrl`. It parses a fresh native URL and copies its components, normalized asset path, and decoded parameters into an owned `RmlUrl` snapshot. |
| `GetURL`, `SetProtocol`, `SetLogin`, `SetPassword`, `SetHost`, `SetPort`, `SetPath`, `PrefixPath`, `SetFileName`, `SetExtension`, `SetParameter`, `SetParameters`, `ClearParameters` | Gap for native reserialization and mutation. The snapshot keeps the original input in `Original`. |
| `GetQueryString`, `UrlEncode`, `UrlDecode` | Partial through `QueryString`, `EncodeQueryComponent` and `TryDecodeQueryComponent`. These managed helpers percent-encode UTF-8 bytes and reject malformed sequences. Query serialization uses ordinal key order. |

`TryParseUrl` recognizes slash-separated relative paths and supported absolute resource URLs. Absolute URLs use a scheme and `://`, an optional decimal port in the native integer range, and escaped at signs outside the authority. Use the native resource spelling `file:///C|/views/main.rml` for a Windows drive in a URL. General URI features such as IPv6 authorities and fragments are outside this parser's scope. Malformed query entries and embedded null input are rejected before native parsing. Decoded query text must be valid UTF-8. These APIs follow RmlUi resource path semantics, including its `../` normalization and last-value handling for repeated query keys.

## Utilities.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Utilities.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `HashCombine` | Gap for the native template hash-combination helper. The `DependentFalse` variable template is also not a managed API. |

## XMLNodeHandler.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/XMLNodeHandler.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `ElementStart`, `ElementEnd`, `ElementData` | Gap for custom native XML node handler implementations and parser callback objects. |

## XMLParser.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/XMLParser.h). Inherited parser declarations are listed under `BaseXMLParser.h`.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `RegisterPersistentCDATATag`, `RegisterNodeHandler`, `GetNodeHandler`, `ReleaseHandlers` | Gap for global native parser handler registration and lifecycle control. |
| `GetDocumentHeader`, `PushHandler`, `PushDefaultHandler`, `GetParseFrame`, `GetSourceURL`, `HandleData` | Gap for parser internals and callbacks. `RmlDocument.SourceUrl` exposes a document source string, not an active parser's URL object. |

The public `ParseFrame` struct contains tag, element and handler pointers; no managed parse-frame equivalent is exposed. Protected `HandleElementStart` and `HandleElementEnd` overrides are not independent public subclass hooks here.

## ../Lottie/ElementLottie.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lottie/ElementLottie.h) and [optional extensions](extensions.md).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetIntrinsicDimensions` | Partial through `RmlElement.TryGetIntrinsicDimensions` on a Lottie element. It returns managed values rather than native output references. |
| `EnsureSourceLoaded` | Gap as a direct managed method. `WithLottie` enables upstream Lottie elements and source loading occurs through their normal lifecycle. |

## ../Lua/IncludeLua.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/IncludeLua.h). This header includes the Lua C headers with conditional C linkage. It declares no independent RmlUi functions. The optional managed packages do not expose those headers as a general Lua C API.

## ../Lua/Interpreter.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/Interpreter.h) and [Lua guide](lua.md).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `DoString`, `LoadFile` | Partial as `ui.ExecuteLua` and `ui.ExecuteLuaFile` from a Lua package. Managed execution reports failures as exceptions and requires an enabled Lua session. |
| `GetLuaState`, `LoadString`, `BeginCall`, `ExecuteCall`, `EndCall` | Gap for direct access to the plugin interpreter's native state, compile-only stack operations and call stack helpers. `RmlLuaState.Create` can create a package-owned state for `WithLua(state)` but is not a general managed stack API. |

## ../Lua/Lua.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/Lua.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Initialise` | Partial through `RmlUiBuilder.WithLua()` and `WithLua(RmlLuaState)`. The state overload accepts a state created by the selected managed package, not an arbitrary native `lua_State*`. |

## ../Lua/LuaType.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/LuaType.h). These native templates and macros support exposing C++ types to Lua; there is no equivalent general managed type-registration API.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetMethodTable`, `GetAttrTable`, `SetAttrTable`, `GetTClassName`, `ExtraInit` | Gap for native template specializations and registration tables. |
| `Register`, `push`, `check`, `thunk`, `tostring`, `gc_T`, `tostring_T`, `eq_T`, `index`, `newindex`, `_regfunctions` | Gap for `LuaType<T>` userdata registration, stack and metamethod helpers. Names include the separate `LuaTypeImpl` `index` and `newindex` functions. |

`RegType` carries a name and native function pointer. `RMLUI_LUAMETHOD`, `RMLUI_LUAGETTER`, `RMLUI_LUASETTER`, `RMLUI_CHECK_BOOL`, `RMLUI_CHECK_OBJ`, `RMLUI_LUATYPE_DEFINE`, and `RMLUI_LUATYPE_DECLARE` are native macros, not managed APIs.

## ../Lua/LuaType.inl

[Pinned file](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/LuaType.inl). This inline file defines the `LuaType<T>` methods declared in `LuaType.h` rather than a separate managed API.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Register`, `push`, `check`, `thunk`, `tostring`, `gc_T`, `tostring_T`, `eq_T`, `index`, `newindex`, `_regfunctions` | Gap for the corresponding native template implementations and Lua userdata stack operations. |

## ../Lua/Utilities.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/Utilities.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `PushVariant`, `GetVariant`, `PushIndex`, `GetIndex` | Gap for native Lua stack conversions and index helpers. |
| `CastFromElementTo`, `AddTypeToElementAsTable` | Gap for native template helpers registering element casts in Lua. |
| `lua_absindex`, `lua_len`, `luaL_len` | Gap for the conditional Lua 5.1 compatibility helpers. Their existence depends on the native Lua version. |

## ../SVG/ElementSVG.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/SVG/ElementSVG.h) and [optional extensions](extensions.md).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetIntrinsicDimensions` | Partial through `RmlElement.TryGetIntrinsicDimensions` on an SVG element. |
| `EnsureSourceLoaded` | Gap as a direct managed call. `WithSvg` enables upstream SVG support and source loading occurs through the element lifecycle. |
| `GetInnerRML`, `SetInnerRML` | Partial through `RmlElement.InnerRml` and `SetInnerRml`, with SVG-specific native behavior for inline and file-sourced data. |
