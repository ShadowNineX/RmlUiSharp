using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class FontTests
{
    private const string Markup = """
        <rml><head><style>body { font-family: demo; font-size: 16px; color: #ffffff; }</style></head>
        <body><div>Airship</div></body></rml>
        """;

    [Fact]
    public void FreeTypeRendersFromCopiedBytesAndReleasesAtlas()
    {
        var renderer = new RecordingRenderer();
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        {
            var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"));
            ui.LoadFont(bytes, "demo");
            Array.Clear(bytes);
            using var context = ui.CreateContext("fonts", 300, 160);
            using var doc = context.LoadDocumentFromMemory(Markup).Show();
            context.Update().Render();
            Assert.True(renderer.Uploaded);
            Assert.Contains((nuint)42, renderer.Draws);
        }
        Assert.Contains((nuint)42, renderer.Released);
    }

    private static string FontPath => Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf");

    [Theory]
    [InlineData("path")]
    [InlineData("file")]
    [InlineData("array")]
    [InlineData("span")]
    [InlineData("memory")]
    [InlineData("stream")]
    [InlineData("nonseekable")]
    public void FreeTypeInfersMetadataAndDrawsAfterSourceIsReleased(string source)
    {
        var renderer = new RecordingRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        byte[] bytes = File.ReadAllBytes(FontPath);
        byte[] padded = [0xff, 0x00, .. bytes];
        using (var stream = new MemoryStream(padded) { Position = 2 })
        using (var forward = new ForwardOnlyStream(bytes))
        {
            var result = source switch
            {
                "path" => ui.LoadFont(FontPath),
                "file" => ui.LoadFont(new FileInfo(FontPath)),
                "array" => ui.LoadFont(bytes),
                "span" => ui.LoadFont(padded.AsSpan(2)),
                "memory" => ui.LoadFont(padded.AsMemory(2)),
                "stream" => ui.LoadFont(stream),
                "nonseekable" => ui.LoadFont(forward),
                _ => throw new ArgumentOutOfRangeException(nameof(source))
            };
            Assert.Same(ui, result);
            if (source == "stream")
                Assert.Equal(stream.Length, stream.Position);
            if (source == "nonseekable")
                Assert.True(forward.CanRead);
        }

        Array.Clear(bytes);
        Array.Clear(padded);
        using var context = ui.CreateContext("metadata", 300, 160);
        using var doc = context.LoadDocumentFromMemory(Markup.Replace("demo", "LatoLatin")).Show();
        context.Update().Render();
        Assert.True(renderer.Uploaded);
        Assert.Contains((nuint)42, renderer.Draws);
    }

    [Fact]
    public void CustomEngineReceivesOnlySelectedBytesAndAllOverrides()
    {
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithFontEngine(engine).Build();
        ReadOnlyMemory<byte> data = new byte[] { 0, 1, 2, 3, 4 }.AsMemory(1, 3);
        ui.LoadFont(data);
        Assert.Equal(new byte[] { 1, 2, 3 }, engine.Bytes);
        Assert.Null(engine.Sources[0].Family);
        using var input = new MemoryStream([0, 6, 8]) { Position = 1 };
        ui.LoadFont(input, "deck", RmlFontStyle.Italic, RmlFontWeight.Bold, fallback: true, faceIndex: 3);
        Assert.Equal(new byte[] { 6, 8 }, engine.Bytes);
        Assert.Equal(new RmlFontSource(null, 3, "deck", RmlFontStyle.Italic, RmlFontWeight.Bold, true), engine.Sources[1]);
        var file = new FileInfo("reader.ttf");
        ui.LoadFont(file, "reader");
        Assert.Equal(file.FullName, engine.Sources[2].Path);
    }

    [Fact]
    public void InvalidSourcesAreRejectedAndBadOptionsDoNotConsumeAStream()
    {
        using var ui = RmlUi.Create();
        using var stream = new MemoryStream([1, 2, 3]);
        Assert.Throws<ArgumentNullException>(() => ui.LoadFont((FileInfo)null!));
        Assert.Throws<ArgumentNullException>(() => ui.LoadFont((Stream)null!));
        Assert.Throws<ArgumentException>(() => ui.LoadFont(ReadOnlyMemory<byte>.Empty));
        Assert.Throws<ArgumentException>(() => ui.LoadFont(stream, " "));
        Assert.Throws<ArgumentException>(() => ui.LoadFont(stream, style: RmlFontStyle.Italic));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.LoadFont(stream, faceIndex: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.LoadFont(stream, style: (RmlFontStyle)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.LoadFont(stream, weight: (RmlFontWeight)1001));
        Assert.Equal(0, stream.Position);
        Assert.Throws<RmlException>(() => ui.LoadFont(stream));
        Assert.Throws<ArgumentException>(() => ui.LoadFont(stream));
        stream.Dispose();
        Assert.Throws<ArgumentException>(() => ui.LoadFont(stream));
        Assert.Throws<RmlException>(() => ui.LoadFont(FontPath + ".missing"));
        ui.LoadFont(FontPath);
    }

    private sealed class ForwardOnlyStream(byte[] data) : Stream
    {
        private int _offset;
        private bool _disposed;
        public override bool CanRead => !_disposed;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count)
        {
            int read = Math.Min(Math.Min(count, 307), data.Length - _offset);
            data.AsSpan(_offset, read).CopyTo(buffer.AsSpan(offset));
            _offset += read;
            return read;
        }
        protected override void Dispose(bool disposing) { _disposed = true; base.Dispose(disposing); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public void CustomFontEngineReceivesFileMemoryLayoutAndGeometryRequests()
    {
        var renderer = new RecordingRenderer();
        var engine = new DemoFont();
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(engine).Build())
        {
            Assert.True(engine.Initialized);
            ui.LoadFont("default.ttf", fallback: true)
              .LoadFont("bold.ttf", "demo", RmlFontStyle.Italic, RmlFontWeight.Bold, faceIndex: 2)
              .LoadFont([1, 2, 3], "demo");
            Assert.True(engine.Sources[0].Fallback);
            Assert.Null(engine.Sources[0].Family);
            Assert.Equal(2, engine.Sources[1].FaceIndex);
            Assert.Equal(RmlFontWeight.Bold, engine.Sources[1].Weight);
            Assert.Equal(RmlFontStyle.Italic, engine.Sources[1].Style);
            Assert.Null(engine.Sources[2].Path);
            Assert.Equal(new byte[] { 1, 2, 3 }, engine.Bytes);
            using var context = ui.CreateContext("fonts", 300, 160);
            using var doc = context.LoadDocumentFromMemory(Markup).Show();
            context.Update().Render();
            Assert.True(engine.Measured);
            Assert.Contains("Airship", engine.Runs);
            Assert.Contains((nuint)19, renderer.Draws);
            Assert.Equal("box-font-atlas", renderer.Source);
            ui.ReleaseFontResources();
            Assert.True(engine.Released);
        }
        Assert.True(engine.Stopped);
        Assert.Contains((nuint)19, renderer.Released);
    }

    [Fact]
    public void CustomFontReceivesKerningAndEffectFingerprintFromRml()
    {
        var renderer = new RecordingRenderer();
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(engine).Build();
        ui.LoadFont([1, 2, 3], "demo");
        using var context = ui.CreateContext("font-shaping", 300, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { font-family: demo; font-size: 16px; font-kerning: none; font-effect: shadow(1px 1px #ff0000); }
            </style></head><body><div>Airship</div></body></rml>
            """).Show();
        context.Update().Render();
        Assert.Contains(RmlKerning.None, engine.Kernings);
        var effect = Assert.Single(engine.Effects);
        Assert.NotEqual((nuint)0, effect.Fingerprint);
        Assert.Equal(new RmlColor(255, 0, 0), effect.Color);
        Assert.Equal(RmlEffectLayer.Back, effect.Layer);
    }

    [Fact]
    public void CallbackFailuresAreRethrownOnTheManagedSideAndSessionCanRestart()
    {
        var error = Assert.Throws<ApplicationException>(() =>
            RmlUi.CreateBuilder().WithFontEngine(new DemoFont { FailStart = true }).Build());
        Assert.Equal("font startup", error.Message);
        var renderer = new RecordingRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("callback", 200, 80);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><body><div style="display:block;width:60px;height:30px;background-color:#ff0000"/></body></rml>
            """).Show();
        renderer.DuringDraw = () => context.Update();
        context.Update();
        Assert.Throws<InvalidOperationException>(() => context.Render());
        renderer.DuringDraw = null;
        context.Render();
        Assert.NotEmpty(renderer.Draws);
    }

    private sealed class RecordingRenderer : IRmlRenderer
    {
        public bool Uploaded { get; private set; }
        public string? Source { get; private set; }
        public List<nuint> Draws { get; } = [];
        public List<nuint> Released { get; } = [];
        public Action? DuringDraw { get; set; }

        public RmlTexture LoadTexture(string source)
        {
            Source = source;
            return new(19, 1, 1);
        }

        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
        {
            Uploaded = pixels.Length == width * height * 4 && !pixels.IsEmpty;
            return 42;
        }

        public void ReleaseTexture(nuint texture) => Released.Add(texture);

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            DuringDraw?.Invoke();
            if (!vertices.IsEmpty && !indices.IsEmpty)
                Draws.Add(texture);
        }
    }

    private sealed class DemoFont : IRmlFontEngine
    {
        public bool FailStart { get; init; }
        public bool Initialized { get; private set; }
        public bool Stopped { get; private set; }
        public bool Measured { get; private set; }
        public bool Released { get; private set; }
        public byte[] Bytes { get; private set; } = [];
        public List<RmlFontSource> Sources { get; } = [];
        public List<string> Runs { get; } = [];
        public List<RmlKerning> Kernings { get; } = [];
        public List<RmlFontEffect> Effects { get; } = [];

        public void Initialize()
        {
            if (FailStart)
                throw new ApplicationException("font startup");
            Initialized = true;
        }

        public void Shutdown() => Stopped = true;
        public void ReleaseFontResources() => Released = true;
        public bool LoadFontFace(RmlFontSource source, ReadOnlySpan<byte> data)
        {
            Sources.Add(source);
            Bytes = data.ToArray();
            return true;
        }

        public nuint ResolveFace(string family, RmlFontStyle style, RmlFontWeight weight, int size) =>
            family == "demo" ? 11u : 0u;

        public RmlFontMetrics GetMetrics(nuint face) => new(16, 12, 4, 16, 8, 2, 1);

        public nuint PrepareEffects(nuint face, ReadOnlySpan<RmlFontEffect> effects)
        {
            Effects.AddRange(effects.ToArray());
            return effects.IsEmpty ? 0u : 22u;
        }

        public int MeasureText(in RmlTextRun run, int previousCharacter)
        {
            Measured = true;
            Kernings.Add(run.Kerning);
            return run.Text.Length * 8;
        }

        public int GenerateText(in RmlTextRun run, in RmlTextStyle style, RmlMeshWriter meshes)
        {
            Runs.Add(run.Text);
            Kernings.Add(run.Kerning);
            var p = style.Baseline;
            meshes.Add([new(p, style.Color), new(p + new Vector2(8, 0), style.Color),
                new(p - new Vector2(0, 12), style.Color)], [0, 1, 2], "box-font-atlas");
            return run.Text.Length * 8;
        }
    }
}
