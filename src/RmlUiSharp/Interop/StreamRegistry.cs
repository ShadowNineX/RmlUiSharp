using System.Runtime.ExceptionServices;

namespace RmlUiSharp.Interop;

// Handles are session-local integers. Managed object addresses never cross the ABI.
internal sealed class StreamRegistry : IDisposable
{
    private sealed record Entry(Stream Source, long Start, bool Owned, int? ByteCount = null)
    {
        public long SegmentOffset { get; set; }
    }

    private readonly Dictionary<nuint, Entry> _streams = [];
    private nuint _next;

    public nuint Open(Stream stream, bool owned)
    {
        ArgumentNullException.ThrowIfNull(stream);
        try
        {
            if (!stream.CanRead)
                throw new ArgumentException("Expected a readable stream.", nameof(stream));

            if (!stream.CanSeek)
            {
                // Rml::Stream requires Length and Seek. Buffer only forward-only sources.
                bool ownsSource = owned;
                owned = false;
                stream = Buffer(stream, ownsSource);
                owned = true;
            }

            return Register(new(stream, stream.Position, owned));
        }
        catch
        {
            if (owned) DisposeAfterFailure(stream);
            throw;
        }
    }

    public nuint OpenBorrowedSegment(Stream stream, int byteCount)
    {
        if (!stream.CanRead)
            throw new ArgumentException("Expected a readable stream.", nameof(stream));

        if (stream.CanSeek)
        {
            long start = stream.Position;
            if (stream.Length - start < byteCount) throw DocumentSegmentEnded();
            return Register(new(stream, start, Owned: false, ByteCount: byteCount));
        }

        return Open(BufferSegment(stream, byteCount), owned: true);
    }

    private nuint Register(Entry entry)
    {
        var handle = checked(++_next);
        _streams.Add(handle, entry);
        return handle;
    }

    private static MemoryStream BufferSegment(Stream source, int byteCount)
    {
        var buffer = new MemoryStream();
        try
        {
            Span<byte> scratch = stackalloc byte[4096];
            while (byteCount > 0)
            {
                var chunk = scratch[..Math.Min(byteCount, scratch.Length)];
                source.ReadExactly(chunk);
                buffer.Write(chunk);
                byteCount -= chunk.Length;
            }
            buffer.Position = 0;
            return buffer;
        }
        catch
        {
            buffer.Dispose();
            throw;
        }
    }

    private static MemoryStream Buffer(Stream source, bool owned)
    {
        MemoryStream? buffer = null;
        try
        {
            buffer = new();
            source.CopyTo(buffer);
            if (owned)
            {
                owned = false;
                source.Dispose();
            }
            buffer.Position = 0;
            return buffer;
        }
        catch
        {
            buffer?.Dispose();
            if (owned) DisposeAfterFailure(source);
            throw;
        }
    }

    private static void DisposeAfterFailure(Stream stream)
    {
        try { stream.Dispose(); }
        catch (Exception) { /* Preserve the operation's original failure. */ }
    }

    public long Length(nuint handle)
    {
        var entry = _streams[handle];
        if (entry.ByteCount is not { } byteCount) return Math.Max(0, entry.Source.Length - entry.Start);
        GetPosition(entry);
        return byteCount;
    }

    public long Position(nuint handle) => GetPosition(_streams[handle]);

    private static long GetPosition(Entry entry)
    {
        long position = entry.Source.Position - entry.Start;
        if (entry.ByteCount is not null && position != entry.SegmentOffset)
            throw new IOException("The stream position changed while loading a bounded document segment.");
        return position;
    }

    public bool Seek(nuint handle, long offset, SeekOrigin origin)
    {
        var entry = _streams[handle];
        long? segmentPosition = entry.ByteCount is not null ? GetPosition(entry) : null;
        long position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => checked((segmentPosition ?? GetPosition(entry)) + offset),
            SeekOrigin.End => checked((entry.ByteCount ?? Length(handle)) + offset),
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };
        if (position < 0 || position > (entry.ByteCount ?? Length(handle))) return false;
        entry.Source.Position = checked(entry.Start + position);
        if (segmentPosition is not null)
        {
            entry.SegmentOffset = position;
            GetPosition(entry);
        }
        return true;
    }

    public unsafe nuint Read(nuint handle, byte* destination, nuint count)
    {
        var entry = _streams[handle];
        var stream = entry.Source;
        if (entry.ByteCount is { } limit)
            count = Math.Min(count, (nuint)(limit - GetPosition(entry)));
        nuint total = 0;
        while (total < count)
        {
            int length = (int)Math.Min(count - total, 1024 * 1024);
            int read = stream.Read(new Span<byte>(destination + total, length));
            if ((uint)read > length)
                throw new IOException("Invalid byte count returned by the stream.");
            if (read == 0)
            {
                if (entry.ByteCount is not null) throw DocumentSegmentEnded();
                break;
            }
            total += (nuint)read;
            if (entry.ByteCount is not null)
            {
                entry.SegmentOffset += read;
                GetPosition(entry);
            }
        }
        return total;
    }

    private static EndOfStreamException DocumentSegmentEnded() => new("The stream ended before all document bytes were read.");

    public void Close(nuint handle)
    {
        if (_streams.Remove(handle, out var entry) && entry.Owned)
            entry.Source.Dispose();
    }

    public void Dispose()
    {
        ExceptionDispatchInfo? failure = null;
        foreach (var handle in _streams.Keys.ToArray())
        {
            try { Close(handle); }
            catch (Exception ex) { failure ??= ExceptionDispatchInfo.Capture(ex); }
        }
        failure?.Throw();
    }
}
