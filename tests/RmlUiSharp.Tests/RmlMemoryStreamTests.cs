namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RmlMemoryStreamTests
{
    [Fact]
    public void ReadWriteModeAndReadinessFollowTheCursor()
    {
        using var stream = new RmlMemoryStream("virtual/buffer.rml", capacity: 1);
        Assert.Equal(RmlStreamMode.Read | RmlStreamMode.Write, stream.Mode);
        Assert.True(stream.EndOfStream);
        Assert.False(stream.IsReadReady);
        Assert.True(stream.IsWriteReady);

        stream.WriteByte(3);
        stream.Write(new byte[] { 4, 5, 6 }, 0, 2);
        Assert.Equal(3, stream.Length);
        Assert.Equal(0, stream.Seek(0, SeekOrigin.Begin));
        Assert.True(stream.IsReadReady);
        Span<byte> peeked = [9, 9, 9, 9];
        Assert.Equal(3, stream.Peek(peeked));
        Assert.Equal(new byte[] { 3, 4, 5, 9 }, peeked.ToArray());
        Assert.Equal(0, stream.Position);

        Assert.Equal(3, stream.ReadByte());
        var buffer = new byte[3];
        Assert.Equal(2, stream.Read(buffer, 1, 2));
        Assert.Equal(new byte[] { 0, 4, 5 }, buffer);
        Assert.Equal(-1, stream.ReadByte());
        Assert.False(stream.IsReadReady);
    }

    [Fact]
    public void SignedSeekRejectsOutOfRangeOffsetsWithoutChangingPosition()
    {
        using var stream = new RmlMemoryStream();
        stream.Write("abc"u8);
        Assert.Equal(2, stream.Seek(-1, SeekOrigin.End));
        Assert.Throws<IOException>(() => stream.Seek(1, SeekOrigin.End));
        Assert.Throws<IOException>(() => stream.Seek(long.MaxValue, SeekOrigin.Current));
        Assert.Throws<IOException>(() => stream.Seek(long.MinValue, SeekOrigin.Current));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.Seek(0, (SeekOrigin)42));
        Assert.Equal(2, stream.Position);

        stream.SetLength(5);
        Assert.Equal(new byte[] { 97, 98, 99, 0, 0 }, stream.ToArray());
        Assert.Equal(2, stream.Position);
        Assert.Equal(0, stream.Truncate(6));
        Assert.Equal(2, stream.Position);
        Assert.Equal(3, stream.Truncate(2));
        Assert.Equal(2, stream.Position);
        Assert.True(stream.EndOfStream);
    }

    [Fact]
    public void DequeOperationsAndRangeEraseKeepAnAddressableCursor()
    {
        using var stream = new RmlMemoryStream();
        stream.Write("abc"u8);
        stream.Position = 1;

        Assert.Equal(2, stream.PushFront("xy"u8));
        Assert.Equal(3, stream.Position);
        Assert.Equal(2, stream.PushBack("zz"u8));
        Assert.Equal(3, stream.Position);
        Assert.Equal("xyabczz"u8.ToArray(), stream.ToArray());

        Assert.Equal(2, stream.PopFront(2));
        Assert.Equal(1, stream.Position);
        Assert.Equal(2, stream.PopBack(2));
        Assert.Equal(3, stream.Position);
        Assert.Equal("abc"u8.ToArray(), stream.ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.Erase(4, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.PopFront(-1));

        Assert.Equal(2, stream.Erase(1, long.MaxValue));
        Assert.Equal(1, stream.Position);
        Assert.Equal("a"u8.ToArray(), stream.ToArray());
        Assert.Equal(1, stream.PopBack(100));
        Assert.Equal(0, stream.Position);
        Assert.Empty(stream.ToArray());
        Assert.Equal(0, stream.PopFront(100));
        stream.PushBack("pqr"u8);
        stream.Position = 2;
        Assert.Equal(3, stream.PopFront(long.MaxValue));
        Assert.Equal(0, stream.Position);
    }

    [Fact]
    public void ReadOnlyStreamOwnsItsBytesAndTracksClosure()
    {
        byte[] source = [10, 20];
        using var stream = RmlMemoryStream.FromReadOnly(source, "virtual/copy.rml");
        source[0] = 90;
        var snapshot = stream.ToArray();
        snapshot[0] = 80;

        Assert.Equal(RmlStreamMode.Read, stream.Mode);
        Assert.False(stream.IsWriteReady);
        Assert.Equal(10, stream.ReadByte());
        Assert.Throws<NotSupportedException>(() => stream.WriteByte(9));
        Assert.Throws<NotSupportedException>(() => stream.PushFront([9]));
        Assert.Throws<NotSupportedException>(() => stream.Truncate(0));
        stream.Close();

        Assert.Equal(RmlStreamMode.None, stream.Mode);
        Assert.False(stream.IsReadReady);
        Assert.False(stream.IsWriteReady);
        Assert.False(stream.CanSeek);
        Assert.Equal("virtual/copy.rml", stream.SourceUrl);
        Assert.Throws<ObjectDisposedException>(() => stream.ToArray());
        Assert.Throws<ObjectDisposedException>(() => stream.SourceUrl = "another.rml");
    }

    [Fact]
    public void BoundedTransfersAdvanceBothStreamsAndKeepTheirOwnership()
    {
        using var input = new MemoryStream(new byte[] { 1, 2, 3 });
        using var stream = new RmlMemoryStream();
        using var output = new MemoryStream();

        Assert.Equal(3, stream.WriteFrom(input, long.MaxValue));
        Assert.Equal(3, input.Position);
        Assert.True(input.CanRead);
        stream.Position = 0;
        Assert.Equal(2, stream.ReadTo(output, 2));
        Assert.Equal(2, stream.Position);
        Assert.Equal(new byte[] { 1, 2 }, output.ToArray());
        Assert.True(output.CanWrite);
        Assert.Throws<ArgumentException>(() => stream.ReadTo(stream, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.ReadTo(output, -1));
    }

    [Fact]
    public void DocumentReadsFromCurrentPositionAndResolvesAssetsUsingTheSelectedSource()
    {
        var opened = new List<string>();
        using var ui = RmlUi.CreateBuilder().WithFileInterface(path =>
        {
            opened.Add(path);
            return path switch
            {
                "views/panel.rcss" => new MemoryStream("#entry { display:block; width:21px; height:10px; }"u8.ToArray()),
                "override/panel.rcss" => new MemoryStream("#entry { display:block; width:38px; height:10px; }"u8.ToArray()),
                _ => null
            };
        }).Build();
        using var context = ui.CreateContext("memory-assets", 160, 120);
        using var stream = new RmlMemoryStream("views/panel.rml");
        stream.Write("discard this prefix"u8);
        long start = stream.Position;
        stream.Write("""
            <rml><head><title>Asset browser</title><link type="text/rcss" href="panel.rcss"/></head>
            <body><div id="entry"/></body></rml>
            """u8);

        stream.Position = start;
        using var document = context.LoadDocument(stream).Show();
        stream.Position = start;
        using var other = context.LoadDocument(stream, "override/panel.rml").Show();
        context.Update();

        Assert.Equal("Asset browser", document.Title);
        Assert.Equal("views/panel.rml", document.SourceUrl);
        Assert.Equal("override/panel.rml", other.SourceUrl);
        Assert.Equal("views/panel.rml", stream.SourceUrl);
        Assert.Equal(new[] { "views/panel.rcss", "override/panel.rcss" }, opened);
        Assert.Equal(21, document["entry"].Bounds.Width);
        Assert.Equal(38, other["entry"].Bounds.Width);
        Assert.True(stream.CanRead);
        Assert.True(stream.CanWrite);
    }

    [Fact]
    public void XmlParserReportsTheMemorySourceAndAnExplicitOverride()
    {
        using var ui = RmlUi.Create();
        var parser = ui.CreateXmlParser();
        using var stream = RmlMemoryStream.FromReadOnly("<root><leaf/></root>"u8, "views/inspect.rml");
        var seen = new List<RmlXmlEvent>();

        Assert.True(parser.Parse(stream, seen.Add).IsComplete);
        Assert.NotEmpty(seen);
        Assert.All(seen, item => Assert.Equal("views/inspect.rml", item.Location.SourceUrl));
        Assert.True(stream.CanRead);

        stream.Position = 0;
        seen.Clear();
        Assert.True(parser.Parse(stream, seen.Add, "explicit.rml").IsComplete);
        Assert.NotEmpty(seen);
        Assert.All(seen, item => Assert.Equal("explicit.rml", item.Location.SourceUrl));
        Assert.Equal("views/inspect.rml", stream.SourceUrl);
    }
}
