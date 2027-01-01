using System.Collections.Concurrent;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace RmlUiSharp;

/// <summary>Registers statically typed bindings emitted by the RmlUiSharp source generator.</summary>
/// <remarks>Generated registrations contain no model instances and are reused by all contexts. Applications normally
/// use <see cref="RmlBindAttribute"/> rather than calling this API directly.</remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class RmlGeneratedBindings
{
    // A collectible plugin model type and its generated delegates can be collected together.
    private static readonly ConditionalWeakTable<Type, ConcurrentDictionary<string, Func<object, string, RmlProperty>>> Bindings = new();

    /// <summary>Registers a generated object property schema.</summary>
    public static void RegisterStructure<TOwner, TChild>(string member, Func<TOwner, TChild> get,
        Action<RmlStructure<TChild>> configure) where TOwner : class where TChild : class
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(configure);
        Register<TOwner>(member, (owner, name) => RmlProperty.FromStructure(name, member, () => get(owner), configure));
    }

    /// <summary>Registers a generated collection property schema.</summary>
    public static void RegisterCollection<TOwner, TChild>(string member, Func<TOwner, IReadOnlyList<TChild>?> get,
        Action<RmlStructure<TChild>> configure) where TOwner : class where TChild : class
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(configure);
        Register<TOwner>(member, (owner, name) => RmlProperty.FromStructures(name, member, () => get(owner), configure));
    }

    /// <summary>Registers a generated collection property schema for value-type items.</summary>
    public static void RegisterValueCollection<TOwner, TChild>(string member, Func<TOwner, IReadOnlyList<TChild>?> get,
        Action<RmlValueStructure<TChild>> configure) where TOwner : class where TChild : struct
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(configure);
        Register<TOwner>(member, (owner, name) => RmlProperty.FromValueStructures(name, member, () => get(owner), configure));
    }

    private static void Register<TOwner>(string member, Func<TOwner, string, RmlProperty> create) where TOwner : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(member);
        var bindings = Bindings.GetValue(typeof(TOwner), static _ => new(StringComparer.Ordinal));
        if (!bindings.TryAdd(member, (owner, name) => create((TOwner)owner, name)))
            throw new InvalidOperationException($"A generated binding for {typeof(TOwner).Name}.{member} is already registered.");
    }

    internal static RmlProperty? TryCreate(object source, PropertyInfo property, string name) =>
        Bindings.TryGetValue(property.DeclaringType!, out var bindings) && bindings.TryGetValue(property.Name, out var create)
            ? create(source, name) : null;
}
