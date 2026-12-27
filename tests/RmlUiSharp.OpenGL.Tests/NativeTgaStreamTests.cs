using RmlUiSharp.OpenGL;

namespace RmlUiSharp.OpenGL.Tests;

[Collection("RmlUi")]
public sealed class NativeTgaStreamTests
{
    [Theory]
    [InlineData(false, 0, 0)]
    [InlineData(true, 0, 0)]
    [InlineData(false, 255, 0)]
    [InlineData(true, 255, 0)]
    [InlineData(false, 4, 17)]
    [InlineData(true, 4, 17)]
    [InlineData(false, 4, 14)]
    [InlineData(true, 4, 14)]
    public void LoadsOrRejectsTgaFromShortReadingStreamAndClosesIt(bool modern, int idLength, int missingBytes)
    {
        using var graphics = TestGlContext.Create(modern);
        var renderer = modern ? (RmlNativeRenderer)new OpenGL3Renderer() : new OpenGL2Renderer();
        var data = new byte[34 + idLength - missingBytes];
        data[0] = (byte)idLength;
        data[2] = 2;
        data[12] = 2;
        data[14] = 2;
        data[16] = 32;
        data[17] = 0x20;
        for (var i = 18 + idLength; i + 3 < data.Length; i += 4)
        {
            data[i + 1] = 255;
            data[i + 3] = 255;
        }

        ShortReadingStream? stream = null;
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFileInterface(path =>
        {
            if (!path.EndsWith("stream.tga", StringComparison.Ordinal)) return null;
            Assert.Null(stream);
            return stream = new ShortReadingStream(data);
        }).Build();
        using var context = ui.CreateContext("stream-tga", 64, 64);
        using var document = context.LoadDocumentFromMemory("<rml><body style='margin:0;background-color:#ff0000'><img src='stream.tga' style='width:64px;height:64px'/></body></rml>").Show();
        context.Update();
        if (renderer is OpenGL3Renderer gl3) { gl3.BeginFrame(64, 64); context.Render(); gl3.EndFrame(); }
        else { var gl2 = (OpenGL2Renderer)renderer; gl2.BeginFrame(64, 64); context.Render(); gl2.EndFrame(); }

        Assert.NotNull(stream);
        Assert.True(stream.Disposed);
        Assert.True(stream.ReadCount > 1);
        Assert.Equal(idLength > 0 && missingBytes <= 16 ? 1 : 0, stream.Seeks);
        var color = graphics.ReadPixel();
        if (missingBytes > 0)
            Assert.True(color.Red > 200 && color.Green > 200 && color.Blue > 200, $"Unexpected fallback pixel {color}");
        else
            Assert.True(color.Green > 200 && color.Red < 30 && color.Blue < 30, $"Unexpected texture pixel {color}");
    }

    private sealed class ShortReadingStream : MemoryStream
    {
        public ShortReadingStream(byte[] data)
        {
            Write([1, 2, 3, 4, 5]);
            Write(data);
            base.Position = 5;
        }

        public int ReadCount { get; private set; }
        public int Seeks { get; private set; }
        public override long Position
        {
            get => base.Position;
            set { Seeks++; base.Position = value; }
        }
        public bool Disposed { get; private set; }

        public override int Read(Span<byte> buffer)
        {
            ReadCount++;
            return base.Read(buffer[..Math.Min(buffer.Length, 3)]);
        }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }
}
