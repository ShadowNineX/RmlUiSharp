using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace RmlUiSharp;

/// <summary>Marks a public controller method as a document event handler.</summary>
/// <remarks>The method must be an instance method returning void and accepting either no parameters or one <see cref="RmlEvent"/>.</remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class RmlOnAttribute(string eventType, string? selector = null) : Attribute
{
    /// <summary>Gets the event type to subscribe to.</summary>
    public string EventType { get; } = eventType;
    /// <summary>Gets the selector for current matching descendants, or null for the document root.</summary>
    public string? Selector { get; } = selector;
    /// <summary>Gets or sets whether to listen during capture instead of bubbling.</summary>
    public bool Capture { get; set; }
}

public sealed partial class RmlDocument
{
    /// <summary>Binds attributed public controller methods to the document's current matching elements.</summary>
    /// <remarks>
    /// Methods are discovered on <typeparamref name="T"/>. Matches are captured at binding time and are not updated when the DOM changes.
    /// Dispose the returned subscription to detach handlers early. Closing the document also detaches native listeners.
    /// </remarks>
    /// <param name="controller">The controller instance containing attributed handlers.</param>
    /// <returns>A subscription that detaches all handlers when disposed.</returns>
    public IDisposable BindEvents<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] T>(T controller) where T : class
    {
        ArgumentNullException.ThrowIfNull(controller);
        Guard();
        var bindings = new List<(RmlElement Element, string Type, Action<RmlEvent> Handler, bool Capture)>();
        foreach (var method in typeof(T).GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.FlattenHierarchy))
        {
            var attributes = method.GetCustomAttributes<RmlOnAttribute>(inherit: true).ToArray();
            if (attributes.Length == 0) continue;
            var parameters = method.GetParameters();
            if (method.IsStatic || method.ContainsGenericParameters || method.ReturnType != typeof(void) ||
                parameters.Length > 1 || (parameters.Length == 1 && parameters[0].ParameterType != typeof(RmlEvent)))
                throw new InvalidOperationException($"Event handler '{method.Name}' must be a non-generic public instance void method with zero parameters or one RmlEvent parameter.");

            Action<RmlEvent> handler;
            if (parameters.Length == 0)
            {
                var action = method.CreateDelegate<Action>(controller);
                handler = _ => action();
            }
            else handler = method.CreateDelegate<Action<RmlEvent>>(controller);

            foreach (var attribute in attributes)
            {
                var type = RmlUi.Name(attribute.EventType);
                if (attribute.Selector is null)
                {
                    bindings.Add((Root, type, handler, attribute.Capture));
                    continue;
                }
                var selector = RmlUi.Name(attribute.Selector);
                var elements = QueryAll(selector);
                if (elements.Count == 0)
                    throw new InvalidOperationException($"Event handler '{method.Name}' selector '{selector}' matched no elements.");
                foreach (var element in elements) bindings.Add((element, type, handler, attribute.Capture));
            }
        }

        var subscriptions = new List<IDisposable>(bindings.Count);
        try
        {
            foreach (var (element, type, handler, capture) in bindings)
                subscriptions.Add(element.Subscribe(type, handler, capture));
            return new EventBindings(subscriptions);
        }
        catch
        {
            foreach (var subscription in subscriptions)
                try { subscription.Dispose(); } catch { /* Preserve the original binding error. */ }
            throw;
        }
    }

    private sealed class EventBindings(List<IDisposable> subscriptions) : IDisposable
    {
        private List<IDisposable>? _subscriptions = subscriptions;
        public void Dispose()
        {
            if (_subscriptions is not { } current) return;
            ExceptionDispatchInfo? firstError = null;
            foreach (var subscription in current)
            {
                try { subscription.Dispose(); }
                catch (Exception ex) { firstError ??= ExceptionDispatchInfo.Capture(ex); }
            }
            // Retain subscriptions after an error so disposal can be retried on the correct thread.
            if (firstError is not null) firstError.Throw();
            _subscriptions = null;
        }
    }
}
