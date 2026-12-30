namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class FileStreamOwnershipTests
{
    [Fact]
    public void VirtualFileLengthAndTellAreRelativeToTheProvidersInitialPosition()
    {
        const string path = "views/航空.rcss";
        const int offset = 256;
        ReadOnlySpan<byte> markup = "#probe { width: 23px; }"u8;
        var bytes = new byte[offset + markup.Length];
        bytes.AsSpan(0, offset).Fill((byte)'?');
        markup.CopyTo(bytes.AsSpan(offset));
        var asset = new ObservedFile(bytes) { Position = offset };
        var opened = new List<string>();
        using (var ui = RmlUi.CreateBuilder().WithFileInterface(request =>
        {
            opened.Add(request);
            return request == path ? asset : null;
        }).Build())
        {
            // The native stylesheet reader checks StreamFile::Length and Tell at EOF.
            using var sheet = ui.LoadStyleSheet(path);
            Assert.Equal([path], opened);
            Assert.Equal(1, asset.LengthReads);
            Assert.Equal((long)offset, asset.ReadPositions[0]);
            Assert.Equal((long)bytes.Length, asset.PositionReads[^1]);
            // The final buffered read can probe EOF once. The native parser must not start another read there.
            Assert.InRange(asset.ReadPositions.Count(position => position == bytes.Length), 0, 1);
            Assert.False(asset.CanRead);
        }

        Assert.Equal(1, asset.DisposeCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ForwardOnlyStreamIsDisposedOnceAndItsFirstErrorPreserved(bool failRead)
    {
        var readFailure = new IOException("Asset data could not be read.");
        var disposeFailure = new IOException("Could not close the asset reader.");
        var asset = new FailingForwardStream(failRead ? readFailure : null, disposeFailure);
        using var ui = RmlUi.CreateBuilder().WithFileInterface(_ => asset).Build();
        using var context = ui.CreateContext("streams", 160, 120);

        var actual = Assert.Throws<IOException>(() => context.LoadDocument("fault.rml"));
        Assert.Same(failRead ? readFailure : disposeFailure, actual);
        Assert.Equal(1, asset.DisposeCount);
        Assert.Equal(0, context.DocumentCount);
        using var document = context.LoadDocumentFromMemory("<rml><head><title>Recovered</title></head><body/></rml>");
        Assert.Equal("Recovered", document.Title);
    }

    private sealed class ObservedFile(byte[] bytes) : MemoryStream(bytes, writable: false)
    {
        public int LengthReads { get; private set; }
        public int DisposeCount { get; private set; }
        public List<long> PositionReads { get; } = [];
        public List<long> ReadPositions { get; } = [];

        public override long Length
        {
            get { LengthReads++; return base.Length; }
        }

        public override long Position
        {
            get
            {
                long position = base.Position;
                PositionReads.Add(position);
                return position;
            }
            set => base.Position = value;
        }

        public override int Read(Span<byte> buffer)
        {
            ReadPositions.Add(base.Position);
            return base.Read(buffer[..Math.Min(buffer.Length, 7)]);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) DisposeCount++;
            base.Dispose(disposing);
        }
    }

    private sealed class FailingForwardStream(IOException? readFailure, IOException disposeFailure) : Stream
    {
        private readonly MemoryStream _source = new("<rml><body/></rml>"u8.ToArray());

        public int DisposeCount { get; private set; }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (readFailure is not null) throw readFailure;
            return _source.Read(buffer);
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing) return;
            DisposeCount++;
            _source.Dispose();
            throw disposeFailure;
        }
    }
}
