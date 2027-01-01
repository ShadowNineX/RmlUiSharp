# RmlUi 6.3 XML, utilities and optional extension inventory

This inventory compares the pinned headers with the managed surface. Available means a corresponding managed operation exists. Partial means an overload, signature, ownership or behavior differs. Gap means no public managed equivalent was found. These labels do not imply test coverage or complete behavioral parity. Constructors, destructors, operators, protected hooks and private members are outside the ordinary declaration-name check. Free functions, templates, macros and public structs are described manually where the line-based checker cannot reliably classify them.

## BaseXMLParser.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/BaseXMLParser.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `RegisterCDATATag`, `IsCDATATag`, `RegisterInnerXMLAttribute` | Available through `RmlXmlParser.RegisterCDataTag`, `IsCDataTag` and `RegisterInnerXmlAttribute`. Rules are applied to a fresh native base parser for each call. `RmlElement.InstanceElementStreamWithCData` adds per-call CDATA tags when appending actual DOM children with the native document parser. |
| `Parse` | Available through `RmlUi.CreateXmlParser().Parse`. It accepts a caller-owned UTF-8 stream, reads from its current position and invokes the visitor synchronously. RmlUi buffers the input before parsing. |
| `GetLineNumber`, `GetLineNumberOpenTag`, `HandleElementStart`, `HandleElementEnd`, `HandleData` | Available through owned event snapshots with `RmlXmlLocation`, tag attributes and `RmlXmlDataKind`. The parse result also includes the end location. |

```csharp
var parser = ui.CreateXmlParser().RegisterCDataTag("script").RegisterInnerXmlAttribute("data-raw");
var result = parser.Parse(stream, item =>
{
    if (item is RmlXmlElementStart tag)
        Console.WriteLine($"{tag.Location.LineNumber}: {tag.Name}");
}, "views/menu.rml");
```

Standalone parsing delivers RmlUi's native text, registered CDATA and raw inner-XML events, including its treatment of explicit `<![CDATA[...]]>` content as text. The visitor operates independently of DOM creation and asset loading. `IsComplete` checks the reported tag sequence. RmlUi follows its permissive markup rules and can stop after the first closed root. Native warnings still go to the session's log interface. Visitor failures stop parsing, surface as the original managed exception and leave the input stream open.

## ScriptInterface.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ScriptInterface.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetScriptObject` | Partial through `IRmlCustomElement.ScriptObject` and `RmlElement.GetScriptObject()`. The bridge snapshots a CLR reference at element creation and uses an opaque native marker for its lifetime. Built-in and unassociated elements return null. Native pointers and arbitrary script-interface implementations remain private. Lua userdata is configured separately through the interpreter. |

## StreamMemory.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StreamMemory.h) and [RmlMemoryStream](../src/RmlUiSharp/RmlMemoryStream.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Close`, `IsEOS`, `Length`, `Tell`, `Seek`, `Read`, `Peek`, `Write`, `Truncate`, `PushFront`, `PopFront`, `Erase`, `IsReadReady`, `IsWriteReady`, `SetSourceURL` | Available as managed memory stream equivalents. `Position` reports the offset, and `SourceUrl` sets metadata consumed by document and XML stream loaders. Read-only input is copied. Deque and range removal clamp the requested count and report bytes removed. Erasing preserves the numeric cursor while it remains in range and otherwise clamps it to the new end. |
| `RawStream` | Internal native pointer access. `RmlMemoryStream.ToArray` gives the caller an independent copy. |

## StringUtilities.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StringUtilities.h), [managed API](../src/RmlUiSharp/RmlStringUtilities.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `EncodeRml`, `DecodeRml` | Available through `RmlStringUtilities`, using the native named and numeric entity rules. Numeric escapes outside the Unicode scalar range are rejected before calling upstream. |
| Both `ExpandString` overloads | Available through `RmlStringUtilities.ExpandString`, returning a read-only list and using the selected native quote and whitespace behavior. Delimiters and custom quote characters use nonzero ASCII. |
| `JoinString` | Available as a managed equivalent for a fresh destination through `RmlStringUtilities.JoinString`. A NUL delimiter concatenates without a separator, and join has no quoting or escaping. |
| `ToLower`, `ToUpper`, `StringCompareCaseInsensitive` | Available through `ToLowerAscii`, `ToUpperAscii`, and `EqualsAsciiIgnoreCase`. RmlUi folds ASCII letters and compares the remaining UTF-8 bytes exactly. |
| `TrimTrailingDotZeros` | Available through `RmlStringUtilities.TrimTrailingDotZeros`. It accepts signed or unsigned fixed-point decimal text with a dot and at least one ASCII digit. It preserves the native result for omitted integer digits, including an empty result for `.000`. |
| `ConvertCharacterOffsetToByteOffset`, `ConvertByteOffsetToCharacterOffset` | Available through `GetUtf8ByteOffset` and `GetUnicodeScalarOffset` for valid Unicode and an in-range scalar boundary, including the end. Native clamping and offsets inside encoded scalars are outside the managed contract. |
| `SeekForwardUTF8`, `SeekBackwardUTF8` | Available through `SeekForwardUtf8` and `SeekBackwardUtf8`. They accept in-range UTF-8 offsets inside a scalar and move toward the corresponding boundary. A boundary, including the end, stays put. |
| `ToCharacter`, `BytesUTF8`, both `ToUTF8` overloads, `LengthUTF8` | Standard .NET equivalents for well-formed Unicode use `Rune.DecodeFromUtf8`, `Rune.Utf8SequenceLength`, and `Rune.EncodeToUtf8`. `RmlStringUtilities.TryGetUtf8ScalarCount` counts directly from a byte span and rejects malformed UTF-8. |
| `CreateString`, `FormatString` | Native-only C variadic formatting with C format specifiers and a native destination string. Use `string.Create`, interpolation, or `string.Format` with an explicit format provider for managed formatting. |
| Both `Replace` overloads, `StartsWith`, `EndsWith` | Standard .NET equivalents for valid managed text use ordinal `string.Replace`, `StartsWith`, and `EndsWith`. Native overloads and handling of arbitrary UTF-8 bytes remain unbound. |
| `IsWhitespace`, both `StripWhitespace` overloads | Available through `RmlStringUtilities.IsWhitespace` and the string and character span overloads of `StripWhitespace`. The pinned set is carriage return, line feed, space, and tab. Trimming preserves interior whitespace and embedded NUL. |
| `begin`, `end`, `empty`, `size`, `get`, `offset` | Borrowed C++ pointer and iterator methods remain internal. `ReadOnlySpan<byte>` covers byte slicing, length and emptiness. Managed byte indices and rune enumeration cover iterator position and movement. |

`StringView` construction from fixed C string arrays and `StringIteratorU8` pointer and sentinel operators remain native-only. The managed UTF-8 APIs use validated byte or scalar positions within caller-owned text.

## URL.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/URL.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `SetURL`, `GetProtocol`, `GetLogin`, `GetPassword`, `GetHost`, `GetPort`, `GetPath`, `GetFileName`, `GetExtension`, `GetParameters`, `GetPathedFileName` | Partial through `RmlUi.TryParseUrl`. It parses a fresh native URL and copies its components, normalized asset path, and decoded parameters into an owned `RmlUrl` snapshot. |
| `GetURL` | Available through `RmlUrl.Original` for the supplied spelling and `RmlUrlBuilder.ToUrlString()` for fresh serialization of edited components. |
| `SetProtocol`, `SetLogin`, `SetPassword`, `SetHost`, `SetPort` | Available through `RmlUrlBuilder.WithProtocol`, `WithCredentials`, `WithHost` and `WithPort`. `AsRelative` clears the authority. |
| `SetPath`, `PrefixPath`, `SetFileName`, `SetExtension` | Available through `RmlUrlBuilder.WithPath`, `PrefixPath`, `WithFileName` and `WithExtension`. |
| `SetParameter`, `SetParameters`, `ClearParameters` | Available through `RmlUrlBuilder.WithParameter`, `WithParameters` and `ClearParameters`. |
| `GetQueryString`, `UrlEncode`, `UrlDecode` | Partial through `QueryString`, `EncodeQueryComponent` and `TryDecodeQueryComponent`. These managed helpers percent-encode UTF-8 bytes and reject malformed sequences. Query serialization uses ordinal key order. |

`TryParseUrl` recognizes slash-separated relative paths and supported absolute resource URLs. Absolute URLs use a scheme and `://`, an optional decimal port in the native integer range, and escaped at signs outside the authority. Use the native resource spelling `file:///C|/views/main.rml` for a Windows drive in a URL. General URI features such as IPv6 authorities and fragments are outside this parser's scope. Malformed query entries and embedded null input are rejected before native parsing. Decoded query text must be valid UTF-8. These APIs follow RmlUi resource path semantics, including its `../` normalization and last-value handling for repeated query keys.

`RmlUrl.ToBuilder()` copies the parsed data without retaining engine pointers. `RmlUrlBuilder.Build(ui)` parses a freshly assembled URL using the native parser, including path normalization. Managed serialization rebuilds the query after every mutation, emits valid UTF-8 escapes in ordinal key order, and preserves explicit zero ports and hostless URL schemes. These choices avoid upstream `ClearParameters` leaving a cached query and upstream reconstruction dropping a zero port or hostless scheme.

## Utilities.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Utilities.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `HashCombine` | Native-only C++ template using `Rml::Hash<T>` and the caller's seed. `System.HashCode.Add` and `HashCode.Combine` serve the managed hash-composition use case with different hash values. `DependentFalse` is a C++ template diagnostic helper. |

## XMLNodeHandler.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/XMLNodeHandler.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `ElementStart`, `ElementEnd`, `ElementData` | Available through `RmlXmlNodeHandler` callbacks for registered custom tags. The start callback can create an element with the native factory or pass its contents through to the parent. `SelectElementTag` chooses a registered factory instancer by tag, such as `input`. `TransformElementAttributes` can supply typed attributes for that instantiation while the callbacks and tokenizer retain the original XML snapshot and parser decisions. The selected tag and parent frame must support ordinary XML element creation. The data callback can forward native handling or consume the reported data. Borrowed parser and element pointers and arbitrary handler-created elements stay native. |

## XMLParser.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/XMLParser.h). Inherited parser declarations are listed under `BaseXMLParser.h`.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `RegisterPersistentCDATATag` | Available through `RmlUi.RegisterPersistentXmlCDataTag` for subsequent native document parses. RmlUi clears the registry when the session shuts down. |
| `RegisterNodeHandler` | Available through `RmlUi.RegisterXmlNodeHandler` for unused custom tag names in subsequent native document parses. `RmlUi.ReplaceXmlNodeHandler` updates a managed tag's callbacks, parser context setting, configured child handler and selectors between parses. The prior registration stays active if replacement fails. Built-in markup and optional extension tags are protected. |
| `GetNodeHandler` | Available through `RmlUi.TryGetXmlNodeHandler` on a live session. It checks the explicit native registry using the same case folding as registration and returns the current managed callbacks when present. A built-in registration succeeds with null callbacks. An unregistered tag returns false, even though a document parser can use its default or inherited handler. |
| `ReleaseHandlers` | Automatic at session shutdown. Use `TryUnregisterXmlNodeHandler` between parses to release one managed registration while preserving native handlers and persistent CDATA settings. Another handler's configured child-handler dependency rejects removal. |
| `GetSourceURL`, `HandleData` | Partial through source and data snapshots in `RmlXmlNodeHandler` callbacks and the standalone `RmlXmlParser.Parse` visitor. `RmlDocument.SourceUrl` also exposes the loaded document's source string. |
| `GetDocumentHeader`, `GetParseFrame` | Available as owned snapshots via `RmlXmlNodeHandler.IncludeParserContext` and the callback event's `ParserContext`. The start and end events observe the parent frame. A data event observes its own frame, whose element can differ from its tag after `UseParent`. The header includes its accumulated title, template link order, and inline or resolved linked resources with native source lines. `RmlUi.ParseDocumentHeader` also captures native head data directly from a stream without loading a document. |
| `PushHandler`, `PushDefaultHandler` | Partial through `RmlXmlNodeHandler.ChildHandler` and `SelectChildHandler`. Select a registered managed tag or the native default for each opening node. A custom group directly inside the document head can return `UseParent` and select `RmlXmlChildHandlerSelection.UseHead` to collect nested titles, links, styles and scripts. A custom group directly inside a native textarea can return `UseParent` and select `RmlXmlChildHandlerSelection.UseTextArea` so text in its inherited child nodes sets the native translated form value. The group's own data still goes through its managed node handler. Explicit descendant handlers retain priority. The parser restores the parent frame on closing a child. Other built-in handler pushes and out-of-callback stack mutation remain private. |

The `RmlXmlParseFrameSnapshot` copies the frame tag, element tag and ID, and handler availability. The parser, element and handler pointers stay in Core. `RmlXmlDocumentHeaderSnapshot` describes what that parser has accumulated at the callback, including resources with paths already resolved by native header parsing. The writable document header API accepts authoring input separately. Protected `HandleElementStart` and `HandleElementEnd` overrides remain outside the public managed callback surface.

## ../Lottie/ElementLottie.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lottie/ElementLottie.h) and [optional extensions](extensions.md).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetIntrinsicDimensions` | Partial through `RmlElement.TryGetIntrinsicDimensions` on a Lottie element. It returns managed values rather than native output references. |
| `EnsureSourceLoaded` | Available through `EnsureLottieSourceLoaded()` and `TryEnsureLottieSourceLoaded()` in `RmlUiSharp.Lottie` on a Lottie element attached to a live document. The optional module performs the native type check and uses the session file interface. |

## ../Lua/IncludeLua.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/IncludeLua.h). This header includes the Lua C headers with conditional C linkage. It declares no independent RmlUi functions. The optional managed packages do not expose those headers as a general Lua C API.

## ../Lua/Interpreter.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/Interpreter.h) and [Lua guide](lua.md).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `DoString`, `LoadFile` | Available through `TryExecuteLua` and `TryExecuteLuaFile` for the native Boolean result or `ExecuteLua` and `ExecuteLuaFile` for exception-based handling. The session must have Lua enabled. Managed callback exceptions propagate through both paths. |
| `GetLuaState` | Partial through `RmlUi.GetLuaState()`. The session-scoped view exposes main-stack depth and SafeHandle-protected identity comparison with a host-owned state. The raw interpreter pointer remains private. |
| `LoadString`, `BeginCall`, `ExecuteCall`, `EndCall` | Partial through `CompileLua`, `CaptureLuaFunction` and their typed `Invoke` methods. Both owners retain one session-scoped function. Calls copy supported scalars, vectors and colors as arguments and fixed-count results and restore the stack on success or error. Raw registry references and direct stack manipulation remain unavailable. |

## ../Lua/Lua.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/Lua.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Initialise` | Partial through `RmlUiBuilder.WithLua()` and `WithLua(RmlLuaState)`. The state overload accepts a state created by the selected managed package, not an arbitrary native `lua_State*`. |

## ../Lua/LuaType.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/LuaType.h). `BindLuaObject` exposes a managed instance as Lua userdata with only the methods and properties declared in its `RmlLuaObject<T>` schema. The templates and macros for defining native prototype and metatable registration through `LuaType<T>` remain C++ extension points.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetMethodTable`, `GetAttrTable`, `SetAttrTable` | Partial through `RmlLuaObject<T>.Method` and `Property`. These define explicit managed members on host userdata. Methods and getters can return scalars or owned copies of vectors and colors. Method arguments and setter inputs accept scalars and, with `AllowVectorAndColorArguments`, checked copies of owned `Vector2f`, `Vector2i`, `Colourb` and `Colourf` userdata. Lua registration tables and native specialization remain private. |
| `GetTClassName`, `ExtraInit` | Partial. The Lua packages register RmlUi's built-in classes under their native names and initialize inherited members. Managed objects use an explicit property and method schema. Native C++ template specialization remains a native extension point. |
| `Register`, `push`, `check`, `thunk`, `tostring`, `gc_T`, `tostring_T`, `eq_T`, `index`, `newindex`, `_regfunctions` | Partial through `BindLuaObject` and `RmlLuaObject<T>`. Each userdata has its own registered members, method receivers and cleanup at collection or shutdown. Two bindings that opt into `UseReferenceEquality()` compare by managed reference. Other bindings use Lua userdata identity. Native template types, custom inheritance, direct stack access, Lua constructor functions and raw C callbacks remain open. |

`RegType` carries a name and native function pointer. `RMLUI_LUAMETHOD`, `RMLUI_LUAGETTER`, `RMLUI_LUASETTER`, `RMLUI_CHECK_BOOL`, `RMLUI_CHECK_OBJ`, `RMLUI_LUATYPE_DEFINE`, and `RMLUI_LUATYPE_DECLARE` are native macros, not managed APIs.

## ../Lua/LuaType.inl

[Pinned file](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/LuaType.inl). This inline file defines the `LuaType<T>` methods declared in `LuaType.h` rather than a separate managed API.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Register`, `push`, `check`, `thunk`, `tostring`, `gc_T`, `tostring_T`, `eq_T`, `index`, `newindex`, `_regfunctions` | Partial through the managed userdata feature above. Native template implementation details and stack positions remain unavailable. |

## ../Lua/Utilities.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/Utilities.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `PushVariant`, `GetVariant` | Partial through session `SetLuaGlobalVariant` and `GetLuaGlobalVariant`. Both copy scalars and restore the stack. The bridge copies live owned `Vector2f`, `Vector2i`, `Colourb` and `Colourf` as `Vector2`, `(int X, int Y)`, `RmlColor` and `RmlColorF`. The separate managed helper `GetLuaGlobalScalar` retains embedded NULs and integer tags and rejects userdata. Native pointers and raw stack positions remain private. |
| `PushIndex`, `GetIndex` | Partial through session `SetLuaGlobalIndex` and `GetLuaGlobalIndex`. These methods apply the native one-based conversion to named globals with checked integer ranges. Raw stack positions remain private. |
| `CastFromElementTo`, `AddTypeToElementAsTable` | Partial through the pinned Lua plugin's `Element.As` table for built-in types. Casts check native lifetime and type and return `nil` for a live element of a different type. Native template instantiations for custom types remain private. |
| `lua_absindex`, `lua_len`, `luaL_len` | Partial through `GetLuaGlobalLength`. It evaluates one named global through the pinned 5.1 compatibility helpers or the selected newer interpreter and restores the stack on success or error. Raw stack operations remain private. |

## ../SVG/ElementSVG.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/SVG/ElementSVG.h) and [optional extensions](extensions.md).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetIntrinsicDimensions` | Partial through `RmlElement.TryGetIntrinsicDimensions` on an SVG element. |
| `EnsureSourceLoaded` | Available through `EnsureSvgSourceLoaded()` and `TryEnsureSvgSourceLoaded()` in `RmlUiSharp.Svg` on an SVG element attached to a live document. External files use the session file interface and inline SVG follows the same native implementation. |
| `GetInnerRML`, `SetInnerRML` | Partial through `RmlElement.InnerRml` and `SetInnerRml`. The SVG package also exposes `TryGetInlineSvg` and `TrySetInlineSvg` on attached native SVG elements. They distinguish empty inline XML from the blank result and ignored writes of a file source. The getter returns owned text. |
