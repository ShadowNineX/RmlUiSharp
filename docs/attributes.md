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

The generic getter uses RmlUi's native variant conversion and returns the supplied default when the attribute is absent or conversion fails. Native conversions have their own rules. For example, a floating-point value converted to an integer truncates, integer parsing can accept a numeric prefix, and invalid floating-point text converts to zero. Do not rely on the fallback as general input validation. The existing string getter remains available for string-oriented code.

Bulk input is validated before any attribute changes. Unsupported values raise `NotSupportedException`, and invalid names or embedded NUL characters raise an argument exception. Setting `id` or `class` follows RmlUi's normal element update behavior. As with other element operations, the owning document must be alive and calls must use its UI thread.
