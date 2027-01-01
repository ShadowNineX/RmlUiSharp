using System.Numerics;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Decodes a value converted by RmlUi to its registered scalar representation.</summary>
/// <param name="value">The normalized scalar value from RmlUi.</param>
/// <param name="result">The managed value to assign when the conversion succeeds.</param>
/// <returns>True to apply the assignment, false to reject it.</returns>
public delegate bool RmlTryDecodeScalar<T, TValue>(TValue value, out T result);

/// <summary>Computes a replacement from the current managed scalar and a normalized RmlUi assignment.</summary>
/// <param name="current">The current managed value at the bound address.</param>
/// <param name="value">The normalized scalar value from RmlUi.</param>
/// <param name="result">The replacement to apply when the update succeeds.</param>
/// <returns>True to apply the replacement, false to reject the assignment.</returns>
public delegate bool RmlTryUpdateScalar<T, TValue>(T current, TValue value, out T result);

/// <summary>Describes a managed scalar registered in the native context.</summary>
/// <param name="ManagedType">The registered CLR type.</param>
/// <param name="Representation">The CLR type of the corresponding RmlUi variant.</param>
/// <param name="CanDecode">Whether the definition accepts assignments for writable bindings.</param>
public sealed record RmlDataScalarDefinition(Type ManagedType, Type Representation, bool CanDecode);

internal delegate bool RegisteredScalarDecoder<T>(object? value, Func<T> current, Func<T, bool> apply);

internal sealed record RegisteredScalar<T>(long Token, Func<T, object> Encode, RegisteredScalarDecoder<T>? Decode,
    Type Representation, bool ReadsCurrentOnWrite)
{
    internal bool TryDecode(object? value, Func<T> current, out T result)
    {
        T decoded = default!;
        bool accepted = Decode!(value, current, next =>
        {
            decoded = next;
            return true;
        });
        result = decoded;
        return accepted;
    }
}
internal sealed record RegisteredScalarSlot(Func<object?>? Get, Func<object?, bool>? Set);

public sealed partial class RmlDataModel
{
    private readonly List<long> _scalarSlots = [];

    /// <summary>Registers a custom scalar type in this model's native registry.</summary>
    /// <typeparam name="T">The managed scalar type.</typeparam>
    /// <typeparam name="TValue">The native representation. Use string, bool, int, uint, long, ulong, float, double,
    /// <see cref="Vector2"/>, <see cref="Vector3"/>, <see cref="Vector4"/>, <see cref="RmlColor"/> or <see cref="RmlColorF"/>.</typeparam>
    /// <param name="encode">Encodes a value on the UI thread.</param>
    /// <param name="decode">Decodes assignments on the UI thread, or null for a read-only type.</param>
    /// <returns>This data model.</returns>
    /// <remarks>Models using the same registry share the registration. Callbacks must avoid re-entering RmlUi.
    /// Numeric assignments reject overflow and nonfinite values. Vector and color assignments require the same native type.</remarks>
    public RmlDataModel RegisterScalar<T, TValue>(Func<T, TValue> encode, RmlTryDecodeScalar<T, TValue>? decode = null) =>
        RegisterScalarCore<T, TValue>(encode, decode is null ? null : (value, _, apply) =>
            value is TValue typed && decode(typed, out var result) && apply(result), readsCurrentOnWrite: false);

    /// <summary>Registers a custom scalar whose decoder computes a replacement from the value currently bound.</summary>
    /// <typeparam name="T">The managed scalar type.</typeparam>
    /// <typeparam name="TValue">The native representation supported by <see cref="RegisterScalar{T,TValue}"/>.</typeparam>
    /// <param name="encode">Encodes the managed scalar in its registered native representation.</param>
    /// <param name="update">Receives the current managed value and the checked native assignment.</param>
    /// <returns>This data model.</returns>
    /// <remarks>Supports writable standalone scalars, scalar list items, and scalar members of reference or value structures.
    /// Read the supplied value and return a replacement. Callbacks run on the session thread and must avoid RmlUi re-entry
    /// or mutating the bound value or collection.</remarks>
    public RmlDataModel RegisterScalarUpdate<T, TValue>(Func<T, TValue> encode, RmlTryUpdateScalar<T, TValue> update)
    {
        ArgumentNullException.ThrowIfNull(update);
        return RegisterScalarCore<T, TValue>(encode, (value, current, apply) =>
            value is TValue typed && update(current(), typed, out var result) && apply(result), readsCurrentOnWrite: true);
    }

    private RmlDataModel RegisterScalarCore<T, TValue>(Func<T, TValue> encode, RegisteredScalarDecoder<T>? decode,
        bool readsCurrentOnWrite)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(encode);
        int kind = ScalarRepresentation(typeof(TValue));
        var ui = _context.Ui;
        var token = ui.NextFunctionToken();
        var definition = new RegisteredScalar<T>(token, value => (object?)encode(value) ?? throw new InvalidOperationException("The scalar encoder returned null."),
            decode, typeof(TValue), readsCurrentOnWrite);
        if (!_registry.ScalarDefinitions.TryAdd(typeof(T), definition))
            throw new InvalidOperationException($"{typeof(T)} already has a registered scalar definition in this registry.");
        try { ui.Check(Native.ModelRegisterScalar(_id, token, kind, Callbacks.ReadScalarCallback, Callbacks.WriteScalarCallback)); }
        catch { _registry.ScalarDefinitions.Remove(typeof(T)); throw; }
        return this;
    }

    private static int ScalarRepresentation(Type type)
    {
        if (type == typeof(string)) return 's';
        if (type == typeof(bool)) return 'B';
        if (type == typeof(int)) return 'i';
        if (type == typeof(uint)) return 'u';
        if (type == typeof(long)) return 'I';
        if (type == typeof(ulong)) return 'U';
        if (type == typeof(float)) return 'f';
        if (type == typeof(double)) return 'd';
        if (type == typeof(Vector2)) return '2';
        if (type == typeof(Vector3)) return '3';
        if (type == typeof(Vector4)) return '4';
        if (type == typeof(RmlColor)) return 'h';
        if (type == typeof(RmlColorF)) return 'g';
        throw new NotSupportedException($"Unsupported scalar representation {type}.");
    }

    /// <summary>Binds a variable through a registered native scalar definition.</summary>
    /// <typeparam name="T">The managed type previously registered in this model's registry.</typeparam>
    /// <param name="name">The name to expose to RML.</param>
    /// <param name="get">Obtains the current value on the UI thread.</param>
    /// <param name="set">Applies accepted assignments, or null for a read-only binding.</param>
    /// <returns>This data model.</returns>
    public RmlDataModel BindScalar<T>(string name, Func<T> get, Action<T>? set = null)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(get);
        name = RmlUi.Name(name);
        if (!_registry.ScalarDefinitions.TryGetValue(typeof(T), out var registered))
            throw new InvalidOperationException($"No scalar definition for {typeof(T)} is registered in this registry.");
        var definition = (RegisteredScalar<T>)registered;
        if (set is not null && definition.Decode is null)
            throw new ArgumentException("The registered scalar definition is read-only.", nameof(set));

        bool Apply(T value)
        {
            set!(value);
            return true;
        }

        return BindScalarSlot(new(() => definition.Encode(get()), set is null ? null : value => definition.Decode!(value, get, Apply)),
            token => Native.ModelBindScalar(_id, name, definition.Token, token, set is not null));
    }

    /// <summary>Binds a computed scalar whose RmlUi variant type can change between reads.</summary>
    /// <param name="name">Name exposed to RML expressions.</param>
    /// <param name="get">Returns a supported variant, including null for an empty variant.</param>
    /// <param name="set">Receives the exact assigned variant as an owned value. Omit for read-only access.</param>
    /// <returns>This data model.</returns>
    /// <remarks>Supports Boolean, byte, sbyte, int, uint, long, ulong, float, double, string,
    /// <see cref="Vector2"/>, <see cref="Vector3"/>, <see cref="Vector4"/>, <see cref="RmlColor"/>,
    /// <see cref="RmlColorF"/>, <see cref="RmlColorStopList"/> and <see cref="RmlBoxShadowList"/>.
    /// Numbers must be finite and strings must contain valid Unicode without NUL. No scalar registration is needed.
    /// Delegates run synchronously on the session thread and must avoid re-entering RmlUi.
    /// Call <see cref="DirtyVariable"/> after changing the value outside this binding.</remarks>
    public RmlDataModel BindVariantFunc(string name, Func<object?> get, Action<object?>? set = null)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(get);
        object? Read()
        {
            var value = get();
            return value is string text ? RmlUi.Utf8Text(text) : value;
        }

        return BindVariantSlot(name, new(Read, set is null ? null : value =>
        {
            set(value);
            return true;
        }));
    }

    /// <summary>Binds a write-only scalar that receives the assigned RmlUi variant.</summary>
    /// <param name="name">Name exposed to RML expressions.</param>
    /// <param name="set">Receives the exact assigned variant, including null for an empty variant.</param>
    /// <returns>This data model.</returns>
    /// <remarks>Accepts the same values as <see cref="BindVariantFunc"/>. Reading the variable returns no value.
    /// The setter runs synchronously on the session thread and must avoid RmlUi re-entry.</remarks>
    public RmlDataModel BindVariantSetter(string name, Action<object?> set)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(set);
        return BindVariantSlot(name, new(null, value =>
        {
            set(value);
            return true;
        }));
    }

    private RmlDataModel BindVariantSlot(string name, RegisteredScalarSlot slot)
    {
        name = RmlUi.Utf8Text(RmlUi.Name(name));
        const int anyVariant = -1; // RegisteredScalarDefinition::any_variant
        return BindScalarSlot(slot, token => Native.ModelBindTypedFunc(_id, name, token, anyVariant,
            Callbacks.ReadScalarCallback, Callbacks.WriteScalarCallback, slot.Set is not null));
    }

    private RmlDataModel BindTypedFunc<T>(string name, Func<T> get, Action<T>? set)
    {
        return typeof(T).IsEnum ? BindEnumFunc(name, get, set) : BindTypedSlot(name, get, set is null ? null : value =>
        {
            set(value);
            return true;
        });
    }

    private RmlDataModel BindEnumFunc<T>(string name, Func<T> get, Action<T>? set)
    {
        var type = typeof(T);
        if (Enum.GetUnderlyingType(type) == typeof(ulong))
        {
            return BindTypedSlot(name, () => Convert.ToUInt64(get()), set is null ? null : value =>
            {
                set((T)Enum.ToObject(type, value));
                return true;
            });
        }

        return BindTypedSlot(name, () => Convert.ToInt64(get()), set is null ? null : value =>
        {
            if (!RmlVariant.TryConvert<T>(value, out var decoded)) return false;
            set(decoded);
            return true;
        });
    }

    private RmlDataModel BindTypedSlot<T>(string name, Func<T> get, Func<T, bool>? set)
    {
        int kind = ScalarRepresentation(typeof(T));
        return BindScalarSlot(new(() => get(), set is null ? null : value => value is T typed && set(typed)),
            token => Native.ModelBindTypedFunc(_id, name, token, kind,
                Callbacks.ReadScalarCallback, Callbacks.WriteScalarCallback, set is not null));
    }

    private RmlDataModel BindScalarSlot(RegisteredScalarSlot slot, Func<long, long> bind)
    {
        var ui = _context.Ui;
        long token = ui.NextFunctionToken();
        _scalarSlots.Add(token);
        try
        {
            ui.ScalarSlots.Add(token, slot);
            ui.Check(bind(token));
        }
        catch
        {
            _scalarSlots.RemoveAt(_scalarSlots.Count - 1);
            ui.ScalarSlots.Remove(token);
            throw;
        }
        return this;
    }

    private void DetachScalarSlots()
    {
        foreach (long token in _scalarSlots) _context.Ui.ScalarSlots.Remove(token);
        _scalarSlots.Clear();
    }
}

public sealed partial class RmlContext
{
    /// <summary>Gets the definition of a custom scalar in this context's default registry.</summary>
    /// <typeparam name="T">The managed type used when registering the scalar.</typeparam>
    /// <returns>An owned snapshot, or null when the default registry has no matching custom registration.</returns>
    public RmlDataScalarDefinition? GetRegisteredScalarDefinition<T>()
    {
        Guard();
        return DefaultDataRegistry.GetRegisteredScalarDefinition<T>();
    }
}

public sealed partial class RmlUi
{
    internal Dictionary<long, RegisteredScalarSlot> ScalarSlots { get; } = [];
}
