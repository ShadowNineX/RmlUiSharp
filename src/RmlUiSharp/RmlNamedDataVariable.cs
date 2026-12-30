namespace RmlUiSharp;

/// <summary>Addresses a variable in the current model registered under a specific context and name.</summary>
/// <remarks>Each operation resolves the model again. Use this address on the owning context's session thread.</remarks>
public sealed class RmlNamedDataVariable
{
    private readonly RmlReadOnlyDataVariable _address;

    internal RmlNamedDataVariable(RmlReadOnlyDataVariable address) => _address = address;

    /// <summary>Returns a new address for a structure member, a Lua table key, or an array's read-only size member.</summary>
    public RmlNamedDataVariable Member(string name) => new(_address.Member(name));

    /// <summary>Returns a new address for a zero-based index of a native array or Lua table.</summary>
    public RmlNamedDataVariable At(int index) => new(_address.At(index));

    /// <summary>Returns an owned snapshot of the current definition, or null when the address is absent.</summary>
    public RmlDataVariableDefinition? GetDefinition() => _address.GetDefinition();

    /// <summary>Returns the current size of an array, or null for a missing address or another variable kind.</summary>
    public int? GetArraySize() => _address.GetArraySize();

    /// <summary>Returns the raw sequence length of the Lua table behind a native model proxy.</summary>
    /// <returns>Null for a missing address, a nonproxy value, or a length outside the supported range.</returns>
    public int? GetLuaTableRawLength() => _address.GetLuaTableRawLength();

    /// <summary>Reads the current scalar as an owned managed variant.</summary>
    /// <returns>False for missing addresses, nonscalars, or a rejected native read.</returns>
    public bool TryGetValue(out object? value) => _address.TryGetValue(out value);

    /// <summary>Copies an existing raw Lua scalar into a slot owned by the addressed model root.</summary>
    /// <returns>True when the leaf is a materialized Boolean, number or string after the operation.</returns>
    /// <remarks>Each ancestor must already be a materialized table proxy owned by this root. An existing scalar
    /// slot succeeds immediately. Missing keys and slots containing nil are rejected. This operation preserves
    /// the backing table and dirty state, and runs without Lua metamethods or debug hooks. Call it outside Lua callbacks.
    /// Use <see cref="TrySetValue"/> to assign to the resulting slot.</remarks>
    public bool TryMaterializeLuaScalar() => _address.TryMaterializeLuaScalar();

    /// <summary>Writes through the current native definition and dirties the root on success.</summary>
    /// <param name="value">A supported managed variant to pass to the definition.</param>
    /// <returns>False if the address is missing, read-only, or the definition rejects this write.</returns>
    /// <remarks>Managed models use their ordinary binding conversions. Lua models accept Boolean, string, int,
    /// and finite float or double inputs for existing Boolean, string or number variables. A Lua proxy child
    /// must already have a slot in the addressed model root. A raw read through this address does not create that slot.</remarks>
    /// <exception cref="NotSupportedException">The CLR type of the input has no RmlUi variant representation.</exception>
    /// <exception cref="System.Text.EncoderFallbackException">The input for a Lua string assignment contains invalid UTF-16.</exception>
    public bool TrySetValue(object? value) => _address.TrySetValue(value);
}
