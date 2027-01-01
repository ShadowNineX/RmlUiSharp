using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Reports an error returned by the native RmlUi library.</summary>
/// <param name="message">Native error message.</param>
public sealed class RmlException(string message) : Exception(message);

/// <summary>Configures renderer and font callbacks before creating an RmlUi session.</summary>
public sealed class RmlUiBuilder
{
    private IRmlRenderBackend? _renderer;
    private IRmlFontEngine? _fonts;
    private Func<string, Stream?>? _openFile;
    private IRmlFileInterface? _fileSystem;
    private IRmlSystemInterface? _system;
    private IRmlTextInputHandler? _textInput;
    private Func<RmlDocumentScript, bool>? _documentScriptLoader;
    private readonly Dictionary<string, Func<int>> _plugins = [];

    private readonly List<IRmlPlugin> _managedPlugins = [];

    /// <summary>Registers a plugin when the session is built, before the first context is created.</summary>
    /// <returns>This builder.</returns>
    public RmlUiBuilder WithPlugin(IRmlPlugin plugin)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        if (_managedPlugins.Any(existing => ReferenceEquals(existing, plugin)))
            throw new InvalidOperationException("This plugin instance was already added to the builder.");
        _managedPlugins.Add(plugin);
        return this;
    }

    internal RmlUiBuilder Register(string name, Func<int> install)
    {
        _plugins.TryAdd(name, install);
        return this;
    }

    /// <summary>Sets the default managed or native renderer for all contexts in the session.</summary>
    /// <param name="renderer">The renderer whose lifetime must cover the session.</param>
    /// <returns>This builder.</returns>
    public RmlUiBuilder WithRenderer(IRmlRenderBackend renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        RmlUi.ValidateRenderer(renderer);
        _renderer = renderer;
        return this;
    }

    /// <summary>Uses <paramref name="engine"/> for font callbacks.</summary>
    /// <param name="engine">The font engine whose lifetime must cover the session.</param>
    /// <returns>This builder.</returns>
    public RmlUiBuilder WithFontEngine(IRmlFontEngine engine)
    {
        ArgumentNullException.ThrowIfNull(engine);
        _fonts = engine;
        return this;
    }

    /// <summary>Uses the supplied opener for files requested by RmlUi, including documents, styles and fonts.</summary>
    /// <param name="openFile">Returns a fresh readable stream or null for a missing asset. The bridge disposes the stream.</param>
    /// <returns>This builder.</returns>
    public RmlUiBuilder WithFileInterface(Func<string, Stream?> openFile)
    {
        ArgumentNullException.ThrowIfNull(openFile);
        _openFile = openFile;
        _fileSystem = null;
        return this;
    }

    /// <summary>Uses separate streamed and whole-file reads for assets requested by RmlUi.</summary>
    /// <param name="fileSystem">The host-owned file provider to keep available until the session is disposed.</param>
    /// <returns>This builder.</returns>
    public RmlUiBuilder WithFileSystem(IRmlFileInterface fileSystem)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        _openFile = null;
        _fileSystem = fileSystem;
        return this;
    }

    /// <summary>Configures host services such as logging, translation and clipboard access.</summary>
    public RmlUiBuilder WithSystemInterface(IRmlSystemInterface system)
    {
        ArgumentNullException.ThrowIfNull(system);
        _system = system;
        return this;
    }

    /// <summary>Observes the lifetime of editable text areas for host-driven input method composition.</summary>
    public RmlUiBuilder WithTextInputHandler(IRmlTextInputHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _textInput = handler;
        return this;
    }

    /// <summary>Handles trusted document scripts synchronously on the session's thread.</summary>
    /// <param name="loader">Return true to handle the request or false to defer to the native document, including Lua when enabled.
    /// The callback cannot call back into RmlUi.</param>
    /// <returns>This builder.</returns>
    public RmlUiBuilder WithDocumentScriptLoader(Func<RmlDocumentScript, bool> loader)
    {
        ArgumentNullException.ThrowIfNull(loader);
        _documentScriptLoader = loader;
        return this;
    }

    /// <summary>Creates a session on the calling thread.</summary>
    /// <returns>The new session.</returns>
    public RmlUi Build() => new(_renderer, _fonts, _plugins, _openFile, _system, _textInput, _managedPlugins, _fileSystem,
        _documentScriptLoader);

    /// <summary>Creates and configures a session on the calling thread.</summary>
    /// <param name="configure">Configures the initialized session synchronously. Leave the session open for the caller.</param>
    /// <returns>The configured session.</returns>
    /// <remarks>If configuration throws, the builder disposes the session before propagating the error.</remarks>
    /// <exception cref="AggregateException">Both configuration and disposal failed. The configuration error is first.</exception>
    public RmlUi Build(Action<RmlUi> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var ui = Build();
        try
        {
            configure(ui);
            return ui;
        }
        catch (Exception configurationError)
        {
            try
            {
                ui.Dispose();
            }
            catch (Exception disposalError)
            {
                throw new AggregateException("RmlUi configuration failed and session disposal also reported an error.",
                    configurationError, disposalError);
            }
            throw;
        }
    }
}

/// <summary>One process-wide RmlUi session. Use and dispose it on the creating thread.</summary>
public sealed partial class RmlUi : IDisposable
{
    [ThreadStatic] private static RmlUi? s_current;
    internal static RmlUi Current => s_current!;
    /// <summary>Gets the configured native renderer adapter, or null if no adapter was supplied.</summary>
    public RmlNativeRenderer? NativeRenderer => Renderer as RmlNativeRenderer;
    /// <summary>Gets the default renderer, or null when rendering is configured only on individual contexts or disabled.</summary>
    public IRmlRenderBackend? Renderer { get; }
    /// <summary>Gets the managed font engine, or null when using bundled FreeType.</summary>
    public IRmlFontEngine? FontEngine { get; }
    internal static Stream? OpenTexture(string path)
    {
        if (s_current?.FileInterface is { } open)
            return open(path);
        try { return File.OpenRead(path); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    internal StreamRegistry Streams { get; } = new();
    /// <summary>Gets the configured stream opener, or null for the native filesystem.</summary>
    public Func<string, Stream?>? FileInterface { get; }
    /// <summary>Gets the configured streamed and whole-file provider, or null when using an opener delegate or the native filesystem.</summary>
    public IRmlFileInterface? FileSystem { get; }
    /// <summary>Gets the configured host services, or null for RmlUi defaults.</summary>
    public IRmlSystemInterface? SystemInterface { get; }

    private readonly HashSet<string> _plugins = [];
    private readonly List<SafeHandle> _pluginHandles = [];

    internal bool HasPlugin(string name)
    {
        Guard();
        return _plugins.Contains(name);
    }

    internal nint RetainPluginHandle(SafeHandle state)
    {
        Guard();
        ObjectDisposedException.ThrowIf(state.IsClosed, state);
        if (state.IsInvalid) throw new ArgumentException("Expected a valid interpreter handle.", nameof(state));
        _pluginHandles.Add(state);
        var retained = false;
        try
        {
            state.DangerousAddRef(ref retained);
            return state.DangerousGetHandle();
        }
        catch
        {
            _pluginHandles.RemoveAt(_pluginHandles.Count - 1);
            if (retained) state.DangerousRelease();
            throw;
        }
    }

    private void ReleaseServices()
    {
        try
        {
            foreach (var state in _pluginHandles)
                state.DangerousRelease();
            _pluginHandles.Clear();
        }
        finally
        {
            try { DetachRenderers(); }
            finally { Streams.Dispose(); }
        }
    }

    private readonly Dictionary<ulong, EventListener> _handlers = [];
    private readonly Queue<(ulong Token, RmlEvent Event, long Target, long Current, RmlContext? RootContext)> _events = [];
    private int _checkedEventCount;
    private bool _discardUncheckedEvents;
    private ulong _nextToken;
    private ExceptionDispatchInfo? _callbackError;
    private int _callbackDepth;
    private ulong _nextEndpointScope;
    private ulong _activeEndpointScope;
    private bool _dispatching;
    private bool _disposed;

    internal Func<RmlDocumentScript, bool>? DocumentScriptLoader { get; }

    internal RmlUi(IRmlRenderBackend? renderer, IRmlFontEngine? fonts, Dictionary<string, Func<int>>? plugins = null,
        Func<string, Stream?>? openFile = null, IRmlSystemInterface? system = null,
        IRmlTextInputHandler? textInputHandler = null, IEnumerable<IRmlPlugin>? managedPlugins = null,
        IRmlFileInterface? fileSystem = null, Func<RmlDocumentScript, bool>? documentScriptLoader = null)
    {
        if (s_current is not null)
            throw new InvalidOperationException("This thread already owns an RmlUi session.");
        Renderer = renderer;
        FileInterface = fileSystem is null ? openFile : fileSystem.OpenFile;
        FileSystem = fileSystem;
        SystemInterface = system;
        TextInputHandler = textInputHandler;
        DocumentScriptLoader = documentScriptLoader;
        _defaultTextInputHandlers.Add(textInputHandler);
        _renderers.Add(renderer);
        FontEngine = fonts;
        s_current = this;
        bool started = false;
        try
        {
            var status = Native.Start(new Callbacks(this), (nuint)Unsafe.SizeOf<Callbacks>(), fonts is not null);
            started = status >= 0;
            Check(status);
            if (documentScriptLoader is not null)
                Check(Callbacks.RegisterDocumentScriptLoader());
            if (plugins is not null)
                foreach (var (name, install) in plugins)
                {
                    if (Check(install()) != 1)
                        throw new RmlException($"Could not initialize the {name} plugin.");
                    _plugins.Add(name);
                }
            if (managedPlugins is not null)
                foreach (var plugin in managedPlugins) RegisterPlugin(plugin);
        }
        catch
        {
            if (started)
                Native.Stop();
            s_current = null;
            ReleaseServices();
            throw;
        }
    }

    /// <summary>Creates a builder for optional renderer and font callbacks.</summary>
    /// <returns>A new builder.</returns>
    public static RmlUiBuilder CreateBuilder() => new();
    /// <summary>Creates a session without renderer or font callbacks.</summary>
    /// <returns>The new session.</returns>
    public static RmlUi Create() => new(null, null);

    /// <summary>Gets the native RmlUi version string.</summary>
    public string Version
    {
        get
        {
            Guard();
            return Read(Native.Version());
        }
    }

    /// <summary>Creates a named context owned by this session.</summary>
    /// <param name="name">Unique context name.</param>
    /// <param name="width">Initial width in pixels.</param>
    /// <param name="height">Initial height in pixels.</param>
    /// <param name="renderer">Overrides the default renderer. Keep this backend and its graphics device alive until session disposal.</param>
    /// <param name="textInputHandler">Overrides the session's current default text input handler for this context.</param>
    /// <returns>The new context.</returns>
    /// <exception cref="EncoderFallbackException"><paramref name="name"/> contains invalid UTF-16.</exception>
    public RmlContext CreateContext(string name, int width, int height, IRmlRenderBackend? renderer = null,
        IRmlTextInputHandler? textInputHandler = null)
    {
        Guard();
        RmlContext.ValidateSize(width, height);
        Utf8Text(Name(name), nameof(name));
        var rendererId = renderer is null ? 0 : RegisterRenderer(renderer, name);
        var status = Native.Create(name, width, height, rendererId, textInputHandler is not null);
        try { Check(status); }
        catch when (status >= 0)
        {
            Native.Remove(name);
            TakeCallbackError();
            throw;
        }
        return TrackContext(name, renderer, textInputHandler ?? TextInputHandler);
    }

    /// <summary>Loads a font face from a native file path.</summary>
    /// <param name="path">Font file path.</param>
    /// <param name="family">Family override, or <see langword="null"/> for the font's family.</param>
    /// <param name="style">Style registered for the face.</param>
    /// <param name="weight">Weight registered for the face.</param>
    /// <param name="fallback">Whether to add the face to fallback lookup.</param>
    /// <param name="faceIndex">Face index in a font collection.</param>
    /// <returns>This session.</returns>
    public RmlUi LoadFont(string path, string? family = null, RmlFontStyle style = RmlFontStyle.Normal,
        RmlFontWeight weight = RmlFontWeight.Auto, bool fallback = false, int faceIndex = 0)
    {
        ValidateFont(family, style, weight, faceIndex);
        return RegisterFont(Name(path), [], family, style, weight, fallback, faceIndex);
    }

    /// <summary>Loads a font from a file, using its absolute path.</summary>
    /// <param name="file">File containing the face.</param>
    /// <param name="family">Optional family override. Omit to use the font's metadata.</param>
    /// <param name="style">Style to register with an explicit family.</param>
    /// <param name="weight">Weight to select or register.</param>
    /// <param name="fallback">Whether to use this face for missing glyphs.</param>
    /// <param name="faceIndex">Zero-based face index within a collection.</param>
    /// <returns>This session.</returns>
    public RmlUi LoadFont(FileInfo file, string? family = null, RmlFontStyle style = RmlFontStyle.Normal,
        RmlFontWeight weight = RmlFontWeight.Auto, bool fallback = false, int faceIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(file);
        return LoadFont(file.FullName, family, style, weight, fallback, faceIndex);
    }

    /// <summary>Loads a font from an array, span, or slice. The session keeps a native copy.</summary>
    /// <param name="data">Complete font file bytes. The buffer may be reused as soon as the call returns.</param>
    /// <param name="family">Optional family override. Omit to use the font's metadata.</param>
    /// <param name="style">Style to register with an explicit family.</param>
    /// <param name="weight">Weight to select or register.</param>
    /// <param name="fallback">Whether to use this face for missing glyphs.</param>
    /// <param name="faceIndex">Zero-based face index within a collection.</param>
    /// <returns>This session.</returns>
    public RmlUi LoadFont(ReadOnlySpan<byte> data, string? family = null, RmlFontStyle style = RmlFontStyle.Normal,
        RmlFontWeight weight = RmlFontWeight.Auto, bool fallback = false, int faceIndex = 0)
    {
        ValidateFont(family, style, weight, faceIndex);
        if (data.IsEmpty)
            throw new ArgumentException("Font data is empty.", nameof(data));
        return RegisterFont("", data, family, style, weight, fallback, faceIndex);
    }

    /// <summary>Loads font bytes from managed memory, including slices of pooled buffers.</summary>
    /// <inheritdoc cref="LoadFont(ReadOnlySpan{byte}, string, RmlFontStyle, RmlFontWeight, bool, int)" path="/member/param|/member/returns"/>
    [OverloadResolutionPriority(-1)] // Prefer the span overload for arrays and collection expressions.
    public RmlUi LoadFont(ReadOnlyMemory<byte> data, string? family = null, RmlFontStyle style = RmlFontStyle.Normal,
        RmlFontWeight weight = RmlFontWeight.Auto, bool fallback = false, int faceIndex = 0) =>
        LoadFont(data.Span, family, style, weight, fallback, faceIndex);

    /// <summary>Reads a font from the stream's current position through the end and leaves the stream open.</summary>
    /// <param name="stream">A readable stream. Seeking and length information are optional.</param>
    /// <param name="family">Optional family override. Omit to use the font's metadata.</param>
    /// <param name="style">Style to register with an explicit family.</param>
    /// <param name="weight">Weight to select or register.</param>
    /// <param name="fallback">Whether to use this face for missing glyphs.</param>
    /// <param name="faceIndex">Zero-based face index within a collection.</param>
    /// <returns>This session. The source stream can be disposed immediately.</returns>
    public RmlUi LoadFont(Stream stream, string? family = null, RmlFontStyle style = RmlFontStyle.Normal,
        RmlFontWeight weight = RmlFontWeight.Auto, bool fallback = false, int faceIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ValidateFont(family, style, weight, faceIndex);
        nuint handle;
        using (EnterCallback())
            handle = Streams.Open(stream, owned: false);
        try
        {
            using (EnterCallback())
                if (Streams.Length(handle) == 0)
                    throw new ArgumentException("The stream contains no remaining font data.", nameof(stream));
            Check(Native.LoadFontStream(handle, family ?? "", (int)style, (int)weight, fallback, faceIndex));
            return this;
        }
        finally { Streams.Close(handle); }
    }

    private void ValidateFont(string? family, RmlFontStyle style, RmlFontWeight weight, int faceIndex)
    {
        Guard();
        ArgumentOutOfRangeException.ThrowIfNegative(faceIndex);
        if ((uint)weight > 1000)
            throw new ArgumentOutOfRangeException(nameof(weight));
        if (!Enum.IsDefined(style))
            throw new ArgumentOutOfRangeException(nameof(style));
        if (family is not null)
            Name(family);
        else if (style != RmlFontStyle.Normal)
            throw new ArgumentException("Specify a family when overriding the font style.", nameof(family));
    }

    private unsafe RmlUi RegisterFont(string path, ReadOnlySpan<byte> data, string? family, RmlFontStyle style,
        RmlFontWeight weight, bool fallback, int faceIndex)
    {
        fixed (byte* bytes = data)
            Check(Native.LoadFont(path, bytes, (nuint)data.Length, family ?? "", (int)style, (int)weight, fallback, faceIndex));
        return this;
    }

    /// <summary>Releases native font caches while retaining registered faces.</summary>
    /// <returns>This session.</returns>
    public RmlUi ReleaseFontResources()
    {
        Guard();
        Check(Native.ReleaseFonts());
        return this;
    }

    internal static string Name(string value, [CallerArgumentExpression(nameof(value))] string? param = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, param);
        return Text(value, param);
    }

    internal static string Utf8Name(string value, [CallerArgumentExpression(nameof(value))] string? param = null) =>
        Utf8Text(Name(value, param), param);

    internal static string EventTypeName(string value, [CallerArgumentExpression(nameof(value))] string? param = null) =>
        Utf8Text(Name(value, param), param);

    internal static string AttributeText(string name, string value) =>
        name is "id" or "class" ? Utf8Text(value) : Text(value);

    internal static string Text(string value, [CallerArgumentExpression(nameof(value))] string? param = null)
    {
        ArgumentNullException.ThrowIfNull(value, param);
        if (value.Contains('\0'))
            throw new ArgumentException("Embedded NUL characters are not supported.", param);
        return value;
    }

    private static readonly UTF8Encoding StrictTextEncoding = new(false, true);

    internal static string Utf8Text(string value, [CallerArgumentExpression(nameof(value))] string? param = null)
    {
        _ = StrictTextEncoding.GetByteCount(Text(value, param));
        return value;
    }

    internal void Guard()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (s_current != this)
            throw new InvalidOperationException("RmlUi must be accessed on its creating thread.");
        if (_callbackDepth != 0)
            throw new InvalidOperationException("Do not re-enter RmlUi from a native callback.");
    }

    internal readonly ref struct CallbackScope(RmlUi ui)
    {
        public void Dispose() => ui._callbackDepth--;
    }

    internal CallbackScope EnterCallback()
    {
        _callbackDepth++;
        return new(this);
    }

    internal uint CallbackFailureVersion { get; private set; }

    internal void Capture(Exception error, bool discardDeferredEvents = false)
    {
        CallbackFailureVersion = unchecked(CallbackFailureVersion + 1);
        _callbackError ??= ExceptionDispatchInfo.Capture(error);
        _discardUncheckedEvents |= discardDeferredEvents;
    }

    private ExceptionDispatchInfo? TakeCallbackError()
    {
        var error = _callbackError;
        _callbackError = null;
        if (_discardUncheckedEvents)
        {
            // Rotate the prefix from earlier checked calls, then discard the failed call's suffix.
            for (int i = 0; i < _checkedEventCount; i++) _events.Enqueue(_events.Dequeue());
            while (_events.Count > _checkedEventCount) _events.Dequeue();
            _discardUncheckedEvents = false;
        }
        _checkedEventCount = _events.Count;
        return error;
    }

    internal long Check(long result)
    {
        if (_callbackDepth == 0) DetachDestroyedDataModels();
        TakeCallbackError()?.Throw();
        return result < 0 ? throw new RmlException(Native.ReadOutput()) : result;
    }

    internal void DiscardModel(long id)
    {
        Native.ModelRemove(id);
        TakeCallbackError();
    }

    internal void DiscardDetached(long id)
    {
        Native.ReleaseDetached(id);
        TakeCallbackError();
    }

    internal void DiscardDocument(long id)
    {
        Native.Close(id);
        TakeCallbackError();
    }

    internal string Read(long result)
    {
        Check(result);
        return Native.ReadOutput();
    }

    private readonly record struct EventListener(Action<RmlEvent>? Deferred, Func<RmlEvent, RmlEventPropagation>? Intercept,
        Action<RmlEvent, RmlEventElements>? DeferredWithElements = null,
        RmlContext? ContextRoot = null, RmlEventEndpointHandler? InterceptWithEndpoints = null,
        RmlElementOwner? ElementOwner = null, Action? OnDetach = null)
    {
        internal RmlContext? EndpointContext => ElementOwner?.Document.Context ?? ContextRoot;
    }

    internal IDisposable ListenWithElements(long id, RmlContext context, string type,
        Action<RmlEvent, RmlEventElements> handler, bool capture, RmlElementOwner? elementOwner = null)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return ListenCore(id, context.Name, type,
            new(null, null, DeferredWithElements: handler,
                ContextRoot: elementOwner is null ? context : null, ElementOwner: elementOwner), capture);
    }

    internal IDisposable InterceptWithEndpoints(long id, RmlContext context, string type,
        RmlEventEndpointHandler handler, bool capture, RmlElementOwner? elementOwner = null)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return ListenCore(id, context.Name, type,
            new(null, null, ContextRoot: elementOwner is null ? context : null,
                InterceptWithEndpoints: handler, ElementOwner: elementOwner), capture);
    }

    internal IDisposable Listen(long id, string owner, string type, Action<RmlEvent> handler, bool capture,
        Action? onDetach = null)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return ListenCore(id, owner, type, new(handler, null, OnDetach: onDetach), capture);
    }

    internal IDisposable Listen(long id, string owner, string type, Func<RmlEvent, RmlEventPropagation> handler, bool capture)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return ListenCore(id, owner, type, new(null, handler), capture);
    }

    private IDisposable ListenCore(long id, string owner, string type, EventListener handler, bool capture)
    {
        type = EventTypeName(type);
        var token = checked(++_nextToken);
        Check(handler.DeferredWithElements is not null || handler.InterceptWithEndpoints is not null
            ? Native.ListenWithElements(id, owner, type, token, capture)
            : Native.Listen(id, owner, type, token, capture));
        _handlers.Add(token, handler);
        return new Subscription(this, token);
    }

    private sealed class Subscription(RmlUi ui, ulong token) : IDisposable
    {
        public void Dispose()
        {
            if (ui._disposed)
                return;
            ui.Guard();
            if (ui._handlers.ContainsKey(token))
                ui.Check(Native.Unlisten(token));
        }
    }

    internal void Detach(ulong token)
    {
        if (_handlers.Remove(token, out var handler))
            handler.OnDetach?.Invoke();
    }

    internal RmlEventPropagation Receive(ulong token, RmlEvent e,
        Callbacks.EventEndpointView target, Callbacks.EventEndpointView current)
    {
        RmlContext? rootContext = null;
        if (_handlers.TryGetValue(token, out var handler))
        {
            if (handler.InterceptWithEndpoints is { } withEndpoints)
            {
                var previousScope = _activeEndpointScope;
                _activeEndpointScope = checked(++_nextEndpointScope);
                try
                {
                    return CheckPropagation(withEndpoints(e, new(handler.EndpointContext!, e, target, current, _activeEndpointScope)));
                }
                finally { _activeEndpointScope = previousScope; }
            }
            if (handler.Intercept is { } intercept)
                return CheckPropagation(intercept(e));
            if (target.Handle == RmlContext.ContextRootHandle || current.Handle == RmlContext.ContextRootHandle)
                rootContext = handler.EndpointContext;
        }
        _events.Enqueue((token, e, target.Handle, current.Handle, rootContext));
        return RmlEventPropagation.Continue;
    }

    internal void GuardEventEndpoint(ulong scope)
    {
        if (s_current != this || scope == 0 || scope != _activeEndpointScope)
            throw new InvalidOperationException("Inspect event endpoints on the dispatching thread during their listener callback.");
    }

    private static RmlEventPropagation CheckPropagation(RmlEventPropagation result) =>
        Enum.IsDefined(result) ? result : throw new InvalidOperationException("Invalid propagation choice.");

    /// <summary>Runs queued event handlers after native dispatch has ended.</summary>
    /// <remarks>Handlers run synchronously on the creating thread and may edit the DOM.</remarks>
    public void DispatchEvents()
    {
        Guard();
        if (_dispatching)
            return;
        _dispatching = true;
        try
        {
            while (_events.TryDequeue(out var pending))
            {
                if (_checkedEventCount > 0) _checkedEventCount--;
                if (!_handlers.TryGetValue(pending.Token, out var handler))
                    continue;
                if (handler.DeferredWithElements is { } withElements)
                    withElements(pending.Event, ResolveEventElements(pending.Target, pending.Current, pending.RootContext));
                else
                    handler.Deferred?.Invoke(pending.Event);
            }
        }
        finally
        {
            _dispatching = false;
        }
    }

    /// <summary>Stops native RmlUi and invalidates contexts, documents, and elements.</summary>
    /// <remarks>Dispose must run on the creating thread and callbacks must not be active.</remarks>
    public void Dispose()
    {
        if (_disposed)
            return;
        Guard();
        try
        {
            Check(Native.Stop());
        }
        finally
        {
            _disposed = true;
            s_current = null;
            _events.Clear();
            _elementOwners.Clear();
            _handlers.Clear();
            _inlineEventListeners.Clear();
            _inlineEventListenerFactory = null;
            _nativeInstanceReleases.Clear();
            _contextInstanceFactory = null;
            _eventInstanceFactory = null;
            _tweens.Clear();
            _styleParsers.Clear();
            _elementFactories.Clear();
            _customElements.Clear();
            ClearDataInstancers();
            _decoratorFactories.Clear();
            _decoratorRegistrations.Clear();
            _customDecorators.Clear();
            _filterFactories.Clear();
            _filterRegistrations.Clear();
            _customFilters.Clear();
            _fontEffectFactories.Clear();
            _fontEffectRegistrations.Clear();
            _customFontEffects.Clear();
            _managedPlugins.Clear();
            _inputs.Clear();
            _defaultTextInputHandlers.Clear();
            try
            {
                foreach (var context in _contexts.Values) context.ClearDocuments();
                foreach (var context in _contexts.Values) context.DetachProperties();
            }
            finally
            {
                foreach (var registry in _dataModelRegistries) registry.Detach();
                _dataModelRegistries.Clear();
                Properties.Clear();
                IndexedScalarSlots.Clear();
                _contexts.Clear();
                ReleaseServices();
            }
        }
    }

    internal bool IsDisposed => _disposed;
}

/// <summary>An immutable snapshot of an event at one point in native dispatch.</summary>
/// <param name="Type">The event type.</param>
/// <param name="TargetId">The target element identifier.</param>
/// <param name="Value">The event value.</param>
public readonly partial record struct RmlEvent(string Type, string TargetId, string Value);
