# RmlUi 6.3 geometry and value API inventory

This inventory compares the pinned public headers and inline definitions with the current C# surface. **Available** means a corresponding managed value or operation exists; **Partial** means its representation, lifetime, supported types or behavior differs; **Gap** means no direct public managed binding was found. Standard .NET math types can be useful to applications but are not native RmlUi APIs and may differ in precision, storage, rounding or edge cases. Constructors, operators and template specializations are considered manually. They are not a claim that the declaration-name checker covers their semantics.

## Colour.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Colour.h) · [managed values](../src/RmlUiSharp/Rendering.cs).

`RmlColor` and `RmlColorF` provide four byte or floating-point channels. Native `Colour` is a template with arithmetic, pointer conversions and distinct straight/premultiplied types. The managed records do not encode that distinction in their type. `RmlVertex.Color` uses premultiplied channels, while attribute values and filter shadow colors use straight channels as documented.

| Byte conversion | Coverage |
| --- | --- |
| `ToPremultiplied` | Available through both `RmlColor` overloads. Opacity must be finite and in [0, 1]. Effective alpha retains its fractional part until each channel is truncated. |
| `ToNonPremultiplied` | Available through `RmlColor`. Zero alpha returns transparent black. Integer division can lose precision. |

[Conversion tests](../tests/RmlUiSharp.Tests/ColorConversionTests.cs) exercise both directions and fractional opacity.

## Colour.inl

The inline `Colour` constructors accept either individual channels or one grayscale value for all three RGB channels, with optional alpha. `RmlColor` and `RmlColorF` support both forms. The managed records have named components and record equality.

`RmlColorF` supports component-wise addition and subtraction, scalar multiplication and direct scalar division. Every operation includes alpha and preserves out-of-range channel values. C# compound assignment uses the same value operators, so `/=` divides each channel directly.

`RmlColor.AddWrapping` and `SubtractWrapping` perform modulo 256 arithmetic on all four byte channels. `MultiplyChecked` and `DivideChecked` truncate each channel toward zero and throw on nonfinite or unrepresentable results. Native in-place division multiplies by the reciprocal. Use `MultiplyChecked(1f / scalar)` to request that calculation. Native pointer conversions remain outside the managed API.

## Math.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Math.h) · [managed helpers](../src/RmlUiSharp/RmlMath.cs) · [behavior tests](../tests/RmlUiSharp.Tests/MathTests.cs).

| Upstream function or constant | Status and managed mapping |
| --- | --- |
| `RMLUI_PI` | Available through `RmlMath.Pi`. |
| `Max`, `Min`, `Clamp` | Available through same-named managed comparison templates, plus `Vector2` and `(int X, int Y)` specializations. Ordered comparisons preserve native operand selection for unordered values and reversed bounds. |
| `Lerp`, `RoundedLerp` | Partial. The weighted sum is available for `float`, `double`, `int`, floating-point vectors and `RmlColorF`. `RoundedLerp` interpolates premultiplied byte colors over weights in [0, 1]. Other C++ template instantiations and byte extrapolation remain outside the managed contract. |
| `IsCloseToZero`, `Absolute` | Available. Near-zero comparison uses the exclusive 0.0001 threshold. Integer absolute value throws when the magnitude is unrepresentable. |
| `Cos`, `ACos`, `Sin`, `ASin`, `Tan`, `ATan2`, `Exp`, `SquareRoot` | Available through managed single-precision math. Transcendental results use the platform runtime's precision. |
| `Log2`, `RadiansToDegrees`, `DegreesToRadians`, `NormaliseAngle` | Available. Integer logarithm returns zero for inputs less than two. Angle conversion and normalization use RmlUi's single-precision constants. |
| `Round`, `RoundUp`, `RoundDown`, `RoundToInteger`, `RoundUpToInteger`, `RoundDownToInteger`, `DecomposeFractionalIntegral` | Available. Floating-point nearest rounding uses floor of the value plus one half. Nearest integer conversion rounds halfway values away from zero and checks the result range. Decomposition returns signed fractional and integral parts. |
| `SnapToPixelGrid`, `ExpandToPixelGrid` | Available for the native line segment, position-and-size, and rectangle overloads. Managed methods return tuples or `RmlBounds`. Both algorithms determine size from the rounded edges. |
| `ToPowerOfTwo`, `HexToDecimal` | Available. Power-of-two rounding preserves zero and validates the range [0, 2³⁰]. Hex conversion returns minus one for non-ASCII hexadecimal digits and other characters. |
| `RandomReal`, `RandomInteger`, `RandomBool` | Available through the pinned native functions and their C runtime random sequence. The integer maximum is exclusive and must be positive. The real maximum is finite and nonnegative, and can be returned. |

## Matrix4.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Matrix4.h) · [managed helpers](../src/RmlUiSharp/RmlMatrix.cs) · [behavior tests](../tests/RmlUiSharp.Tests/MatrixTests.cs).

`RmlMatrix` produces single-precision `System.Numerics.Matrix4x4` values for the managed renderer and custom drawing APIs. A managed matrix row holds the corresponding mathematical column of the native matrix. A managed product `first * second` applies `first` and then `second` when used with `Vector4.Transform`.

| Upstream function | Status and managed mapping |
| --- | --- |
| `Diag` | Available through `CreateDiagonal`. |
| `ProjectOrtho`, `ProjectPerspective`, `Perspective` | Available through `CreateOrthographicOffCenter`, `CreatePerspectiveOffCenter` and `CreatePerspective`. Orthographic and frustum depth map to [−1, 1]. CSS perspective subtracts z divided by distance from w. |
| `Translate`, `TranslateX`, `TranslateY`, `TranslateZ` | Available through `CreateTranslation` and its axis-specific factories. |
| `Scale`, `ScaleX`, `ScaleY`, `ScaleZ` | Available through `CreateScale` and its axis-specific factories. |
| `Rotate`, `RotateX`, `RotateY`, `RotateZ` | Available through `CreateFromAxisAngle` and `CreateRotationX/Y/Z`. Angles are in radians. Axis-angle rotation preserves axis components below the native normalization threshold. |
| `Skew`, `SkewX`, `SkewY` | Available through `CreateSkew` and its axis-specific factories. Angles are in radians. |
| `Compose` | Available through `Compose` using component arguments or an `RmlDecomposedTransform` snapshot. It preserves the native translation accumulation, quaternion and shear coefficients. In 6.3, the xy step also reapplies the yz shear if the xz step was skipped. |
| `Transpose`, `Identity` | Partial through `Matrix4x4.Transpose` and `Matrix4x4.Identity`. These return owned values. |
| `Invert`, `Determinant` | Available through `RmlMatrix.TryInvert` and `RmlMatrix.GetDeterminant`, using the bundled column-major RmlUi build's single-precision cofactor order. A computed zero determinant leaves the input in the out result. |
| `FromRows`, `FromColumns`, `FromRowMajor`, `FromColumnMajor` | Available through the corresponding `RmlMatrix` factories. Their arguments use RmlUi's mathematical row and column order. The returned matrix uses the managed renderer layout. |
| `GetRow`, `SetRow`, `SetRows`, `GetColumn`, `SetColumn`, `SetColumns` | Available through `GetRow`, `GetColumn`, `WithRow`, `WithColumn`, `FromRows` and `FromColumns`. Reads return copies, and replacements return a new matrix in the managed renderer layout. |
| `data` | Partial. `CopyToRowMajor` and `CopyToColumnMajor` write into caller-owned storage in RmlUi order. Borrowed native storage views and raw pointers remain private. |

Generic component types, the row-major and column-major storage strategies, and the native access helpers `StrideVector`, `StrideAccess`, `ConstStrideVector`, `ConstStrideAccess`, `PackedVector`, `PackedAccess` and `ConstPackedAccess` remain outside the managed API.

## Matrix4.inl

The pinned inline definitions supply the factory and composition behavior above. Application arithmetic uses the managed matrix operators and `Vector4.Transform` with the row-vector convention. `RmlMatrix.Divide` divides each coefficient directly by the scalar, preserving floating-point division behavior at extreme values.

## NumericValue.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/NumericValue.h) · [RmlNumericValue](../src/RmlUiSharp/RmlStyleProperty.cs).

Available as the sequential immutable `RmlNumericValue` record with `Number` and `Unit`. Native `NumericValue` is mutable and also supplies comparison operators. `RmlElement.ResolveLength` and `RmlElement.ResolveNumericValue` use native resolution with validated finite values and single numeric units. The binding does not expose mutable native value storage.

[`RmlUi.FormatNumericValue`](../src/RmlUiSharp/RmlUi.NumericFormatting.cs) formats a finite number as an RmlUi property without a definition. It appends the native suffix to the formatted number. Number and Unknown leave the number unsuffixed. Other nonnumeric units and masks are invalid.

## Rectangle.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Rectangle.h) · [floating-point operations](../src/RmlUiSharp/RmlBounds.Rectangle.cs) · [integer operations](../src/RmlUiSharp/RmlClip.Rectangle.cs) · [behavior tests](../tests/RmlUiSharp.Tests/RectangleTests.cs).

| Upstream function | Status and managed mapping |
| --- | --- |
| `FromPosition`, `FromPositionSize`, `FromSize`, `FromCorners`, `MakeInvalid` | Available through both value types. Factories preserve corner order and use the pinned invalid sentinel. |
| `Position`, `Size`, `TopLeft`, `TopRight`, `BottomRight`, `BottomLeft`, `Center`, `Left`, `Right`, `Top`, `Bottom`, `Width`, `Height` | Available as properties. Integer midpoint division truncates toward zero. |
| `Extend`, `Translate`, `Join` | Available through immutable operations, including scalar, symmetric and asymmetric extension and both join overloads. |
| `Intersect`, `IntersectIfValid`, `Intersects`, `Contains`, `Valid` | Available through both types. The intersection clamps disjoint axes to zero extent at the greater starting edge. Conditional intersection returns the receiver if either operand is invalid. Opposing edge comparisons are strict, while point containment includes the boundary. Validity is exposed as `IsValid`. |

The managed values store a position and size. Native `p0` and `p1` fields remain represented by immutable corner properties. Factories and transforms check integer overflow and reject floating-point results when finite corners cannot be represented together with a finite size. Some wide floating-point rectangles therefore fit the native corner representation only. Explicit conversion from `RmlBounds` to `RmlClip` truncates each corner independently. Integer-to-float conversion rounds each corner to single precision before validating the bounds.

## TypeConverter.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/TypeConverter.h).

**Partial**

`RmlUi.FormatVariant(value)` uses the native `Convert` rules behind `ToString` on the session thread. No context or document is needed. It accepts Boolean, byte, ASCII sbyte (1–127), signed and unsigned 32-bit and 64-bit integers, finite float and double, strings, finite Vector2/3/4 and RmlColorF, RmlColor, RmlColorStopList and RmlBoxShadowList. It rejects null, embedded NUL, malformed UTF-16 and unsupported types. Typed `RmlElement.GetAttribute<T>` handles attribute conversion and fallback.

[`RmlUi.TryParseVariant<T>`](../src/RmlUiSharp/RmlUi.Variants.cs) uses native `FromString` conversion rules with checked numeric ranges for bool, byte, int, uint, long, ulong, float, double, Vector2/3/4 and RmlColorF. For RmlColor, it calls the native string-to-byte-color specialization, which shares RmlUi's RCSS parser. For example, `rgba(10,20,30,128)` and `#0a141e80` both produce straight-alpha RGBA8. RmlColorF uses comma-separated floating-point components. Failed conversions return false with a default result. Embedded NUL and malformed UTF-16 throw. The native char type represented by sbyte has no string parser.

## TypeConverter.inl

[Formatting tests](../tests/RmlUiSharp.Tests/VariantFormattingTests.cs) cover native `Convert` rules for decimal integers, Boolean 1/0, single-byte characters, three-decimal floating-point rounding with trailing zeros removed, comma-separated vectors and floating-point colors, and lowercase hex byte colors. List formatting uses native `ToString` for component values, including conversion from premultiplied color and omission of absent units. Arbitrary source and destination pairs, pointers and opaque resources remain outside this API.

[Parsing tests](../tests/RmlUiSharp.Tests/VariantParsingTests.cs) distinguish Boolean failure from a valid false value. Boolean input accepts 1, 0 and case-insensitive true or false without trimming. Floating-point conversion preserves RmlUi's numeric prefix and returns zero for nonnumeric text. Vectors and float colors use the same comma splitting and ignore extra fields. The bridge reads with `strtod` to distinguish overflow from finite underflow and to check magnitudes before converting to the requested precision.

Integer conversion reads a decimal prefix with optional leading whitespace and sign. It ignores suffixes and requires at least one digit. The bridge uses `strtoll` or `strtoull` in the same native locale to check bounds before narrowing. It avoids unrepresentable `sscanf` assignments and rejects negative nonzero values for unsigned destinations, including byte. Negative zero is accepted.

For `ui.TryParseVariant<YourEnum>(text, out var value)`, the native parser reads a signed 64-bit decimal prefix and C# checks that it fits the enum's underlying type. This matches the intermediate type used by `Variant::GetInto`. A number can produce an unnamed enum value. If the prefix is missing or the value is out of range, the method returns false with a default result.

## Variant.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Variant.h).

**Partial**

`RmlUi.FormatVariant` copies the input to a temporary native variant, calls `GetInto` with a string destination, and returns owned managed text. Attribute and event values, data transforms, named filter parameters and `RmlStyleProperty.Value` also use managed snapshots. `RmlVariant.TryConvert` supports the documented scalar and vector conversions, checks enum reads through the native signed 64-bit intermediate, and preserves exact decoration list types. Native variant storage and resource ownership remain internal.

`COLORSTOPLIST` and `BOXSHADOWLIST` round-trip as owned `RmlColorStopList` and `RmlBoxShadowList` values. They preserve native order, stored numeric units and premultiplied RGBA8. Empty lists remain typed empty lists. These values can be supplied to bulk `SetAttributes`, read via typed `GetAttribute`, passed in event and named filter dictionaries, and returned by data transforms. The lists remain readable after their source element or session is disposed. `RmlStyleColorStop` preserves an RCSS position and its unit. The renderer's `RmlColorStop` carries a resolved position. Other opaque variants, including engine-owned effect pointers, still appear as null in the shared variant snapshot path.

The native operations `Clear`, `GetType`, `Get` and `GetReference` act on the native variant container. Consumers read the CLR type or request a converted value from the owned snapshot.

`RmlVariant.ContentEquals` applies native `Variant::operator==` rules to owned null, Boolean, byte, sbyte, signed and unsigned 32-bit and 64-bit integers, float, double, valid UTF-8 strings without NUL, vectors, colors, color-stop lists and box-shadow lists. Storage types must match, even for equal numbers. Floating-point comparisons use IEEE equality, including in vectors, float colors and list components. Lists compare order, stored units, premultiplied RGBA8 and the box-shadow inset flag. The method is available without a session and leaves CLR equality and hashing intact. Transform, decorator, filter and font-effect snapshots lack the native pointer identity, and transition and animation snapshots lack native tween callback identity. These types are unsupported.

`TRANSITIONLIST` reads from authored `RmlStyleProperty.Value` return the same owned `RmlComputedTransitionList` snapshot type used for computed transitions. The snapshot keeps the mode, expanded property order, duration, negative or positive delay, reversal factor and canonical tween label. A native callback tween contributes only its label. Authored transition snapshots are read-only and do not supply a variant value for setters.

`ANIMATIONLIST` reads from authored `RmlStyleProperty.Value` return an owned read-only list of `RmlComputedAnimation` entries. The entries retain native name, source order, duration, signed delay, iteration count, alternate and paused flags, and the canonical tween label. The `none` declaration produces a typed empty list. These snapshots are for inspection. Animation declarations preserve native float rounding for valid iteration counts and reject non-finite or out-of-range counts before integer conversion.

`RmlUi.CreateTransitionProperty` constructs a session-owned native transition longhand from built-in tweens. Apply it with `SetStyle(RmlParsedProperty)` to retain the exact typed settings. `GetDefinitionValue()` uses the pinned native formatter, which omits negative delays and may not round-trip all-mode or mixed-curve settings. The typed snapshot retains those fields.

`RmlUi.CreateAnimationProperty` constructs an owned native animation longhand from built-in tweens and exact case-sensitive keyframe identifiers. Apply it with `SetStyle(RmlParsedProperty)` to retain the typed settings, including negative delays and integer iteration counts. An empty list constructs `animation: none`. Native text formatting is available through `GetDefinitionValue`; it omits negative delays and is intended for inspection.

## Variant.inl

`RmlUi.FormatVariant` exercises the inline `GetInto` dispatch for string output. `RmlVariant.TryConvert` uses the native enum representation for owned conversion. A boxed enum operand must fit in a signed 64-bit integer, and an enum result must also fit its underlying type. Managed snapshots replace direct access to template storage operations.

## Vector2.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Vector2.h).

**Partial**

`System.Numerics.Vector2` supplies floating-point coordinates in managed renderer, layout and effect APIs. [RmlMath](../src/RmlUiSharp/RmlMath.Vectors.cs) exposes `Magnitude`, `SquaredMagnitude`, `Normalize` (native `Normalise`), `Round`, `DotProduct` and `Rotate`. Normalization preserves vectors shorter than 0.0001. Floating-point rounding sends midpoint ties toward positive infinity. Integer tuples support the native integer operations with checked intermediates and checked rotation truncation. Arithmetic operators use the managed value type. Native pointer access and arbitrary C++ template types remain private.

## Vector2.inl

The inline definitions of `Magnitude`, `SquaredMagnitude`, `Normalise`, `Round`, `DotProduct` and `Rotate` supply the semantics for the managed operations above. The template operators and pointer conversions remain native.

## Vector3.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Vector3.h).

**Partial**

Managed variant snapshots can contain `System.Numerics.Vector3`. `RmlMath` exposes `Magnitude`, `SquaredMagnitude`, `Normalize` (native `Normalise`), `DotProduct` and `CrossProduct`, including checked integer counterparts for the native integer operations. Normalization preserves vectors shorter than 0.0001. Native pointer access and arbitrary C++ template types remain private.

## Vector3.inl

The inline definitions of `Magnitude`, `SquaredMagnitude`, `Normalise`, `DotProduct` and `CrossProduct` supply the semantics for the managed operations above. The template operators and pointer conversions remain native.

## Vector4.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Vector4.h).

**Partial**

Managed variant snapshots can contain `System.Numerics.Vector4`. `RmlMath` exposes `Magnitude`, `SquaredMagnitude`, `Normalize` (native `Normalise`), `DotProduct` and `PerspectiveDivide`. Normalization preserves vectors shorter than 0.0001. Perspective division divides X, Y and Z by W, with IEEE 754 semantics for floating-point values and checked division for integer tuples. Native pointer access and arbitrary C++ template types remain private.

## Vector4.inl

The inline definitions of `Magnitude`, `SquaredMagnitude`, `Normalise`, `DotProduct` and `PerspectiveDivide` supply the semantics for the managed operations above. The template operators and pointer conversions remain native.

## Vertex.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Vertex.h) · [RmlVertex](../src/RmlUiSharp/Rendering.cs).

Available as sequential `RmlVertex` with `Position`, premultiplied `Color` and `TexCoord`. The native struct has public fields and equality operators. The C# record is immutable and provides record equality. Renderer callbacks borrow vertex spans only for the duration of a call.

## Unit.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Unit.h) · [RmlUnit](../src/RmlUiSharp/RmlStyleProperty.cs).

**Available**

`RmlUi.FormatUnit(unit, fallback)` calls native `ToString` for the unit. It returns an empty suffix for Number even with a nonempty fallback. Unknown, masks and nonnumeric units return the fallback, which defaults to an empty string. [Formatting tests](../tests/RmlUiSharp.Tests/NumericFormattingTests.cs) cover all sixteen numeric units.

`RmlUnit` exposes the native individual unit bits and combined `Units` masks as a flags enum. C# `|` and `&` combine and intersect masks. `Any` tests whether a mask has a set bit. Authoring still requires a single numeric unit when supplying a value. Opaque style units can appear in property snapshots without exposing their underlying objects.

## TransformPrimitive.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/TransformPrimitive.h).

**Partial**

`RmlTransformBuilder` accepts authored primitive kinds and typed operands, including CSS-order 2D and 3D matrix entries. `AddMatrix` and `RmlElement.SetTransform` also accept the managed renderer's `Matrix4x4` layout. `RmlComputedStyle.Transform` captures the local primitive list with `RmlTransformPrimitiveKind` tags, operand units and `RmlDecomposedTransform` components. Authored snapshots can be copied into a builder. `IRmlRenderer.SetTransform` receives the resolved matrix for rendering. Animation-only decomposed matrices are read-only snapshots. The raw native union and templated constructors remain outside the managed authoring API.

Transform authoring rejects zero perspective depths and pixel depths whose reciprocal cannot fit in a float. When RmlUi resolves a `perspective()` depth from RCSS or relative authored units, a non-finite depth, zero depth, or unrepresentable reciprocal produces an identity primitive. The separate RCSS `perspective` property skips projection when its resolved perspective coefficients cannot be represented.

If the final transform overflows while combining primitives, applying the transform origin, or composing with an ancestor, RmlUi drops the local transform and retries with the inherited projection. If the inherited perspective also overflows when composed, RmlUi keeps a finite parent transform on its own when available.
