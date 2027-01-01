using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlContext
{
    private const string MemorySource = "[document from memory]";
    private readonly Dictionary<long, RmlDocument> _documents = [];

    private RmlDocument TrackDocument(long id)
    {
        if (!_documents.TryGetValue(id, out var document))
            _documents.Add(id, document = new(this, id));
        return document;
    }

    private RmlDocument FinishLoading(long result)
    {
        try { return TrackDocument(Ui.Check(result)); }
        catch when (result > 0)
        {
            // RmlUi can return a partially parsed document when a managed stream or
            // resource callback failed. Close it before rethrowing the original error.
            Ui.DiscardDocument(result);
            throw;
        }
    }

    internal void ForgetDocument(long id) => _documents.Remove(id);

    /// <summary>Loads an RML file through the configured file interface, resolving relative URLs from its path.</summary>
    public RmlDocument LoadDocument(string path)
    {
        Guard();
        return FinishLoading(Native.Load(Name, "", RmlUi.Utf8Name(path), true));
    }

    /// <summary>Loads an RML file by absolute path.</summary>
    public RmlDocument LoadDocument(FileInfo file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return LoadDocument(file.FullName);
    }

    /// <summary>Loads an RML file through the same file interface as <see cref="LoadDocument(string)"/>.</summary>
    public RmlDocument LoadFile(string path) => LoadDocument(path);

    /// <summary>Reads an RML stream from its current position. The caller retains ownership.</summary>
    /// <param name="stream">Readable UTF-8 data, including non-seekable streams.</param>
    /// <param name="sourceUrl">Base for relative assets. Overrides the source of an <see cref="RmlMemoryStream"/> or <see cref="FileStream"/> when supplied.</param>
    public RmlDocument LoadDocument(Stream stream, string? sourceUrl = null) => LoadDocumentCore(stream, sourceUrl, null);

    /// <summary>Reads one length-delimited UTF-8 RML document from the stream's current position.</summary>
    /// <param name="stream">The caller-owned readable stream, including non-seekable streams.</param>
    /// <param name="sourceUrl">Base for relative assets. Pass null to use the stream's source metadata or the default label.</param>
    /// <param name="byteCount">The positive number of bytes in the document segment.</param>
    /// <remarks>On success, the cursor advances by <paramref name="byteCount"/> and leaves subsequent bytes unread. The stream stays open.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="byteCount"/> is zero or negative.</exception>
    /// <exception cref="EndOfStreamException">The stream ends before the complete segment is available.</exception>
    /// <exception cref="IOException">The backing position of a seekable stream changes outside the loader while it is reading the segment.</exception>
    public RmlDocument LoadDocument(Stream stream, string? sourceUrl, int byteCount) => LoadDocumentCore(stream, sourceUrl, byteCount);

    private RmlDocument LoadDocumentCore(Stream stream, string? sourceUrl, int? byteCount)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(stream);
        if (byteCount is { } count) ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count, nameof(byteCount));
        string source;
        nuint handle;
        using (Ui.EnterCallback())
        {
            source = StreamSourceUrl(stream, sourceUrl, MemorySource);
            handle = byteCount is { } length ? Ui.Streams.OpenBorrowedSegment(stream, length) : Ui.Streams.Open(stream, owned: false);
        }
        try { return FinishLoading(Native.LoadDocumentStream(Name, handle, source)); }
        finally { Ui.Streams.Close(handle); }
    }

    /// <summary>Parses an RML string and uses the source URL for diagnostics and relative resource resolution.</summary>
    public RmlDocument LoadDocumentFromMemory([StringSyntax(StringSyntaxAttribute.Xml)] string markup, string sourceUrl = MemorySource)
    {
        Guard();
        return FinishLoading(Native.Load(Name, RmlUi.Utf8Name(markup), SourceUrl(sourceUrl), false));
    }

    /// <summary>Parses UTF-8 RML bytes with a native memory stream. No reference to the buffer is retained.</summary>
    public unsafe RmlDocument LoadDocumentFromMemory(ReadOnlySpan<byte> markup, string sourceUrl = MemorySource)
    {
        Guard();
        if (markup.IsEmpty || markup.Contains((byte)0))
            throw new ArgumentException("Expected non-empty UTF-8 RML without embedded NUL.", nameof(markup));
        fixed (byte* data = markup)
            return FinishLoading(Native.LoadStream(Name, data, (nuint)markup.Length, SourceUrl(sourceUrl)));
    }

    /// <summary>Parses a slice of UTF-8 RML stored in managed memory.</summary>
    [OverloadResolutionPriority(-1)]
    public RmlDocument LoadDocumentFromMemory(ReadOnlyMemory<byte> markup, string sourceUrl = MemorySource) =>
        LoadDocumentFromMemory(markup.Span, sourceUrl);

    // Call inside the session's callback scope because FileStream.Name is virtual.
    internal static string StreamSourceUrl(Stream stream, string? sourceUrl, string? fallback = null)
    {
        var source = sourceUrl ?? (stream as RmlMemoryStream)?.SourceUrl ?? (stream as FileStream)?.Name ?? fallback;
        return source is null ? "" : SourceUrl(source);
    }

    internal static string SourceUrl(string sourceUrl)
    {
        RmlUi.Utf8Name(sourceUrl);
        // Match StreamFile::Open's drive-letter escaping for documents loaded into StreamMemory.
        return sourceUrl.Length >= 3 && char.IsAsciiLetter(sourceUrl[0]) && sourceUrl[1] == ':' &&
            sourceUrl[2] is '/' or '\\' ? sourceUrl.Replace(':', '|').Replace('\\', '/') : sourceUrl;
    }

    /// <summary>Gets the number of loaded documents, including hidden documents.</summary>
    public int DocumentCount
    {
        get { Guard(); return checked((int)Ui.Check(Native.DocumentCount(Name))); }
    }

    /// <summary>Looks up a document by its body element ID.</summary>
    public RmlDocument? GetDocument(string id)
    {
        Guard();
        var result = Ui.Check(Native.DocumentById(Name, RmlUi.Utf8Text(id)));
        return result == 0 ? null : TrackDocument(result);
    }

    /// <summary>Gets the document at a zero-based index in this context.</summary>
    public RmlDocument GetDocument(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, DocumentCount);
        return TrackDocument(Ui.Check(Native.DocumentAt(Name, index)));
    }

    /// <summary>Closes a document belonging to this context.</summary>
    public RmlContext UnloadDocument(RmlDocument document)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(document);
        if (document.Context != this)
            throw new ArgumentException("The document belongs to another context.", nameof(document));
        document.Close();
        return this;
    }

    /// <summary>Closes all documents and invalidates their element handles immediately.</summary>
    public RmlContext UnloadAllDocuments()
    {
        Guard();
        var result = Native.UnloadAll(Name);
        if (result >= 0)
        {
            foreach (var document in _documents.Values)
                document.Invalidate();
            _documents.Clear();
        }
        Ui.Check(result);
        return this;
    }

    /// <summary>Gets or sets the base element tag used when parsing subsequent documents.</summary>
    /// <seealso cref="RmlUi.RegisterDocumentRootTag(string)"/>
    public string DocumentsBaseTag
    {
        get { Guard(); return Ui.Read(Native.DocumentsBaseTag(Name)); }
        set { Guard(); Ui.Check(Native.SetDocumentsBaseTag(Name, RmlUi.Name(value))); }
    }
}
