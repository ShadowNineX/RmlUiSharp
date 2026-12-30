using System.Numerics;
using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>A renderer filter name and its resolved parameters, chosen by a custom RCSS filter.</summary>
/// <param name="RendererName">Filter name passed to the renderer.</param>
/// <param name="Parameters">Built-in filter parameters used when <see cref="NamedParameters"/> is null.</param>
/// <remarks>The renderer must support the requested filter.</remarks>
public sealed record RmlCustomFilterPlan(string RendererName, RmlFilterParameters Parameters)
{
    /// <summary>Read-only parameters supplied by <see cref="FromParameters"/>, or null for a built-in parameter plan.</summary>
    public IReadOnlyDictionary<string, object?>? NamedParameters { get; private init; }

    /// <summary>Creates a filter plan with named values in RmlUi's native parameter dictionary.</summary>
    /// <param name="rendererName">Filter name passed to the renderer.</param>
    /// <param name="parameters">Named scalar, string, vector, color, decoration-list, or null values to copy.</param>
    /// <returns>A plan containing a read-only copy of the parameters.</returns>
    /// <remarks>Implement <see cref="IRmlFilterParameterRenderer"/> to receive the dictionary. Existing renderers receive the
    /// standard filter parameters derived from compatible <c>value</c>, <c>sigma</c>, <c>color</c>, and <c>offset</c> entries.
    /// Use a <see cref="RmlColor"/> for a named <c>drop-shadow</c> color. Invalid built-in parameters are rejected during compilation.</remarks>
    public static RmlCustomFilterPlan FromParameters(string rendererName, IReadOnlyDictionary<string, object?> parameters)
    {
        RmlUi.Name(rendererName);
        ArgumentNullException.ThrowIfNull(parameters);
        return new(rendererName, default) { NamedParameters = new Dictionary<string, object?>(parameters, StringComparer.Ordinal).AsReadOnly() };
    }
}

/// <summary>Additional ink overflow on the four sides of a filtered element, in pixels.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlFilterInsets(float Left, float Top, float Right, float Bottom)
{
    internal void Validate()
    {
        if (!float.IsFinite(Left) || !float.IsFinite(Top) || !float.IsFinite(Right) || !float.IsFinite(Bottom) ||
            Left < 0 || Top < 0 || Right < 0 || Bottom < 0)
            throw new ArgumentOutOfRangeException(nameof(RmlFilterInsets), "Overflow insets must be finite and non-negative.");
    }
}

/// <summary>Borrowed native context for resolving typed RCSS values against the filtered element.</summary>
// The borrowed native element and resolver cannot escape the synchronous ref-struct callback.
public readonly unsafe ref struct RmlFilterContext // sonda-ignore: cs/unsafe-code
{
    private readonly nint _element;
    private readonly delegate* unmanaged[Cdecl]<nint, float, RmlUnit, float, float> _resolve;
    internal RmlFilterContext(Vector2 size, nint element, delegate* unmanaged[Cdecl]<nint, float, RmlUnit, float, float> resolve)
    {
        Size = size;
        _element = element;
        _resolve = resolve;
    }
    /// <summary>Border-box size in pixels.</summary>
    public Vector2 Size { get; }
    /// <summary>Resolves a CSS length to pixels using native RmlUi element metrics.</summary>
    public float ResolveLength(RmlNumericValue value)
    {
        value.Validate();
        if (value.Unit is not (RmlUnit.Px or RmlUnit.Dp or RmlUnit.Vw or RmlUnit.Vh or RmlUnit.Em or RmlUnit.Rem or
            RmlUnit.Inch or RmlUnit.Cm or RmlUnit.Mm or RmlUnit.Pt or RmlUnit.Pc))
            throw new ArgumentException("Expected a CSS length unit.", nameof(value));
        return Resolve(value, 0);
    }

    /// <summary>Resolves an RCSS number, percentage, length or angle using the filtered element's native metrics.</summary>
    /// <param name="value">The value to resolve.</param>
    /// <param name="baseValue">The amount scaled by a unitless number or percentage, such as a dimension from <see cref="Size"/>.</param>
    public float ResolveNumericValue(RmlNumericValue value, float baseValue)
    {
        value.Validate();
        if (!float.IsFinite(baseValue)) throw new ArgumentOutOfRangeException(nameof(baseValue));
        return Resolve(value, baseValue);
    }

    private float Resolve(RmlNumericValue value, float baseValue)
    {
        if (_element == 0 || _resolve == null) throw new InvalidOperationException("No native filter context is active.");
        return _resolve(_element, value.Number, value.Unit, baseValue);
    }
}

/// <summary>A managed custom RCSS filter which delegates native filter compilation to the active renderer.</summary>
/// <remarks>Callbacks are synchronous on the UI thread and must not re-enter RmlUi. Native RmlUi owns the resulting compiled filter.</remarks>
public interface IRmlCustomFilter
{
    /// <summary>Returns a renderer filter request, or null if compilation should be declined.</summary>
    RmlCustomFilterPlan? Compile(RmlFilterContext context);
    /// <summary>Extends clipping when ordinary filtering paints outside the element. Not used for backdrop-filter.</summary>
    RmlFilterInsets ExtendInkOverflow(RmlFilterContext context) => default;
    /// <summary>Called exactly once when RmlUi releases the filter instance.</summary>
    void OnRelease() { }
}

public sealed partial class RmlUi
{
    private readonly Dictionary<long, Func<IReadOnlyDictionary<string, RmlStyleProperty>, IRmlCustomFilter?>> _filterFactories = [];
    private readonly Dictionary<string, long> _filterRegistrations = new(StringComparer.Ordinal);
    private readonly Dictionary<long, IRmlCustomFilter> _customFilters = [];
    private long _nextFilterFactory, _nextCustomFilter;

    /// <summary>Registers a custom filter with a native RCSS property schema and ordered shorthand.</summary>
    /// <remarks>Register before loading sheets using the effect. Each property has an ordered chain of registered native or managed parsers.
    /// Registration lasts until session shutdown. Built-in filters cannot be replaced.</remarks>
    public RmlUi RegisterFilterInstancer(string name, IReadOnlyList<RmlEffectProperty> properties,
        Func<IReadOnlyDictionary<string, RmlStyleProperty>, IRmlCustomFilter?> factory,
        RmlShorthandType shorthand = RmlShorthandType.FallThrough)
    {
        Guard();
        RequireStyleName(name);
        ArgumentNullException.ThrowIfNull(factory);
        var token = checked(++_nextFilterFactory);
        _filterFactories.Add(token, factory);
        bool reservedName = false;
        bool registered = false;
        try
        {
            RegisterEffectSchema("filter", properties, shorthand, (ptr, count) =>
            {
                reservedName = _filterRegistrations.TryAdd(name, token);
                if (!reservedName)
                    throw new RmlException("Filter instancer name is already registered or invalid.");
                var result = Native.RegisterFilterInstancer(name, token, ptr, count, shorthand,
                    Callbacks.FilterCreateCallback, Callbacks.FilterReleaseCallback, Callbacks.FilterCompileCallback,
                    Callbacks.FilterOverflowCallback);
                // A managed parser error can be surfaced after the native factory commits.
                registered = result >= 0;
                Check(result);
            });
        }
        catch when (!registered)
        {
            if (reservedName) _filterRegistrations.Remove(name);
            _filterFactories.Remove(token);
            throw;
        }
        return this;
    }

    /// <summary>Replaces the factory used for future instances of a registered managed filter.</summary>
    /// <param name="name">The registered custom RCSS filter name.</param>
    /// <param name="factory">Creates a filter from properties parsed by the existing registration.</param>
    /// <returns>This session.</returns>
    /// <remarks>The registration keeps its property definitions, parsers and shorthand. Existing element effects
    /// keep their filter instances and compiled renderer resources until RmlUi retires them. Newly instanced
    /// effects use the replacement, including declarations already parsed by an existing stylesheet.</remarks>
    /// <exception cref="RmlException">The name has no managed filter registration.</exception>
    public RmlUi ReplaceFilterInstancer(string name, Func<IReadOnlyDictionary<string, RmlStyleProperty>, IRmlCustomFilter?> factory)
    {
        Guard();
        RequireStyleName(name);
        ArgumentNullException.ThrowIfNull(factory);
        if (!_filterRegistrations.TryGetValue(name, out long token))
            throw new RmlException("The filter has no managed instancer registration.");
        _filterFactories[token] = factory;
        return this;
    }

    internal long CreateCustomFilter(long factory, IReadOnlyDictionary<string, RmlStyleProperty> properties)
    {
        var filter = _filterFactories[factory](properties);
        if (filter is null) return 0;
        var token = checked(++_nextCustomFilter);
        _customFilters.Add(token, filter);
        return token;
    }
    internal IRmlCustomFilter GetCustomFilter(long token) => _customFilters[token];
    internal void ReleaseCustomFilter(long token)
    {
        if (_customFilters.Remove(token, out var filter)) filter.OnRelease();
    }
}
