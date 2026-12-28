using System.Runtime.ExceptionServices;

namespace RmlUiSharp.Interop;

// Handles are session-local integers. Managed object addresses never cross the ABI.
internal sealed class StreamRegistry : IDisposable
{
    private sealed record Entry(Stream Source, long Start, bool Owned);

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

            var handle = checked(++_next);
            _streams.Add(handle, new(stream, stream.Position, owned));
            return handle;
        }
        catch
        {
            if (owned) DisposeAfterFailure(stream);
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
        return Math.Max(0, entry.Source.Length - entry.Start);
    }

    public long Position(nuint handle)
    {
        var entry = _streams[handle];
        return entry.Source.Position - entry.Start;
    }

    public bool Seek(nuint handle, long offset, SeekOrigin origin)
    {
        long position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => checked(Position(handle) + offset),
            SeekOrigin.End => checked(Length(handle) + offset),
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };
        if (position < 0 || position > Length(handle)) return false;
        var entry = _streams[handle];
        entry.Source.Position = checked(entry.Start + position);
        return true;
    }

    public unsafe nuint Read(nuint handle, byte* destination, nuint count)
    {
        var stream = _streams[handle].Source;
        nuint total = 0;
        while (total < count)
        {
            int length = (int)Math.Min(count - total, 1024 * 1024);
            int read = stream.Read(new Span<byte>(destination + total, length));
            if ((uint)read > length)
                throw new IOException("Invalid byte count returned by the stream.");
            if (read == 0) break;
            total += (nuint)read;
        }
        return total;
    }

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
