# Element attributes

`RmlElement` can read and write typed native attributes as well as strings. Bulk updates merge with the existing attributes and invoke RmlUi's attribute-change handling. `GetAttributes` returns an independent read-only snapshot that remains unchanged after later edits.

Removing `lang` or `dir` clears the corresponding inline text property when its value comes from the attribute. The next context update reapplies the stylesheet or inherited language and direction for measurement and rendering. A malformed replacement can leave the last accepted attribute value active until the attribute is removed. Explicit inline values, including saved values reapplied through `SetStyle` or `SetStyles`, survive attribute removal.

```csharp
using System.Numerics;

element.SetAttribute("count", 3);
element.SetAttributes(new Dictionary<string, object?>
{
    ["enabled"] = true,
    ["position"] = new Vector2(12, 24),
    ["label"] = "Ready",
    ["optional"] = null
});

int count = element.GetAttribute("count", 0);
Vector2 position = element.GetAttribute("position", Vector2.Zero);
IReadOnlyDictionary<string, object?> snapshot = element.GetAttributes();
```

Supported values are `bool`, `byte`, `sbyte`, `int`, `long`, `uint`, `ulong`, `float`, `double`, `string`, `Vector2`, `Vector3`, `Vector4`, `RmlColor`, and `RmlColorF`. Bulk updates also accept `null` as a native empty value and accept `RmlColorStopList` and `RmlBoxShadowList`. Typed reads accept both decoration-list types. Typed scalar and vector setters use `SetAttribute<T>`, while strings continue to use the string overload. These value types are also supported in typed event parameter snapshots.

The generic getter uses RmlUi's variant conversion rules and returns the supplied default when the attribute is absent or conversion fails. Out-of-range numbers, nonfinite numeric and vector values, and rejected byte-color text use that default. Finite floating-point values truncate when read as integers, numeric text can contain a valid prefix, and floating-point text with no numeric prefix converts to zero. Read the original string when the application needs to validate its complete spelling.

Generic reads and writes also support C# enums. Writes store a signed 64-bit native variant and throw on overflow. Reads check the enum's underlying range, accept unnamed values, and return the original fallback when conversion fails. Bulk snapshots expose the stored integer.

Bulk input is validated before any attribute changes. Unsupported values raise `NotSupportedException`, and invalid names or embedded NUL characters raise an argument exception. Setting `id` or `class` follows RmlUi's normal element update behavior. An unpaired surrogate in either value raises `EncoderFallbackException` so it cannot collide with an identifier containing a literal replacement character. As with other element operations, the owning document must be alive and calls must use its UI thread.
