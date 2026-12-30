using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>A read-only address for a live variable in a model named within an RmlUi context.</summary>
/// <remarks>Each read resolves the current model by name. Replacing a model can change the value at this address.
/// A disposed context invalidates all its addresses. Access belongs to the context's session thread.</remarks>
public sealed class RmlReadOnlyDataVariable
{
    private readonly RmlContext _context;
    private readonly string _modelName;
    private readonly string _root;
    private readonly object?[] _path;

    internal RmlReadOnlyDataVariable(RmlContext context, string modelName, string root, object?[] path) =>
        (_context, _modelName, _root, _path) = (context, modelName, root, path);

    /// <summary>Returns a new address for a named child of a structure or Lua table, or the size member of a native array.</summary>
    /// <param name="name">The exact native member name.</param>
    public RmlReadOnlyDataVariable Member(string name) =>
        new(_context, _modelName, _root, [.. _path, RmlUi.Utf8Text(RmlUi.Name(name), nameof(name))]);

    /// <summary>Returns a new address for a zero-based index of a native array or Lua table.</summary>
    /// <param name="index">The zero-based index.</param>
    public RmlReadOnlyDataVariable At(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return new(_context, _modelName, _root, [.. _path, index]);
    }

    /// <summary>Returns an owned snapshot of the current native definition, or null if the address is unavailable.</summary>
    public RmlDataVariableDefinition? GetDefinition()
    {
        var members = new List<string>();
        var transfer = new TransformTransfer(_path, value => members.Add((string)value!));
        long result = Inspect(RmlDataVariable.Operation.Describe, transfer);
        return result == 0 ? null : new((RmlDataVariableKind)(result - 1), members.AsReadOnly());
    }

    /// <summary>Returns the current size of a native array, or null if the address is unavailable or has another kind.</summary>
    public int? GetArraySize()
    {
        long result = Inspect(RmlDataVariable.Operation.Size, new(_path));
        return result == 0 ? null : checked((int)(result - 1));
    }

    /// <summary>Returns the raw sequence length of the Lua table behind a native model proxy.</summary>
    /// <returns>Null for a missing address, a nonproxy value, or a length outside the supported range.</returns>
    /// <remarks>Lua determines the boundary for sparse sequences. This operation ignores Lua length metamethods.
    /// Proxy assignments update separate slots and may leave the backing table's length unchanged.</remarks>
    public int? GetLuaTableRawLength()
    {
        long result = Inspect(RmlDataVariable.Operation.LuaRawLength, new(_path));
        return result == 0 ? null : checked((int)(result - 1));
    }

    /// <summary>Reads the current scalar value as an owned managed variant.</summary>
    /// <param name="value">The value returned by the native definition. A successful read may return null.</param>
    /// <returns>False if the model or address is absent, or the native definition rejects the read.</returns>
    /// <remarks>Lua table proxy definitions can yield an empty native variant. Paths through a Lua table can read
    /// existing Boolean, number and string leaves without invoking Lua metamethods.</remarks>
    public bool TryGetValue(out object? value)
    {
        var transfer = new TransformTransfer(_path);
        bool read = Inspect(RmlDataVariable.Operation.Get, transfer) != 0;
        value = transfer.Result;
        return read;
    }

    private long Inspect(RmlDataVariable.Operation operation, TransformTransfer transfer) =>
        _context.AccessNamedDataVariable(_modelName, _root, operation, transfer);

    internal bool TryMaterializeLuaScalar()
    {
        _context.Guard();
        using var handle = new GCHandle<TransformTransfer>(new(_path, trackDataVariableTextLoss: true));
        long result = _context.Ui.Check(Native.MaterializeNamedLuaDataVariable(_context.Name, _modelName, _root,
            (nuint)GCHandle<TransformTransfer>.ToIntPtr(handle), Callbacks.ReadTransformArgumentsCallback));
        return RmlDataVariable.WriteSucceeded(result);
    }

    internal bool TrySetValue(object? value) =>
        RmlDataVariable.WriteSucceeded(_context.AccessNamedDataVariable(_modelName, _root, RmlDataVariable.Operation.Set,
            new([.. _path, value], trackDataVariableTextLoss: true)));
}

public sealed partial class RmlContext
{
    /// <summary>Creates a read-only address for the variable of a named data model, including models created by extensions.</summary>
    /// <param name="modelName">The exact native model name, which can be empty for models created by an extension.</param>
    /// <param name="name">The exact native root variable name.</param>
    /// <returns>An address that resolves on each read and can refer to a model registered later.</returns>
    public RmlReadOnlyDataVariable GetDataModelVariable(string modelName, string name)
    {
        Guard();
        return new(this, RmlUi.Utf8Text(modelName), RmlUi.Utf8Text(RmlUi.Name(name), nameof(name)), []);
    }

    /// <summary>Creates a writable address for a variable of an explicitly named data model.</summary>
    /// <remarks>The address may resolve a replacement model with the same name. Only supported native definitions
    /// and variables with a writable binding accept assignments.</remarks>
    public RmlNamedDataVariable GetWritableDataModelVariable(string modelName, string name) =>
        new(GetDataModelVariable(modelName, name));

    /// <summary>Checks whether the named root variable is marked dirty in its current native model.</summary>
    /// <param name="modelName">The exact native model name, which can be empty for an extension model.</param>
    /// <param name="name">The exact native root variable name.</param>
    /// <returns>True when the native dirty bit is set. An absent model or root returns false.</returns>
    public bool IsDataModelVariableDirty(string modelName, string name) =>
        NamedDataVariableDirty(modelName, name, mark: false);

    /// <summary>Requests a refresh of the named root variable on the next context update.</summary>
    /// <param name="modelName">The exact native model name, which can be empty for an extension model.</param>
    /// <param name="name">The exact native root variable name.</param>
    /// <returns>True when a bound root was marked. An absent model or root returns false.</returns>
    public bool DirtyDataModelVariable(string modelName, string name) =>
        NamedDataVariableDirty(modelName, name, mark: true);

    private bool NamedDataVariableDirty(string modelName, string name, bool mark)
    {
        Guard();
        return Ui.Check(Native.NamedDataVariableDirty(Name, RmlUi.Utf8Text(modelName),
            RmlUi.Utf8Text(RmlUi.Name(name), nameof(name)), mark)) != 0;
    }

    internal long AccessNamedDataVariable(string modelName, string root, RmlDataVariable.Operation operation,
        TransformTransfer transfer)
    {
        Guard();
        if (_dataModels.TryGetValue(modelName, out var model))
            return model.AccessVariable(root, operation, transfer);

        using var handle = new GCHandle<TransformTransfer>(transfer);
        var source = (nuint)GCHandle<TransformTransfer>.ToIntPtr(handle);
        if (operation == RmlDataVariable.Operation.Set)
            return Ui.Check(Native.WriteNamedDataVariable(Name, modelName, root, source, Callbacks.ReadTransformArgumentsCallback));

        return Ui.Check(Native.InspectNamedDataVariable(Name, modelName, root, operation,
            source, Callbacks.ReadTransformArgumentsCallback, Callbacks.WriteTransformResultCallback));
    }
}
