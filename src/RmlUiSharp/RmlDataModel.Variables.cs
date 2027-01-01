using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Describes how RmlUi exposes a data variable to expressions.</summary>
public enum RmlDataVariableKind
{
    /// <summary>A value read or written through a native variant.</summary>
    Scalar,
    /// <summary>A collection addressed by index.</summary>
    Array,
    /// <summary>A structure addressed by member name.</summary>
    Struct
}

/// <summary>An owned snapshot of a native variable definition.</summary>
/// <param name="Kind">The native classification of the variable.</param>
/// <param name="MemberNames">Member names reflected from a struct definition. Empty for other definitions.</param>
public sealed record RmlDataVariableDefinition(RmlDataVariableKind Kind, IReadOnlyList<string> MemberNames);

/// <summary>Addresses a variable in a model, including nested members and indexed children.</summary>
/// <remarks>The address is resolved each time you read or write. Replacing or resizing a collection can change
/// the value at that address or make it unavailable. Operations require a live model and its session thread.</remarks>
public sealed class RmlDataVariable
{
    internal enum Operation { Describe, Size, Get, Set, LuaRawLength }

    private readonly RmlDataModel _model;
    private readonly string _root;
    private readonly object?[] _path;

    internal RmlDataVariable(RmlDataModel model, string root, object?[] path) =>
        (_model, _root, _path) = (model, root, path);

    /// <summary>Returns a new address for the named child. Arrays also expose a read-only <c>size</c> child.</summary>
    /// <param name="name">The native member name.</param>
    public RmlDataVariable Member(string name) => new(_model, _root, [.. _path, RmlUi.Name(name)]);

    /// <summary>Returns a new address for a zero-based array index.</summary>
    public RmlDataVariable At(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return new(_model, _root, [.. _path, index]);
    }

    /// <summary>Reflects this variable's native definition, or returns null when the address is unavailable.</summary>
    public RmlDataVariableDefinition? GetDefinition()
    {
        var members = new List<string>();
        var transfer = new TransformTransfer(_path, value => members.Add((string)value!), trackDataVariableTextLoss: true);
        long result = _model.AccessVariable(_root, Operation.Describe, transfer);
        return result == 0 ? null : new((RmlDataVariableKind)(result - 1), members.AsReadOnly());
    }

    /// <summary>Reads the current size of an array, or returns null for an unavailable address or non-array.</summary>
    public int? GetArraySize()
    {
        long result = _model.AccessVariable(_root, Operation.Size, new(_path));
        return result == 0 ? null : checked((int)(result - 1));
    }

    /// <summary>Reads a scalar as an owned managed variant.</summary>
    /// <param name="value">The value returned by the native definition. A successful read may return null.</param>
    /// <returns>False for missing addresses, non-scalars, or a rejected read.</returns>
    /// <remarks>Standard numeric bindings use a native double. Registered scalar definitions can preserve a different variant type.</remarks>
    public bool TryGetValue(out object? value)
    {
        var transfer = new TransformTransfer(_path, trackDataVariableTextLoss: true);
        bool read = _model.AccessVariable(_root, Operation.Get, transfer) != 0;
        value = transfer.Result;
        return read;
    }

    /// <summary>Writes through the native scalar definition and marks the root dirty on success.</summary>
    /// <param name="value">A supported variant to pass to the definition for conversion.</param>
    /// <returns>False for a missing address, read-only or nonscalar variable, or a rejected native conversion.</returns>
    /// <remarks>Managed writes with malformed member names return false.
    /// Exceptions from managed conversions and setters propagate to the caller.</remarks>
    public bool TrySetValue(object? value) =>
        WriteSucceeded(_model.AccessVariable(_root, Operation.Set, new([.. _path, value], trackDataVariableTextLoss: true)));

    internal static bool WriteSucceeded(long result) => result == 2
        ? throw new System.Text.EncoderFallbackException("A Lua data variable address or value contains invalid UTF-16.")
        : result != 0;
}

public sealed partial class RmlDataModel
{
    /// <summary>Returns a read-only snapshot of bound root variable names and their native kinds.</summary>
    /// <remarks>The snapshot does not evaluate variable getters. Event callbacks are separate from variables.</remarks>
    public IReadOnlyDictionary<string, RmlDataVariableKind> GetVariableKinds()
    {
        Guard();
        return Callbacks.DataVariableKindsSnapshot(_context.Ui, _id);
    }

    /// <summary>Creates an address for a model variable. Resolve its current shape or value through the returned view.</summary>
    /// <param name="name">The root variable name as registered in this model.</param>
    public RmlDataVariable Variable(string name)
    {
        Guard();
        return new(this, RmlUi.Name(name), []);
    }

    internal long AccessVariable(string root, RmlDataVariable.Operation operation, TransformTransfer transfer)
    {
        Guard();
        ApplyNotifications();
        using var handle = new GCHandle<TransformTransfer>(transfer);
        return _context.Ui.Check(Native.ModelAccessVariable(_id, root, operation,
            (nuint)GCHandle<TransformTransfer>.ToIntPtr(handle), Callbacks.ReadTransformArgumentsCallback,
            Callbacks.WriteTransformResultCallback));
    }
}
