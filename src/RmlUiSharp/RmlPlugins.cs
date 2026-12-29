using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Groups of native lifecycle callbacks requested at plugin registration.</summary>
[Flags]
public enum RmlPluginEvents
{
    /// <summary>No automatic notifications.</summary>
    None = 0,
    /// <summary>Session shutdown and context creation and destruction.</summary>
    Basic = 1,
    /// <summary>Document open, load and unload.</summary>
    Document = 2,
    /// <summary>Element creation and destruction, including internal elements.</summary>
    Element = 4,
    /// <summary>Data model creation and destruction.</summary>
    DataModel = 8,
    /// <summary>All event groups.</summary>
    All = Basic | Document | Element | DataModel
}

/// <summary>Document metadata copied during a native plugin notification.</summary>
/// <param name="ContextName">Name of the owning context.</param>
/// <param name="SourceUrl">Document source, if available.</param>
/// <param name="Title">Title at the time of notification.</param>
public readonly record struct RmlPluginDocument(string ContextName, string SourceUrl, string Title);

/// <summary>Owned identity of a document observed by a plugin in one RmlUi session.</summary>
/// <remarks>Compare identities across load and unload, or compare a previously obtained document without calling native code.</remarks>
public readonly record struct RmlPluginDocumentIdentity
{
    private readonly object? _session;
    private readonly long _handle;

    internal RmlPluginDocumentIdentity(object session, long handle) => (_session, _handle) = (session, handle);

    /// <summary>Gets whether this value identifies a native document.</summary>
    public bool IsAvailable => _handle > 0;

    /// <summary>Checks whether a previously obtained document represents the observed native document.</summary>
    /// <param name="document">The document reference to compare. It may have already closed.</param>
    /// <returns>Whether both references identify the same document in the same RmlUi session.</returns>
    public bool Matches(RmlDocument? document) =>
        IsAvailable && document is not null && ReferenceEquals(_session, document.Context.Ui.PluginIdentitySession)
        && document.Root.HasElementIdentity(document.Context, _handle);
}

/// <summary>Element metadata copied during native creation or destruction.</summary>
/// <param name="TagName">Native tag name.</param>
/// <param name="Id">Current ID, or an empty string when no ID is assigned.</param>
public readonly record struct RmlPluginElement(string TagName, string Id);

/// <summary>Owned identity of an element observed by a plugin in one RmlUi session.</summary>
/// <remarks>Compare identities across creation and destruction, or compare a previously obtained element without calling native code.</remarks>
public readonly record struct RmlPluginElementIdentity
{
    private readonly object? _session;
    private readonly long _handle;

    internal RmlPluginElementIdentity(object session, long handle) => (_session, _handle) = (session, handle);

    /// <summary>Gets whether this value identifies an element. A destruction-only notification may lack an identity.</summary>
    public bool IsAvailable => _handle > 0;

    /// <summary>Checks whether a previously obtained element represents the observed native element.</summary>
    /// <param name="element">The element reference to compare. Its native element may have been destroyed.</param>
    /// <returns>Whether both references identify the same element in the same RmlUi session.</returns>
    public bool Matches(RmlElement? element) =>
        IsAvailable && element is not null && ReferenceEquals(_session, element.OwnerContext.Ui.PluginIdentitySession)
        && element.HasElementIdentity(element.OwnerContext, _handle);
}

/// <summary>Observes the native RmlUi plugin lifecycle on the session's owning thread.</summary>
/// <remarks>Callbacks are synchronous. Keep snapshots for later use and avoid re-entering the session.</remarks>
public interface IRmlPlugin
{
    /// <summary>Gets the event groups to subscribe to. Read once during registration.</summary>
    RmlPluginEvents Events => RmlPluginEvents.All;
    /// <summary>Gets whether native element creation should assign an identity for this plugin.</summary>
    /// <remarks>Defaults to false. Read once during registration for Element subscribers. Existing identities may still be delivered.</remarks>
    bool TrackElementIdentity => false;
    /// <summary>Called when registered in an initialized RmlUi session, regardless of event groups.</summary>
    void OnInitialize() { }
    /// <summary>Called on explicit removal or on session shutdown for Basic subscribers.</summary>
    void OnShutdown() { }
    /// <summary>Called when the native context has been created.</summary>
    void OnContextCreate(string contextName) { }
    /// <summary>Called during native context destruction.</summary>
    void OnContextDestroy(string contextName) { }
    /// <summary>Called before a document stream is parsed. The path is RmlUi's stream source URL.</summary>
    void OnDocumentOpen(string contextName, string path) { }
    /// <summary>Called after attaching a document, before dispatching its load event.</summary>
    void OnDocumentLoad(RmlPluginDocument document) { }
    /// <summary>Called after dispatching the document's unload event.</summary>
    void OnDocumentUnload(RmlPluginDocument document) { }
    /// <summary>Called after attaching a document, before dispatching its load event, with a session-scoped identity.</summary>
    /// <param name="document">The copied document metadata.</param>
    /// <param name="identity">The identity shared by load and unload observations for this document.</param>
    void OnDocumentLoad(RmlPluginDocument document, RmlPluginDocumentIdentity identity) => OnDocumentLoad(document);
    /// <summary>Called after dispatching the document's unload event, with a session-scoped identity.</summary>
    /// <param name="document">The copied document metadata.</param>
    /// <param name="identity">The identity shared by load and unload observations for this document.</param>
    void OnDocumentUnload(RmlPluginDocument document, RmlPluginDocumentIdentity identity) => OnDocumentUnload(document);
    /// <summary>Called as the native factory creates an element.</summary>
    void OnElementCreate(RmlPluginElement element) { }
    /// <summary>Called while the native element is being destroyed.</summary>
    void OnElementDestroy(RmlPluginElement element) { }
    /// <summary>Called as the native factory creates an element, with an identity if tracked.</summary>
    /// <param name="element">The copied element metadata.</param>
    /// <param name="identity">The assigned or existing identity, or an unavailable value if the element is untracked.</param>
    void OnElementCreate(RmlPluginElement element, RmlPluginElementIdentity identity) => OnElementCreate(element);
    /// <summary>Called while the native element is being destroyed, with its identity if previously tracked.</summary>
    /// <param name="element">The copied element metadata.</param>
    /// <param name="identity">The existing identity, or an unavailable value if the element was untracked.</param>
    void OnElementDestroy(RmlPluginElement element, RmlPluginElementIdentity identity) => OnElementDestroy(element);
    /// <summary>Called after a data model is created, including models created by native extensions.</summary>
    void OnDataModelCreate(string contextName, string name) { }
    /// <summary>Called before a data model is removed from its context.</summary>
    void OnDataModelDestroy(string contextName, string name) { }
}

public sealed partial class RmlUi
{
    private readonly Dictionary<long, IRmlPlugin> _managedPlugins = [];
    private long _nextPlugin;
    internal object PluginIdentitySession { get; } = new();

    /// <summary>Registers a plugin with the running native engine.</summary>
    /// <param name="plugin">A plugin instance that is currently unregistered.</param>
    /// <returns>A registration that can be disposed on the UI thread to unregister early.</returns>
    public IDisposable RegisterPlugin(IRmlPlugin plugin)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(plugin);
        if (FindPlugin(plugin) != 0) throw new InvalidOperationException("This plugin instance is already registered.");
        RmlPluginEvents groups;
        bool trackElementIdentity;
        using (EnterCallback())
        {
            groups = plugin.Events;
            if ((groups & ~RmlPluginEvents.All) != 0)
                throw new ArgumentOutOfRangeException(nameof(plugin), "The plugin requested an unknown event group.");
            trackElementIdentity = (groups & RmlPluginEvents.Element) != 0 && plugin.TrackElementIdentity;
        }

        var token = checked(++_nextPlugin);
        _managedPlugins.Add(token, plugin);
        try
        {
            Check(Native.RegisterPlugin(token, (int)groups, trackElementIdentity));
            return new PluginRegistration(this, token);
        }
        catch
        {
            // A managed initialization error is observed after RmlUi registers the plugin.
            // Keep the entry alive for the matching native shutdown callback.
            Native.UnregisterPlugin(token);
            TakeCallbackError();
            _managedPlugins.Remove(token);
            throw;
        }
    }

    /// <summary>Removes a registered plugin and invokes its shutdown callback.</summary>
    /// <returns>True if the instance was registered in this session.</returns>
    public bool UnregisterPlugin(IRmlPlugin plugin)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(plugin);
        return RemovePlugin(FindPlugin(plugin));
    }

    private long FindPlugin(IRmlPlugin plugin)
    {
        foreach (var (token, registered) in _managedPlugins)
            if (ReferenceEquals(plugin, registered)) return token;
        return 0;
    }

    private bool RemovePlugin(long token)
    {
        if (!_managedPlugins.ContainsKey(token)) return false;
        var status = Native.UnregisterPlugin(token);
        if (status >= 0) _managedPlugins.Remove(token);
        Check(status);
        return true;
    }

    private sealed class PluginRegistration(RmlUi ui, long token) : IDisposable
    {
        public void Dispose()
        {
            if (ui.IsDisposed || token == 0) return;
            ui.Guard();
            ui.RemovePlugin(token);
            token = 0;
        }
    }

    internal IRmlPlugin GetPlugin(long token) => _managedPlugins[token];
}
