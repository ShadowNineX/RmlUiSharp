using System.Runtime.CompilerServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Owns a native collection of stylesheet rules and media blocks.</summary>
/// <remarks>Each document receives its own copy when a container is installed. Dispose the container on its session thread.</remarks>
public sealed class RmlStyleSheetContainer : IDisposable
{
    private readonly RmlUi _owner;
    private long _handle;

    internal RmlStyleSheetContainer(RmlUi owner, long handle) => (_owner, _handle) = (owner, handle);

    internal long GetHandle(RmlUi ui)
    {
        ObjectDisposedException.ThrowIf(_handle == 0 || _owner.IsDisposed, this);
        if (_owner != ui) throw new ArgumentException("The stylesheet container belongs to another RmlUi session.", nameof(ui));
        _owner.Guard();
        return _handle;
    }

    /// <summary>Creates a new container with this container's rules followed by the other container's rules.</summary>
    public RmlStyleSheetContainer Combine(RmlStyleSheetContainer other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new(_owner, _owner.Check(Native.CombineSheetContainers(GetHandle(_owner), other.GetHandle(_owner))));
    }

    /// <summary>Appends another container's rules to this container.</summary>
    /// <remarks>Merge before compiling this container. Rules of equal specificity in the other container take precedence.</remarks>
    public RmlStyleSheetContainer Merge(RmlStyleSheetContainer other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var target = GetHandle(_owner);
        var source = other.GetHandle(_owner);
        if (_owner.Check(Native.HasStyleSheet(1, target)) != 0)
            throw new InvalidOperationException("Cannot merge into a compiled stylesheet container.");
        _owner.Check(Native.MergeSheetContainer(target, source));
        return this;
    }

    /// <summary>Replaces this container's rules with UTF-8 RCSS read from the stream's current position.</summary>
    /// <remarks>The stream is borrowed. The replacement is uncompiled. A failed load preserves the current rules and compilation.</remarks>
    /// <param name="stream">Readable input stream.</param>
    /// <param name="sourceUrl">Base URL for diagnostics and relative resources. Overrides an <see cref="RmlMemoryStream"/> source URL or <see cref="FileStream"/> name when supplied.</param>
    /// <param name="beginLineNumber">The source line number for the first line.</param>
    /// <returns>The previous container contents, including any compiled sheet. Dispose the returned container on its session thread.</returns>
    public RmlStyleSheetContainer Reload(Stream stream, string? sourceUrl = null, int beginLineNumber = 1)
    {
        GetHandle(_owner);
        return ExchangeContents(_owner.LoadStyleSheet(stream, sourceUrl, beginLineNumber));
    }

    /// <summary>Replaces this container's rules with an RCSS string using an optional source URL and starting line number.</summary>
    /// <remarks>The replacement is uncompiled. A failed load preserves the current rules and compilation.</remarks>
    /// <returns>The previous container contents, including any compiled sheet. Dispose the returned container on its session thread.</returns>
    public RmlStyleSheetContainer ReloadFromMemory(string rcss, string? sourceUrl = null, int beginLineNumber = 1)
    {
        GetHandle(_owner);
        return ExchangeContents(_owner.LoadStyleSheetFromMemory(rcss, sourceUrl, beginLineNumber));
    }

    /// <summary>Replaces this container's rules with UTF-8 RCSS without retaining the supplied buffer.</summary>
    /// <remarks>The replacement is uncompiled. A failed load preserves the current rules and compilation.</remarks>
    /// <returns>The previous container contents, including any compiled sheet. Dispose the returned container on its session thread.</returns>
    public RmlStyleSheetContainer ReloadFromMemory(ReadOnlySpan<byte> rcss, string? sourceUrl = null, int beginLineNumber = 1)
    {
        GetHandle(_owner);
        return ExchangeContents(_owner.LoadStyleSheetFromMemory(rcss, sourceUrl, beginLineNumber));
    }

    /// <summary>Replaces this container's rules with a slice of UTF-8 RCSS stored in managed memory.</summary>
    /// <remarks>The replacement is uncompiled. A failed load preserves the current rules and compilation.</remarks>
    /// <returns>The previous container contents, including any compiled sheet. Dispose the returned container on its session thread.</returns>
    [OverloadResolutionPriority(-1)]
    public RmlStyleSheetContainer ReloadFromMemory(ReadOnlyMemory<byte> rcss, string? sourceUrl = null, int beginLineNumber = 1) =>
        ReloadFromMemory(rcss.Span, sourceUrl, beginLineNumber);

    private RmlStyleSheetContainer ExchangeContents(RmlStyleSheetContainer loaded)
    {
        // Loading has checked native and callback failures. Release of the previous
        // rules can also invoke user callbacks, so return ownership without releasing them here.
        (_handle, loaded._handle) = (loaded._handle, _handle);
        return loaded;
    }

    /// <summary>Updates the compiled sheet for the context's current dimensions, density and theme.</summary>
    /// <returns>Whether the active compiled sheet changed.</returns>
    public bool UpdateCompiledStyleSheet(RmlContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var handle = GetHandle(_owner);
        context.Guard();
        if (context.Ui != _owner) throw new ArgumentException("The context belongs to another RmlUi session.", nameof(context));
        return _owner.Check(Native.UpdateCompiledStyleSheet(handle, context.Name)) != 0;
    }

    /// <summary>Gets a view of the compiled sheet, or null until one has been compiled.</summary>
    public RmlStyleSheet? GetCompiledStyleSheet() => RmlStyleSheet.FromContainer(this, _owner);

    /// <summary>Snapshots parsed media features and their status from the latest compilation of this container.</summary>
    public RmlMediaQuerySnapshot GetMediaQueries() => RmlMediaQuerySnapshot.Read(_owner, GetHandle(_owner), false);

    /// <summary>Snapshots the conditions and match status for every parsed block, including base rules.</summary>
    public RmlMediaBlockSnapshot GetMediaBlocks() => RmlMediaBlockSnapshot.Read(_owner, GetHandle(_owner), false);

    /// <summary>Opens the rules of one parsed block, regardless of its current match status.</summary>
    /// <param name="index">Index from <see cref="GetMediaBlocks"/> for the current container contents.</param>
    /// <returns>A read-only stylesheet view to dispose when finished.</returns>
    public RmlMediaBlockStyleSheet OpenMediaBlockStyleSheet(int index) =>
        RmlMediaBlockStyleSheet.Open(_owner, GetHandle(_owner), false, index);

    /// <summary>Releases this container. Session disposal also releases any remaining native containers.</summary>
    public void Dispose()
    {
        if (_handle == 0) return;
        if (!_owner.IsDisposed) _owner.Guard();
        var handle = _handle;
        _handle = 0;
        if (!_owner.IsDisposed) _owner.Check(Native.ReleaseStyleSheetContainer(handle));
    }
}

public sealed partial class RmlUi
{
    private RmlStyleSheetContainer FinishStyleSheet(long result)
    {
        try { return new(this, Check(result)); }
        catch when (result > 0)
        {
            // A callback can fail after native parsing has already returned an owned container.
            Native.ReleaseStyleSheetContainer(result);
            TakeCallbackError();
            throw;
        }
    }

    private static string StyleSource(string? sourceUrl) => sourceUrl is null ? "" : RmlContext.SourceUrl(sourceUrl);

    /// <summary>Loads an RCSS file through the configured file interface.</summary>
    public RmlStyleSheetContainer LoadStyleSheet(string path)
    {
        Guard();
        return FinishStyleSheet(Native.LoadStyleSheet(Utf8Name(path)));
    }

    /// <summary>Loads an RCSS file using its absolute path through the configured file interface.</summary>
    public RmlStyleSheetContainer LoadStyleSheet(FileInfo file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return LoadStyleSheet(file.FullName);
    }

    /// <summary>Reads UTF-8 RCSS from a stream's current position. The caller retains ownership.</summary>
    /// <param name="stream">Readable input stream.</param>
    /// <param name="sourceUrl">Base URL for diagnostics and relative resources. Overrides an <see cref="RmlMemoryStream"/> source URL or <see cref="FileStream"/> name when supplied.</param>
    /// <param name="beginLineNumber">The source line number for the first line.</param>
    public RmlStyleSheetContainer LoadStyleSheet(Stream stream, string? sourceUrl = null, int beginLineNumber = 1)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(beginLineNumber);
        string source;
        nuint handle;
        using (EnterCallback())
        {
            source = RmlContext.StreamSourceUrl(stream, sourceUrl);
            handle = Streams.Open(stream, owned: false);
        }
        try { return FinishStyleSheet(Native.LoadStyleSheetStream(handle, source, beginLineNumber)); }
        finally { Streams.Close(handle); }
    }

    /// <summary>Parses an RCSS string using an optional source URL and starting line number.</summary>
    public RmlStyleSheetContainer LoadStyleSheetFromMemory(string rcss, string? sourceUrl = null, int beginLineNumber = 1)
    {
        Guard();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(beginLineNumber);
        return FinishStyleSheet(Native.LoadStyleSheetText(Text(rcss), StyleSource(sourceUrl), beginLineNumber));
    }

    /// <summary>Parses UTF-8 RCSS bytes without retaining the supplied buffer.</summary>
    public RmlStyleSheetContainer LoadStyleSheetFromMemory(ReadOnlySpan<byte> rcss, string? sourceUrl = null, int beginLineNumber = 1)
    {
        Guard();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(beginLineNumber);
        if (rcss.Contains((byte)0)) throw new ArgumentException("Embedded NUL characters are not supported.", nameof(rcss));
        return FinishStyleSheet(Native.LoadStyleSheetMemory(rcss, (nuint)rcss.Length, StyleSource(sourceUrl), beginLineNumber));
    }

    /// <summary>Parses a slice of UTF-8 RCSS stored in managed memory.</summary>
    [OverloadResolutionPriority(-1)]
    public RmlStyleSheetContainer LoadStyleSheetFromMemory(ReadOnlyMemory<byte> rcss, string? sourceUrl = null, int beginLineNumber = 1) =>
        LoadStyleSheetFromMemory(rcss.Span, sourceUrl, beginLineNumber);

    /// <summary>Clears the native cache of loaded stylesheets.</summary>
    public RmlUi ClearStyleSheetCache()
    {
        Guard();
        Check(Native.ClearStyleSheetCache());
        return this;
    }

    /// <summary>Clears the native cache of loaded templates.</summary>
    public RmlUi ClearTemplateCache()
    {
        Guard();
        Check(Native.ClearTemplateCache());
        return this;
    }
}

public sealed partial class RmlDocument
{
    /// <summary>Gets an independent copy of the document's stylesheet container, or null if none is installed.</summary>
    public RmlStyleSheetContainer? GetStyleSheetContainer()
    {
        var result = Context.Ui.Check(Native.DocumentStyleSheetContainer(Root.Id));
        return result == 0 ? null : new(Context.Ui, result);
    }

    /// <summary>Installs a separate copy of a container for this document and its context.</summary>
    public RmlDocument SetStyleSheetContainer(RmlStyleSheetContainer container)
    {
        ArgumentNullException.ThrowIfNull(container);
        Context.Ui.Check(Native.SetDocumentStyleSheetContainer(Root.Id, container.GetHandle(Context.Ui)));
        return this;
    }

    /// <summary>Removes the document's stylesheet container and returns this document.</summary>
    /// <remarks>The next context update recalculates styles and layout. Inline styles and separately owned containers remain available.</remarks>
    public RmlDocument ClearStyleSheetContainer()
    {
        Context.Ui.Check(Native.SetDocumentStyleSheetContainer(Root.Id, 0));
        return this;
    }

    /// <summary>Gets a view of the document's compiled stylesheet, or null when none is available.</summary>
    public RmlStyleSheet? GetStyleSheet() => Root.GetStyleSheet();

    /// <summary>Snapshots parsed media features and their status from the latest compilation for this document.</summary>
    /// <remarks>A document without a stylesheet container returns an uncompiled, empty snapshot.</remarks>
    public RmlMediaQuerySnapshot GetMediaQueries() => RmlMediaQuerySnapshot.Read(Context.Ui, Root.Id, true);

    /// <summary>Snapshots the conditions and match status for every parsed block in this document's stylesheet.</summary>
    public RmlMediaBlockSnapshot GetMediaBlocks() => RmlMediaBlockSnapshot.Read(Context.Ui, Root.Id, true);

    /// <summary>Opens the rules of one parsed block, regardless of whether it matches the document's context.</summary>
    /// <param name="index">Index from <see cref="GetMediaBlocks"/> for the currently installed stylesheet.</param>
    /// <returns>A read-only stylesheet view to dispose when finished.</returns>
    public RmlMediaBlockStyleSheet OpenMediaBlockStyleSheet(int index) =>
        RmlMediaBlockStyleSheet.Open(Context.Ui, Root.Id, true, index);
}

public sealed partial class RmlElement
{
    /// <summary>Gets a view of the owning document's compiled stylesheet, or null when none is available.</summary>
    public RmlStyleSheet? GetStyleSheet() => RmlStyleSheet.FromElement(this, Ui);
}
