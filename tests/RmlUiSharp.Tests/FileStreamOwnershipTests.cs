namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class FileStreamOwnershipTests
{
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
