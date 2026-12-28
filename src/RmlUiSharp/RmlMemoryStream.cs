namespace RmlUiSharp;

/// <summary>Reports the active read and write capabilities of an Rml memory stream.</summary>
[Flags]
public enum RmlStreamMode
{
    /// <summary>The stream is closed.</summary>
    None = 0,
    /// <summary>The stream accepts writes.</summary>
    Write = 1,
    /// <summary>The stream supports reads.</summary>
    Read = 4
}

/// <summary>An owned, seekable asset stream with source metadata and byte buffer operations.</summary>
/// <remarks>Seeking uses .NET offset directions and is bounded to the current length. A read-only stream owns a copy of its input.</remarks>
public sealed class RmlMemoryStream : Stream
{
    private readonly MemoryStream _storage;
    private string? _sourceUrl;

    /// <summary>Creates an empty, readable and writable stream.</summary>
    /// <param name="sourceUrl">Optional source for resolving relative assets and reporting diagnostics.</param>
    /// <param name="capacity">Initial buffer capacity in bytes.</param>
    public RmlMemoryStream(string? sourceUrl = null, int capacity = 0)
    {
        _sourceUrl = ValidateSourceUrl(sourceUrl);
        _storage = new MemoryStream(capacity);
    }

    private RmlMemoryStream(ReadOnlySpan<byte> contents, string? sourceUrl)
    {
        _sourceUrl = ValidateSourceUrl(sourceUrl);
        var buffer = contents.ToArray();
        _storage = new MemoryStream(buffer, 0, buffer.Length, writable: false, publiclyVisible: true);
    }

    /// <summary>Creates a read-only stream over an owned copy of the input bytes.</summary>
    /// <param name="contents">The bytes to copy.</param>
    /// <param name="sourceUrl">Optional source for resolving relative assets and reporting diagnostics.</param>
    /// <returns>A stream positioned at the start of the copied data.</returns>
    public static RmlMemoryStream FromReadOnly(ReadOnlySpan<byte> contents, string? sourceUrl = null) => new(contents, sourceUrl);

    /// <summary>Gets or sets the source URL used by RmlUi stream loaders when no explicit override is supplied.</summary>
    public string? SourceUrl
    {
        get => _sourceUrl;
        set
        {
            EnsureOpen();
            _sourceUrl = ValidateSourceUrl(value);
        }
    }

    /// <summary>Gets the open stream's read and write flags.</summary>
    public RmlStreamMode Mode => (CanRead ? RmlStreamMode.Read : RmlStreamMode.None) |
        (CanWrite ? RmlStreamMode.Write : RmlStreamMode.None);

    /// <summary>Gets whether the open stream is at its end.</summary>
    public bool EndOfStream => Position == Length;

    /// <summary>Gets whether bytes can be read at the current position.</summary>
    public bool IsReadReady => CanRead && !EndOfStream;

    /// <summary>Gets whether bytes can be written immediately.</summary>
    public bool IsWriteReady => CanWrite;

    /// <inheritdoc/>
    public override bool CanRead => _storage.CanRead;

    /// <inheritdoc/>
    public override bool CanSeek => _storage.CanSeek;

    /// <inheritdoc/>
    public override bool CanWrite => _storage.CanWrite;

    /// <inheritdoc/>
    public override long Length => _storage.Length;

    /// <summary>Gets or sets the cursor. The cursor must remain within the current stream length.</summary>
    public override long Position
    {
        get => _storage.Position;
        set => Seek(value, SeekOrigin.Begin);
    }

    /// <inheritdoc/>
    public override void Flush() => EnsureOpen();

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count) => _storage.Read(buffer, offset, count);

    /// <inheritdoc/>
    public override int Read(Span<byte> buffer) => _storage.Read(buffer);

    /// <inheritdoc/>
    public override int ReadByte() => _storage.ReadByte();

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count) => _storage.Write(buffer, offset, count);

    /// <inheritdoc/>
    public override void Write(ReadOnlySpan<byte> buffer) => _storage.Write(buffer);

    /// <inheritdoc/>
    public override void WriteByte(byte value) => _storage.WriteByte(value);

    /// <summary>Moves the cursor within the stream. End-relative offsets follow the .NET convention, with negative offsets moving backward.</summary>
    /// <param name="offset">The signed offset from <paramref name="origin"/>.</param>
    /// <param name="origin">The origin from which to apply the offset.</param>
    /// <returns>The resulting position.</returns>
    /// <exception cref="IOException">The requested position lies outside the stream.</exception>
    public override long Seek(long offset, SeekOrigin origin)
    {
        long length = Length;
        long basis = origin switch
        {
            SeekOrigin.Begin => 0,
            SeekOrigin.Current => Position,
            SeekOrigin.End => length,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };
        if (offset < -basis || offset > length - basis)
            throw new IOException("The seek position must be within the stream.");
        return _storage.Position = basis + offset;
    }

    /// <summary>Sets the stream length, zero-filling any added bytes and clamping the cursor if needed.</summary>
    /// <param name="value">The new length in bytes.</param>
    public override void SetLength(long value) => _storage.SetLength(value);

    /// <summary>Copies available bytes at the cursor while keeping its position.</summary>
    /// <param name="destination">Receives up to its length of bytes.</param>
    /// <returns>The number of copied bytes.</returns>
    public int Peek(Span<byte> destination)
    {
        int position = (int)Position;
        int count = (int)Math.Min(destination.Length, Length - position);
        _storage.GetBuffer().AsSpan(position, count).CopyTo(destination);
        return count;
    }

    /// <summary>Shortens the stream and places the cursor at the new end.</summary>
    /// <param name="length">The desired length. A value larger than the current length leaves the stream unchanged.</param>
    /// <returns>The number of removed bytes.</returns>
    public long Truncate(long length)
    {
        EnsureWritable();
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        long previous = Length;
        if (length > previous) return 0;
        _storage.SetLength(length);
        _storage.Position = length;
        return previous - length;
    }

    /// <summary>Prepends bytes and advances the cursor by the inserted length.</summary>
    /// <param name="bytes">The prefix to copy.</param>
    /// <returns>The number of inserted bytes.</returns>
    public int PushFront(ReadOnlySpan<byte> bytes)
    {
        int previousLength = (int)Length;
        _storage.SetLength((long)previousLength + bytes.Length);
        Span<byte> buffer = _storage.GetBuffer();
        buffer[..previousLength].CopyTo(buffer[bytes.Length..]);
        bytes.CopyTo(buffer);
        _storage.Position += bytes.Length;
        return bytes.Length;
    }

    /// <summary>Appends bytes while keeping the cursor at its current position.</summary>
    /// <param name="bytes">The suffix to copy.</param>
    /// <returns>The number of inserted bytes.</returns>
    public int PushBack(ReadOnlySpan<byte> bytes)
    {
        int previousLength = (int)Length;
        _storage.SetLength((long)previousLength + bytes.Length);
        bytes.CopyTo(_storage.GetBuffer().AsSpan(previousLength));
        return bytes.Length;
    }

    /// <summary>Removes bytes from the front and moves the cursor back by the removed length, bounded to zero.</summary>
    /// <param name="count">The number of bytes to remove, limited to the stream length.</param>
    /// <returns>The number of removed bytes.</returns>
    public long PopFront(long count)
    {
        long previousPosition = Position;
        long removed = Erase(0, count);
        _storage.Position = Math.Max(0, previousPosition - removed);
        return removed;
    }

    /// <summary>Removes bytes from the back and places the cursor at the new end.</summary>
    /// <param name="count">The number of bytes to remove, limited to the stream length.</param>
    /// <returns>The number of removed bytes.</returns>
    public long PopBack(long count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        long length = Length;
        return Truncate(length - Math.Min(count, length));
    }

    /// <summary>Removes a range of bytes and clamps the cursor if the new end precedes it.</summary>
    /// <param name="offset">The start of the range, between zero and the stream length.</param>
    /// <param name="count">The number of bytes to remove, limited to the available bytes after <paramref name="offset"/>.</param>
    /// <returns>The number of removed bytes.</returns>
    public long Erase(long offset, long count)
    {
        EnsureWritable();
        int length = (int)Length;
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, length);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        int start = (int)offset;
        int removed = (int)Math.Min(count, length - start);
        Span<byte> buffer = _storage.GetBuffer().AsSpan(0, length);
        buffer[(start + removed)..].CopyTo(buffer[start..]);
        _storage.SetLength(length - removed);
        return removed;
    }

    /// <summary>Copies bytes at the cursor to another stream and advances the cursor.</summary>
    /// <param name="destination">A distinct, writable stream owned by the caller.</param>
    /// <param name="count">The maximum number of bytes to copy.</param>
    /// <returns>The number of bytes transferred before reaching the limit or the end of this stream.</returns>
    public long ReadTo(Stream destination, long count)
    {
        EnsureOpen();
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite || ReferenceEquals(this, destination))
            throw new ArgumentException("Expected a writable destination other than this stream.", nameof(destination));
        return Transfer(this, destination, count);
    }

    /// <summary>Writes bytes from another stream at the current cursor and advances both cursors.</summary>
    /// <param name="source">A distinct, readable stream owned by the caller.</param>
    /// <param name="count">The maximum number of bytes to copy.</param>
    /// <returns>The number of bytes transferred before reaching the limit or the end of the source.</returns>
    public long WriteFrom(Stream source, long count)
    {
        EnsureWritable();
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead || ReferenceEquals(this, source))
            throw new ArgumentException("Expected a readable source other than this stream.", nameof(source));
        return Transfer(source, this, count);
    }

    /// <summary>Returns an independent copy of the complete contents without moving the cursor.</summary>
    public byte[] ToArray()
    {
        EnsureOpen();
        return _storage.ToArray();
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing) _storage.Dispose();
        base.Dispose(disposing);
    }

    private static long Transfer(Stream source, Stream destination, long count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        Span<byte> buffer = stackalloc byte[1024];
        long remaining = count;
        while (remaining > 0)
        {
            int requested = (int)Math.Min(remaining, buffer.Length);
            int actual = source.Read(buffer[..requested]);
            if ((uint)actual > requested) throw new IOException("The source returned an invalid byte count.");
            if (actual == 0) break;
            destination.Write(buffer[..actual]);
            remaining -= actual;
        }
        return count - remaining;
    }

    private void EnsureOpen() => ObjectDisposedException.ThrowIf(!CanRead, this);

    private void EnsureWritable()
    {
        EnsureOpen();
        if (!CanWrite) throw new NotSupportedException("The stream is read-only.");
    }

    private static string? ValidateSourceUrl(string? sourceUrl)
    {
        if (sourceUrl is { Length: 0 } || sourceUrl?.Contains('\0') == true)
            throw new ArgumentException("Expected a non-empty source URL without a null character.", nameof(sourceUrl));
        return sourceUrl;
    }
}
