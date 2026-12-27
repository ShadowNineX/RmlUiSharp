using System.Numerics;
using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>A renderer filter name and its resolved parameters, chosen by a custom RCSS filter.</summary>
/// <remarks>The renderer must support the requested name and parameters. This API does not define GPU shaders.</remarks>
public sealed record RmlCustomFilterPlan(string RendererName, RmlFilterParameters Parameters);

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

/// <summary>Borrowed native context for resolving CSS lengths against the filtered element.</summary>
// The borrowed native element and resolver cannot escape the synchronous ref-struct callback.
public readonly unsafe ref struct RmlFilterContext // sonda-ignore: cs/unsafe-code
{
    private readonly nint _element;
    private readonly delegate* unmanaged[Cdecl]<nint, float, RmlUnit, float> _resolve;
    internal RmlFilterContext(Vector2 size, nint element, delegate* unmanaged[Cdecl]<nint, float, RmlUnit, float> resolve)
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
        if (_element == 0 || _resolve == null) throw new InvalidOperationException("No native filter context is active.");
        return _resolve(_element, value.Number, value.Unit);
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
    private readonly Dictionary<long, IRmlCustomFilter> _customFilters = [];
    private long _nextFilterFactory, _nextCustomFilter;

    /// <summary>Registers a custom filter with a native RCSS property schema and ordered shorthand.</summary>
    /// <remarks>Register before loading sheets using the effect. Each property uses a registered native or managed parser.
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
        try
        {
            RegisterEffectSchema("filter", properties, shorthand, (ptr, count) =>
                Check(Native.RegisterFilterInstancer(name, token, ptr, count, shorthand,
                    Callbacks.FilterCreateCallback, Callbacks.FilterReleaseCallback, Callbacks.FilterCompileCallback,
                    Callbacks.FilterOverflowCallback)));
        }
        catch
        {
            _filterFactories.Remove(token);
            throw;
        }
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
