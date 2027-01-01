namespace RmlUiSharp;

/// <summary>Generates an RmlUi Lua schema from explicitly annotated members of a partial class.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class RmlLuaObjectAttribute : Attribute
{
    /// <summary>Also exposes annotated public instance members declared on base classes of this class.</summary>
    /// <remarks>The nearest annotated virtual override supplies the Lua name and settings. The default is false.</remarks>
    public bool IncludeInheritedMembers { get; set; }
}

/// <summary>Exposes a public instance property to RmlUi document scripts.</summary>
/// <param name="name">The Lua member name. Defaults to the property's lower snake case name.</param>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class RmlLuaPropertyAttribute(string? name = null) : Attribute
{
    /// <summary>Gets the explicit Lua member name, if supplied.</summary>
    public string? Name { get; } = name;

    /// <summary>Allows assignments from Lua through the property's public setter. Defaults to false.</summary>
    public bool Writable { get; set; }
}

/// <summary>Exposes a public instance method to RmlUi document scripts using Lua colon syntax.</summary>
/// <param name="name">The Lua member name. Defaults to the method's lower snake case name.</param>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class RmlLuaMethodAttribute(string? name = null) : Attribute
{
    /// <summary>Gets the explicit Lua member name, if supplied.</summary>
    public string? Name { get; } = name;
}

/// <summary>Provides the schema generated for a class marked with <see cref="RmlLuaObjectAttribute"/>.</summary>
/// <typeparam name="T">The type bound to RmlUi's Lua interpreter.</typeparam>
public interface IRmlLuaObject<T> where T : class
{
    /// <summary>Creates a schema for this type's annotated properties and methods.</summary>
    static abstract RmlLuaObject<T> CreateLuaSchema();
}

public static partial class LuaExtensions
{
    extension(RmlUi ui)
    {
        /// <summary>Binds an annotated object as a Lua global for this session's document scripts.</summary>
        /// <typeparam name="T">The partial class marked with <see cref="RmlLuaObjectAttribute"/>.</typeparam>
        /// <param name="name">The global name.</param>
        /// <param name="instance">The object retained while the Lua binding remains reachable.</param>
        /// <returns>This session.</returns>
        /// <remarks>Only annotated public instance members are exposed. Methods require exactly the declared
        /// arguments and return nil for void. Methods returning <see cref="RmlLuaResults"/> return the supplied sequence.
        /// Lua nil is accepted only for nullable inputs. The same lifetime,
        /// session thread and callback restrictions apply as for an explicit <see cref="RmlLuaObject{T}"/>.</remarks>
        public RmlUi BindLuaObject<T>(string name, T instance) where T : class, IRmlLuaObject<T>
        {
            EnsureLua(ui);
            ArgumentNullException.ThrowIfNull(instance);
            return ui.BindLuaObject(name, instance, T.CreateLuaSchema());
        }

        /// <summary>Publishes a zero-argument Lua function that creates a managed object for trusted scripts.</summary>
        /// <typeparam name="T">The type whose annotated members the resulting userdata exposes.</typeparam>
        /// <param name="name">The exact Lua global name.</param>
        /// <param name="create">The factory called on the session thread. Each call must return a non-null instance.</param>
        /// <returns>This session.</returns>
        /// <remarks>The callback cannot re-enter RmlUi. Lua retains each object while its userdata or a bound
        /// method is reachable. The session snapshots the schema at registration and releases all bindings on shutdown.</remarks>
        /// <exception cref="NotSupportedException">The loaded native Lua module predates typed factory support.</exception>
        public RmlUi BindLuaFactory<T>(string name, Func<T> create) where T : class, IRmlLuaObject<T>
        {
            EnsureLua(ui);
            ArgumentNullException.ThrowIfNull(create);
            LuaChunkInterop.BindHostFactory(ui, RmlUi.Utf8Name(name), create, T.CreateLuaSchema());
            return ui;
        }
    }
}
