using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Exposes a view model method to RmlUi's <c>data-event-*</c> expressions.</summary>
/// <param name="name">Name used in RML. Defaults to the method name in lower snake case.</param>
/// <remarks>Use a public instance method returning void, with no parameters or a single <see cref="RmlDataEvent"/>.</remarks>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RmlCommandAttribute(string? name = null) : Attribute
{
    /// <summary>Gets the explicit command name, or null to derive it from the method name.</summary>
    public string? Name { get; } = name;

    /// <summary>Gets or sets whether to refresh the model and mark its variables dirty after a successful command.</summary>
    public bool DirtyAllVariables { get; set; }
}

/// <summary>A native data model event with a snapshot of its evaluated expression arguments.</summary>
/// <param name="Event">The event being processed by RmlUi.</param>
/// <param name="Arguments">Arguments in the order they appear in RML.</param>
public readonly record struct RmlDataEvent(RmlEvent Event, IReadOnlyList<object?> Arguments);

/// <summary>Transforms evaluated data expression arguments into a supported RmlUi variant value.</summary>
/// <param name="arguments">Evaluated arguments. When used as a pipe, the first value is the input.</param>
/// <returns>A supported value such as a scalar, vector, color or decoration list, or null for an empty variant.</returns>
public delegate object? RmlDataTransform(ReadOnlySpan<object?> arguments);

public sealed partial class RmlDataModel
{
    private readonly List<long> _commandTokens = [];

    /// <summary>Binds a computed scalar to a managed getter and optional setter.</summary>
    /// <typeparam name="T">A string, Boolean, int, float, double, uint, long, ulong, System.Numerics vector
    /// (two to four components), <see cref="RmlColor"/>, <see cref="RmlColorF"/> or an enum.</typeparam>
    /// <param name="name">Variable name used by RML expressions.</param>
    /// <param name="get">Reads the current value synchronously on the session thread.</param>
    /// <param name="set">Applies assignments from RML or C#. Omit this delegate for a read-only variable.</param>
    /// <returns>This model.</returns>
    /// <remarks>For changes made outside this binding, call <see cref="DirtyVariable"/> when the getter's result changes.
    /// Unsigned integers, long integers, vectors and colors retain their types when read through <see cref="Variable"/>.
    /// Enums appear as long values, or ulong values for enums with a ulong underlying type.
    /// These bindings reject invalid conversions. Delegates must not re-enter RmlUi.</remarks>
    public RmlDataModel BindFunc<T>(string name, Func<T> get, Action<T>? set = null)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(get);
        name = RmlUi.Name(name);
        if (RmlProperty.GetScalarKind<T>() is int kind)
        {
            AttachProperty(new RmlProperty(name, "", kind, get, set));
            return this;
        }

        return BindTypedFunc(RmlUi.Utf8Text(name), get, set);
    }

    /// <summary>Binds a function that a native <c>data-event-*</c> expression can invoke.</summary>
    /// <remarks>Runs during native dispatch. Update view model properties here and avoid re-entering RmlUi.</remarks>
    public RmlDataModel BindEventCallback(string name, Action<RmlDataEvent> callback) =>
        BindEventCallback(name, callback, dirtyAllVariables: false);

    /// <summary>Binds a function that a native <c>data-event-*</c> expression can invoke.</summary>
    /// <param name="name">Command name used by RML.</param>
    /// <param name="callback">Command to run during native dispatch.</param>
    /// <param name="dirtyAllVariables">When true, marks every native variable in this model dirty after a successful callback.</param>
    /// <returns>This model.</returns>
    /// <remarks>Use this option when changing plain backing values during the callback. RmlUi calls from inside
    /// the callback remain unsupported. The refresh is applied by the native model before dispatch completes.</remarks>
    public RmlDataModel BindEventCallback(string name, Action<RmlDataEvent> callback, bool dirtyAllVariables)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(callback);
        return BindEventCore(name, data =>
        {
            callback(data);
            return RmlEventPropagation.Continue;
        }, dirtyAllVariables);
    }

    /// <summary>Binds a data-event handler that controls how native event delivery continues.</summary>
    /// <param name="name">Command name used by RML.</param>
    /// <param name="handler">Returns the propagation decision after processing the event and its evaluated arguments.</param>
    /// <param name="dirtyAllVariables">When true, refreshes the model and marks its variables dirty on success.</param>
    /// <returns>This model.</returns>
    /// <remarks>Stop decisions apply to interruptible events. Stop allows other listeners at the current level to
    /// finish. StopImmediate also skips those listeners. RmlUi applies its normal default-action rules.
    /// Handlers run synchronously and must avoid RmlUi re-entry.</remarks>
    public RmlDataModel BindEventHandler(string name, Func<RmlDataEvent, RmlEventPropagation> handler, bool dirtyAllVariables = false)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(handler);
        return BindEventCore(name, handler, dirtyAllVariables);
    }

    private RmlDataModel BindEventCore(string name, Func<RmlDataEvent, RmlEventPropagation> handler, bool dirtyAllVariables)
    {
        var ui = _context.Ui;
        var token = ui.NextFunctionToken();
        ui.Check(Native.ModelBindEvent(_id, RmlUi.Name(name), token));
        ui.Commands.Add(token, (handler, dirtyAllVariables));
        _commandTokens.Add(token);
        return this;
    }

    /// <summary>Registers a transform for every model that uses this model's registry, including future models.</summary>
    /// <remarks>RmlUi keeps this registration for the lifetime of the selected registry. Names must be unique in the registry.
    /// Keep transforms free of side effects and calls into RmlUi.</remarks>
    /// <exception cref="System.Text.EncoderFallbackException"><paramref name="name"/> contains invalid UTF-16.</exception>
    public RmlDataModel RegisterTransform(string name, RmlDataTransform transform)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(transform);
        _registry.RegisterTransform(_id, RmlUi.Utf8Text(RmlUi.Name(name), nameof(name)), transform);
        return this;
    }

    /// <summary>Invokes a native transform registered in this model's registry.</summary>
    /// <param name="name">The transform name, including a built-in name such as <c>round</c>.</param>
    /// <param name="arguments">Values supported by RmlUi variants, in the order the transform accepts them.</param>
    /// <param name="result">An owned result with its native value type, or null for an empty variant.</param>
    /// <returns>False if the transform does not exist. True also permits an empty result from an existing transform.</returns>
    /// <exception cref="System.Text.EncoderFallbackException"><paramref name="name"/> contains invalid UTF-16.</exception>
    public bool TryInvokeTransform(string name, ReadOnlySpan<object?> arguments, out object? result)
    {
        Guard();
        name = RmlUi.Utf8Text(RmlUi.Name(name), nameof(name));
        var transfer = new TransformTransfer(arguments.ToArray());
        using var handle = new GCHandle<TransformTransfer>(transfer);
        var found = _context.Ui.Check(Native.ModelInvokeTransform(_id, name,
            (nuint)GCHandle<TransformTransfer>.ToIntPtr(handle), Callbacks.ReadTransformArgumentsCallback,
            Callbacks.WriteTransformResultCallback)) != 0;
        result = transfer.Result;
        return found;
    }

    private void DetachCommands()
    {
        foreach (var token in _commandTokens) _context.Ui.Commands.Remove(token);
        _commandTokens.Clear();
    }

    internal static IReadOnlyDictionary<string, (Action<RmlDataEvent> Handler, bool DirtyAllVariables)> FindCommands<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] T>(T source) where T : class
    {
        var commands = new Dictionary<string, (Action<RmlDataEvent>, bool)>(StringComparer.Ordinal);
        foreach (var method in typeof(T).GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.FlattenHierarchy))
        {
            if (method.GetCustomAttribute<RmlCommandAttribute>() is not { } attribute) continue;
            var parameters = method.GetParameters();
            if (method.IsStatic || method.ContainsGenericParameters || method.ReturnType != typeof(void) ||
                parameters.Length > 1 || (parameters.Length == 1 && parameters[0].ParameterType != typeof(RmlDataEvent)))
                throw new ArgumentException($"Command '{method.Name}' must be an instance method returning void with zero parameters or one RmlDataEvent.", nameof(source));
            var name = RmlUi.Name(attribute.Name ?? JsonNamingPolicy.SnakeCaseLower.ConvertName(method.Name));
            Action<RmlDataEvent> callback;
            if (parameters.Length == 0)
            {
                var action = method.CreateDelegate<Action>(source);
                callback = _ => action();
            }
            else callback = method.CreateDelegate<Action<RmlDataEvent>>(source);
            if (!commands.TryAdd(name, (callback, attribute.DirtyAllVariables)))
                throw new ArgumentException($"Several methods bind to command '{name}'.", nameof(source));
        }
        return commands;
    }
}

public sealed partial class RmlUi
{
    private long _nextFunctionToken;
    internal long NextFunctionToken() => checked(++_nextFunctionToken);
    internal Dictionary<long, (Func<RmlDataEvent, RmlEventPropagation> Handler, bool DirtyAllVariables)> Commands { get; } = [];
    internal Dictionary<long, RmlDataTransform> Transforms { get; } = [];
}
