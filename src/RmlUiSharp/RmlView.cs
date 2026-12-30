using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace RmlUiSharp;

/// <summary>A document bound to a C# view model and its attributed event handlers.</summary>
/// <typeparam name="T">The type declaring the model's bound properties and handlers.</typeparam>
/// <remarks>Dispose on the UI thread to close the document and unregister its model. The caller owns the C# object.</remarks>
public sealed class RmlView<T> : IDisposable where T : class
{
    private readonly RmlDataModel _model;
    private readonly IDisposable _events;
    private bool _disposed;

    internal RmlView(T source, RmlDataModel model, RmlDocument document, IDisposable events)
        => (ViewModel, _model, Document, _events) = (source, model, document, events);

    /// <summary>Gets the instance supplying properties and receiving events.</summary>
    public T ViewModel { get; }

    /// <summary>Gets the underlying document for DOM queries and advanced operations.</summary>
    public RmlDocument Document { get; }

    /// <summary>Shows this view and returns it for chaining.</summary>
    public RmlView<T> Show(bool modal = false)
    {
        Document.Show(modal);
        return this;
    }

    /// <summary>Shows this view with explicit modality, focus and scroll behavior.</summary>
    /// <param name="modal">Whether to set, clear or retain the document's modal state.</param>
    /// <param name="focus">Which element receives focus when the view is shown.</param>
    /// <param name="scroll">Whether to scroll the focused element into view.</param>
    /// <returns>This view.</returns>
    public RmlView<T> Show(RmlModalFlag modal, RmlFocusFlag focus, RmlScrollFlag scroll = RmlScrollFlag.Auto)
    {
        Document.Show(modal, focus, scroll);
        return this;
    }

    /// <summary>Hides the view without losing its state or event subscriptions.</summary>
    public RmlView<T> Hide()
    {
        Document.Hide();
        return this;
    }

    /// <summary>Removes the event handlers, closes the document and releases the RML model name.</summary>
    public void Dispose()
    {
        if (_disposed || Document.Context.IsDisposed) return;
        Document.Context.Guard();
        try { _events.Dispose(); }
        finally
        {
            try { Document.Dispose(); }
            finally { _model.Dispose(); }
        }
        _disposed = true;
    }
}

public sealed partial class RmlContext
{
    private const DynamicallyAccessedMemberTypes ViewMembers =
        DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicMethods;

    /// <summary>Loads a bound view from a path using the configured RmlUi file interface.</summary>
    /// <remarks>The returned view owns the RML model name until disposal. Use <see cref="RmlView{T}.Show(bool)"/> to display it.</remarks>
    public RmlView<T> LoadView<[DynamicallyAccessedMembers(ViewMembers)] T>(string path, T viewModel) where T : class =>
        LoadViewCore(path, viewModel, CreateDataModel(viewModel), null, static (context, file, _) => context.LoadDocument(file));

    /// <summary>Loads a bound view from a path using the model name specified in the document's data-model attribute.</summary>
    /// <remarks>The explicit model name takes precedence over <see cref="RmlModelAttribute"/>. The view owns the name until disposal.</remarks>
    public RmlView<T> LoadViewWithModelName<[DynamicallyAccessedMembers(ViewMembers)] T>(
        string path, T viewModel, string modelName) where T : class =>
        LoadViewCore(path, viewModel, CreateDataModel(modelName, viewModel), null, static (context, file, _) => context.LoadDocument(file));

    /// <summary>Loads a bound view from the absolute path of an RML file.</summary>
    public RmlView<T> LoadView<[DynamicallyAccessedMembers(ViewMembers)] T>(FileInfo file, T viewModel) where T : class
    {
        ArgumentNullException.ThrowIfNull(file);
        return LoadView(file.FullName, viewModel);
    }

    /// <summary>Loads a bound view from the absolute path of an RML file using an explicit model name.</summary>
    public RmlView<T> LoadViewWithModelName<[DynamicallyAccessedMembers(ViewMembers)] T>(
        FileInfo file, T viewModel, string modelName) where T : class
    {
        ArgumentNullException.ThrowIfNull(file);
        return LoadViewWithModelName(file.FullName, viewModel, modelName);
    }

    /// <summary>Loads a bound view from the current stream position and leaves the stream open.</summary>
    public RmlView<T> LoadView<[DynamicallyAccessedMembers(ViewMembers)] T>(Stream stream, T viewModel, string? sourceUrl = null) where T : class =>
        LoadViewCore(stream, viewModel, CreateDataModel(viewModel), sourceUrl, static (context, input, url) => context.LoadDocument(input, url));

    /// <summary>Loads a bound view with an explicit model name from the current stream position and leaves the stream open.</summary>
    public RmlView<T> LoadViewWithModelName<[DynamicallyAccessedMembers(ViewMembers)] T>(
        Stream stream, T viewModel, string modelName, string? sourceUrl = null) where T : class =>
        LoadViewCore(stream, viewModel, CreateDataModel(modelName, viewModel), sourceUrl, static (context, input, url) => context.LoadDocument(input, url));

    /// <summary>Parses an RML string and binds the supplied view model and its event handlers.</summary>
    public RmlView<T> LoadViewFromMemory<[DynamicallyAccessedMembers(ViewMembers)] T>(
        [StringSyntax(StringSyntaxAttribute.Xml)] string markup, T viewModel, string sourceUrl = MemorySource) where T : class =>
        LoadViewCore(markup, viewModel, CreateDataModel(viewModel), sourceUrl, static (context, text, url) => context.LoadDocumentFromMemory(text, url!));

    /// <summary>Parses an RML string and binds the supplied view model and its event handlers using an explicit model name.</summary>
    /// <remarks>The model name must match the document's data-model attribute and takes precedence over <see cref="RmlModelAttribute"/>.</remarks>
    public RmlView<T> LoadViewFromMemoryWithModelName<[DynamicallyAccessedMembers(ViewMembers)] T>(
        [StringSyntax(StringSyntaxAttribute.Xml)] string markup, T viewModel, string modelName, string sourceUrl = MemorySource) where T : class =>
        LoadViewCore(markup, viewModel, CreateDataModel(modelName, viewModel), sourceUrl, static (context, text, url) => context.LoadDocumentFromMemory(text, url!));

    /// <summary>Loads a bound view directly from a span of UTF-8 encoded RML. The span is not retained.</summary>
    public RmlView<T> LoadViewFromMemory<[DynamicallyAccessedMembers(ViewMembers)] T>(
        ReadOnlySpan<byte> markup, T viewModel, string sourceUrl = MemorySource) where T : class =>
        LoadViewCore(markup, viewModel, CreateDataModel(viewModel), sourceUrl, static (context, bytes, url) => context.LoadDocumentFromMemory(bytes, url!));

    /// <summary>Loads a bound view with an explicit model name from a span of UTF-8 encoded RML. The span is not retained.</summary>
    public RmlView<T> LoadViewFromMemoryWithModelName<[DynamicallyAccessedMembers(ViewMembers)] T>(
        ReadOnlySpan<byte> markup, T viewModel, string modelName, string sourceUrl = MemorySource) where T : class =>
        LoadViewCore(markup, viewModel, CreateDataModel(modelName, viewModel), sourceUrl, static (context, bytes, url) => context.LoadDocumentFromMemory(bytes, url!));

    /// <summary>Loads a bound view from a slice of UTF-8 encoded RML.</summary>
    [OverloadResolutionPriority(-1)]
    public RmlView<T> LoadViewFromMemory<[DynamicallyAccessedMembers(ViewMembers)] T>(
        ReadOnlyMemory<byte> markup, T viewModel, string sourceUrl = MemorySource) where T : class =>
        LoadViewFromMemory(markup.Span, viewModel, sourceUrl);

    /// <summary>Loads a bound view with an explicit model name from a slice of UTF-8 encoded RML.</summary>
    [OverloadResolutionPriority(-1)]
    public RmlView<T> LoadViewFromMemoryWithModelName<[DynamicallyAccessedMembers(ViewMembers)] T>(
        ReadOnlyMemory<byte> markup, T viewModel, string modelName, string sourceUrl = MemorySource) where T : class =>
        LoadViewFromMemoryWithModelName(markup.Span, viewModel, modelName, sourceUrl);

    private RmlView<T> LoadViewCore<TSource, [DynamicallyAccessedMembers(ViewMembers)] T>(
        TSource source, T viewModel, RmlDataModel model, string? url, Func<RmlContext, TSource, string?, RmlDocument> load)
        where TSource : allows ref struct where T : class
    {
        RmlDocument? document = null;
        try
        {
            document = load(this, source, url);
            return new(viewModel, model, document, document.BindEvents(viewModel));
        }
        catch
        {
            try { document?.Dispose(); }
            finally { model.Dispose(); }
            throw;
        }
    }
}
