using System.Diagnostics;
using System.Numerics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Framework.Utilities;
using RmlUiSharp.MonoGame;
using Color = Microsoft.Xna.Framework.Color;
using Vector2 = System.Numerics.Vector2;

[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace RmlUiSharp.MonoGame.Tests;

public partial class GraphicsTests
{
    [Fact]
    public Task RendersContextTexturesClipsAndTransformsOnDevice() => RunGraphicsTest(false);

    [Fact]
    public Task RendersLayersCapturesAndFiltersOnDevice() => RunGraphicsTest(true);

    private static async Task RunGraphicsTest(bool layers)
    {
        var backend = PlatformInfo.GraphicsBackend;
        if (OperatingSystem.IsMacOS() || backend == GraphicsBackend.DirectX)
        {
            // Host AppKit on the process main thread and WindowsDX on an STA thread.
            var start = new ProcessStartInfo("dotnet") { UseShellExecute = false };
            start.ArgumentList.Add(typeof(GraphicsTests).Assembly.Location);
            start.ArgumentList.Add(layers ? "--monogame-layers" : "--monogame-frame");
            using var child = Process.Start(start) ?? throw new InvalidOperationException("Could not start the MonoGame graphics test.");
            await child.WaitForExitAsync(TestContext.Current.CancellationToken);
            if (child.ExitCode == Program.NoDevice) Assert.Skip($"No suitable MonoGame {backend} device was available.");
            Assert.Equal(0, child.ExitCode);
            return;
        }
        try { CheckFrame(layers); }
        catch (NoSuitableGraphicsDeviceException error)
        {
            Assert.Skip($"MonoGame {backend} could not create a graphics device: {error.Message}");
        }
    }

    internal static void CheckFrame(bool layers)
    {
        using var game = new TestGame(layers);
        game.RunOneFrame();
        Assert.True(game.Checked);
    }

    private sealed partial class TestGame : Game
    {
        private readonly GraphicsDeviceManager _manager;
        private readonly bool _layers;
        public bool Checked { get; private set; }
        public TestGame(bool layers)
        {
            _layers = layers;
            _manager = new GraphicsDeviceManager(this) { PreferredBackBufferWidth = 32, PreferredBackBufferHeight = 32 };
            if (PlatformInfo.GraphicsBackend == GraphicsBackend.DirectX)
                _manager.GraphicsProfile = GraphicsProfile.HiDef;
            IsFixedTimeStep = false;
        }

        protected override void Draw(GameTime gameTime)
        {
            if (Checked) return;
            if (_layers)
            {
                CheckLayers();
                Checked = true;
                return;
            }
            using var target = new RenderTarget2D(GraphicsDevice, 32, 32);
            GraphicsDevice.SetRenderTarget(target);
            using var renderer = new MonoGameRenderer(GraphicsDevice);
            Assert.Equal(RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform, renderer.Capabilities);
            using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
            using (var context = ui.CreateContext("render", 32, 32))
            using (var document = context.LoadDocumentFromMemory("""
                <rml><head><style>body { margin: 0; width: 16px; height: 16px; background-color: #ff0000; }</style></head><body></body></rml>
                """).Show())
            {
                GraphicsDevice.Clear(Color.Transparent);
                context.Update().Render();
                AssertPixel(target, 5, 5, Color.Red);
            }

            GraphicsDevice.Clear(Color.Transparent);
            RmlVertex[] quad =
            [
                new(new(0, 0), new(255, 255, 255), new(0, 0)),
                new(new(8, 0), new(255, 255, 255), new(1, 0)),
                new(new(8, 8), new(255, 255, 255), new(1, 1)),
                new(new(0, 8), new(255, 255, 255), new(0, 1))
            ];
            int[] indices = [0, 1, 2, 0, 2, 3];
            var handle = renderer.GenerateTexture([255, 0, 0, 255, 0, 0, 255, 255], 2, 1);
            Assert.NotEqual((nuint)0, handle);
            GraphicsDevice.BlendState = BlendState.Opaque;
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.RasterizerState = RasterizerState.CullClockwise;
            GraphicsDevice.SamplerStates[0] = SamplerState.PointWrap;
            GraphicsDevice.ScissorRectangle = new Rectangle(1, 1, 20, 20);
            renderer.SetTransform(Matrix4x4.CreateTranslation(4, 4, 0));
            renderer.SetScissor(new(6, 4, 5, 8));
            renderer.Draw(quad, indices, Vector2.Zero, handle);
            Assert.Same(BlendState.Opaque, GraphicsDevice.BlendState);
            Assert.Same(DepthStencilState.Default, GraphicsDevice.DepthStencilState);
            Assert.Same(RasterizerState.CullClockwise, GraphicsDevice.RasterizerState);
            Assert.Same(SamplerState.PointWrap, GraphicsDevice.SamplerStates[0]);
            Assert.Equal(new Rectangle(1, 1, 20, 20), GraphicsDevice.ScissorRectangle);
            Assert.Equal((byte)0, Pixel(target, 5, 7).A);
            var redSample = Pixel(target, 6, 7);
            var blueSample = Pixel(target, 9, 7);
            Assert.True(redSample.R > redSample.B && redSample.R > 200);
            Assert.True(blueSample.B > blueSample.R && blueSample.B > 200);
            renderer.ReleaseTexture(handle);
            renderer.ReleaseTexture(handle);
            Assert.Throws<ArgumentException>(() => renderer.Draw(quad, indices, Vector2.Zero, handle));
            Assert.Equal((nuint)0, renderer.GenerateTexture([1], 1, 1));
            Assert.Equal((nuint)0, renderer.GenerateTexture([], 0, 0));
            Assert.Throws<ArgumentException>(() => renderer.Draw(quad, [0, 1], Vector2.Zero, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => renderer.Draw(quad, [5, 0, 1], Vector2.Zero, 0));
            renderer.SetScissor(null);
            renderer.SetTransform(Matrix4x4.Identity);
            GraphicsDevice.Clear(Color.Transparent);
            for (int i = 0; i < quad.Length; i++) quad[i] = quad[i] with { Color = new(128, 0, 0, 128) };
            renderer.Draw(quad, indices, Vector2.Zero, 0);
            var translucent = Pixel(target, 3, 3);
            Assert.InRange(translucent.R, (byte)126, (byte)129);
            Assert.InRange(translucent.A, (byte)126, (byte)129);

            using var png = new MemoryStream();
            using (var source = new Texture2D(GraphicsDevice, 1, 1))
            {
                source.SetData(new[] { new Color(255, 0, 0, 128) });
                source.SaveAsPng(png, 1, 1);
            }
            var bytes = png.ToArray();
            using (var loaded = new MonoGameRenderer(GraphicsDevice, _ => new MemoryStream(bytes)))
            {
                var loadedTexture = loaded.LoadTexture("test");
                Assert.Equal(1, loadedTexture.Width);
                Assert.Equal(1, loadedTexture.Height);
                GraphicsDevice.Clear(Color.Transparent);
                for (int i = 0; i < quad.Length; i++) quad[i] = quad[i] with { Color = new(255, 255, 255) };
                loaded.Draw(quad, indices, Vector2.Zero, loadedTexture.Handle);
                var loadedPixel = Pixel(target, 3, 3);
                Assert.InRange(loadedPixel.R, (byte)126, (byte)129);
                Assert.InRange(loadedPixel.A, (byte)126, (byte)129);
                loaded.ReleaseTexture(loadedTexture.Handle);
            }
            using (var missing = new MonoGameRenderer(GraphicsDevice, _ => null))
                Assert.Equal(default, missing.LoadTexture("missing"));
            var disposed = new MonoGameRenderer(GraphicsDevice);
            disposed.Dispose();
            disposed.Dispose();
            Assert.Throws<ObjectDisposedException>(() => disposed.GenerateTexture([], 1, 1));
            Assert.Throws<ObjectDisposedException>(() => disposed.LoadTexture("missing"));
            Assert.Throws<ObjectDisposedException>(() => disposed.ReleaseTexture(0));
            Assert.Throws<ObjectDisposedException>(() => disposed.SetScissor(null));
            Assert.Throws<ObjectDisposedException>(() => disposed.SetTransform(Matrix4x4.Identity));
            Assert.Throws<ObjectDisposedException>(() => disposed.EnableClipMask(true));
            Assert.Throws<ObjectDisposedException>(() => disposed.RenderToClipMask(RmlClipMaskOperation.Set, [], [], default));
            Assert.Throws<ObjectDisposedException>(() => disposed.Draw([], [], Vector2.Zero, 0));
            CheckRepeatedImageDecorators(target);
            CheckBorrowedTexture(target);
            CheckStencil();
            Checked = true;
            GraphicsDevice.SetRenderTarget(null);
        }

        private void CheckRepeatedImageDecorators(RenderTarget2D target)
        {
            using var png = new MemoryStream();
            using (var tile = new Texture2D(GraphicsDevice, 2, 2))
            {
                tile.SetData(new[] { Color.Red, Color.Blue, Color.Lime, Color.White });
                tile.SaveAsPng(png, 2, 2);
            }
            var bytes = png.ToArray();
            using var renderer = new MonoGameRenderer(GraphicsDevice, source => source == "tile.png" ? new MemoryStream(bytes) : null);
            using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
            using var context = ui.CreateContext("monogame-repeat", 32, 32);
            using var document = context.LoadDocumentFromMemory("""
                <rml><head><style>
                    body { margin: 0; }
                    #both { position: absolute; left: 0; top: 0; width: 8px; height: 8px;
                            decorator: image(tile.png repeat); }
                    #horizontal { position: absolute; left: 0; top: 10px; width: 8px; height: 2px;
                                  decorator: image(tile.png repeat-x); }
                    #vertical { position: absolute; left: 12px; top: 0; width: 2px; height: 8px;
                                decorator: image(tile.png repeat-y); }
                </style></head><body><div id="both"/><div id="horizontal"/><div id="vertical"/></body></rml>
                """, "monogame-repeat.rml").Show();

            GraphicsDevice.Clear(Color.Transparent);
            GraphicsDevice.SamplerStates[0] = SamplerState.PointClamp;
            context.Update().Render();

            AssertPixel(target, 4, 6, Color.Red);
            AssertPixel(target, 5, 6, Color.Blue);
            AssertPixel(target, 4, 7, Color.Lime);
            AssertPixel(target, 5, 7, Color.White);
            AssertPixel(target, 4, 10, Color.Red);
            AssertPixel(target, 5, 11, Color.White);
            AssertPixel(target, 12, 4, Color.Red);
            AssertPixel(target, 13, 5, Color.White);
            Assert.Same(SamplerState.PointClamp, GraphicsDevice.SamplerStates[0]);
        }

        private void CheckBorrowedTexture(RenderTarget2D target)
        {
            using var image = new Texture2D(GraphicsDevice, 2, 1);
            image.SetData(new[] { Color.Red, Color.Red });
            using var renderer = new MonoGameRenderer(GraphicsDevice);
            Assert.Throws<ArgumentNullException>(() => renderer.BorrowTexture(null!));
            using (var expired = new Texture2D(GraphicsDevice, 1, 1))
            {
                expired.Dispose();
                Assert.Throws<ObjectDisposedException>(() => renderer.BorrowTexture(expired));
            }

            using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
            using (var context = ui.CreateContext("monogame-borrow", 32, 32))
            {
                List<RmlTexture> registrations = [];
                using var texture = context.GetRenderManager().MakeCallbackTextureWithContext(draw =>
                {
                    var registration = Assert.IsType<MonoGameRenderer>(draw.Renderer).BorrowTexture(image);
                    registrations.Add(registration);
                    return registration;
                });
                ui.RegisterElementInstancer("game-texture", _ => new BorrowedTextureElement(texture));
                using var document = context.LoadDocumentFromMemory("""
                    <rml><body style="margin:0">
                    <game-texture style="display:block;width:8px;height:8px"/>
                    </body></rml>
                    """).Show();

                GraphicsDevice.Clear(Color.Transparent);
                context.Update().Render();
                AssertPixel(target, 4, 4, Color.Red);
                var first = Assert.Single(registrations);
                Assert.Equal((2, 1), texture.GetDimensions());

                image.SetData(new[] { Color.Blue, Color.Blue });
                GraphicsDevice.Clear(Color.Transparent);
                context.Render();
                AssertPixel(target, 4, 4, Color.Blue);
                Assert.Single(registrations);

                ui.ReleaseTextures(renderer);
                Assert.False(image.IsDisposed);
                Assert.Throws<ArgumentException>(() => renderer.Draw([], [], default, first.Handle));
                GraphicsDevice.Clear(Color.Transparent);
                context.Render();
                AssertPixel(target, 4, 4, Color.Blue);
                Assert.Equal(2, registrations.Count);
                Assert.NotEqual(first.Handle, registrations[1].Handle);

                ui.Dispose();
                Assert.False(image.IsDisposed);
                Assert.Throws<ArgumentException>(() => renderer.Draw([], [], default, registrations[1].Handle));
            }

            // Leave a registration live to exercise renderer shutdown as well as native cache eviction.
            renderer.BorrowTexture(image);
            renderer.Dispose();
            Assert.Throws<ObjectDisposedException>(() => renderer.BorrowTexture(image));
            var pixels = new Color[2];
            image.GetData(pixels);
            Assert.Equal(new[] { Color.Blue, Color.Blue }, pixels);
        }

        private sealed class BorrowedTextureElement(RmlCallbackTexture texture) : IRmlCustomElement
        {
            private static readonly RmlVertex[] Quad =
            [
                new(new(0, 0), new(255, 255, 255), new(0, 0)),
                new(new(8, 0), new(255, 255, 255), new(1, 0)),
                new(new(8, 8), new(255, 255, 255), new(1, 1)),
                new(new(0, 8), new(255, 255, 255), new(0, 1))
            ];

            public void OnRender(RmlElementRenderContext context) =>
                Assert.True(context.DrawWithTexture(texture, Quad, [0, 1, 2, 0, 2, 3]));
        }

        private void CheckStencil()
        {
            using var target = new RenderTarget2D(GraphicsDevice, 32, 32, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            GraphicsDevice.SetRenderTarget(target);
            GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.Stencil, Color.Transparent, 1, 0);
            using var renderer = new MonoGameRenderer(GraphicsDevice, enableStencilClipMask: true);
            Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.ClipMask));
            RmlVertex[] quad =
            [
                new(new(0, 0), new(255, 0, 0), default), new(new(16, 0), new(255, 0, 0), default),
                new(new(16, 16), new(255, 0, 0), default), new(new(0, 16), new(255, 0, 0), default)
            ];
            int[] indices = [0, 1, 2, 0, 2, 3];
            int[] overlap = [0, 1, 2, 0, 2, 3, 0, 1, 2, 0, 2, 3];
            Assert.Throws<InvalidOperationException>(() => renderer.RenderToClipMask(RmlClipMaskOperation.Set, quad, indices, Vector2.Zero));
            renderer.EnableClipMask(true);
            Assert.Throws<InvalidOperationException>(() => renderer.Draw(quad, indices, default, 0));
            Assert.Throws<ArgumentException>(() => renderer.RenderToClipMask(RmlClipMaskOperation.Set, quad, [0], default));
            Assert.Throws<ArgumentOutOfRangeException>(() => renderer.RenderToClipMask(RmlClipMaskOperation.Set, quad, [0, 1, 4], default));
            Assert.Throws<InvalidOperationException>(() => renderer.RenderToClipMask(RmlClipMaskOperation.Intersect, quad, indices, Vector2.Zero));
            Assert.Throws<ArgumentOutOfRangeException>(() => renderer.RenderToClipMask((RmlClipMaskOperation)99, quad, indices, Vector2.Zero));
            renderer.SetScissor(new(2, 2, 20, 20));
            renderer.SetTransform(Matrix4x4.CreateTranslation(4, 4, 0));
            renderer.RenderToClipMask(RmlClipMaskOperation.Set, quad, indices, Vector2.Zero);
            Assert.Same(BlendState.Opaque, GraphicsDevice.BlendState);
            Assert.Same(DepthStencilState.Default, GraphicsDevice.DepthStencilState);
            renderer.RenderToClipMask(RmlClipMaskOperation.Intersect, quad, overlap, new(4, 0));
            renderer.SetTransform(Matrix4x4.Identity);
            RmlVertex[] full =
            [
                new(new(0, 0), new(255, 0, 0), default), new(new(32, 0), new(255, 0, 0), default),
                new(new(32, 32), new(255, 0, 0), default), new(new(0, 32), new(255, 0, 0), default)
            ];
            renderer.Draw(full, indices, Vector2.Zero, 0);
            AssertPixel(target, 10, 8, Color.Red);
            Assert.Equal((byte)0, Pixel(target, 5, 8).A);
            Assert.Equal((byte)0, Pixel(target, 21, 8).A);

            GraphicsDevice.Clear(ClearOptions.Target, Color.Transparent, 1, 0);
            renderer.SetTransform(Matrix4x4.CreateTranslation(4, 4, 0));
            renderer.RenderToClipMask(RmlClipMaskOperation.SetInverse, quad, indices, Vector2.Zero);
            renderer.SetTransform(Matrix4x4.Identity);
            renderer.Draw(full, indices, Vector2.Zero, 0);
            AssertPixel(target, 3, 3, Color.Red);
            Assert.Equal((byte)0, Pixel(target, 8, 8).A);
            Assert.Equal((byte)0, Pixel(target, 23, 3).A);
            renderer.EnableClipMask(false);
            renderer.EnableClipMask(true);
            GraphicsDevice.Clear(ClearOptions.Target, Color.Transparent, 1, 0);
            renderer.Draw(full, indices, Vector2.Zero, 0);
            AssertPixel(target, 3, 3, Color.Red);
            Assert.Equal((byte)0, Pixel(target, 8, 8).A);
            renderer.EnableClipMask(false);
            renderer.SetScissor(null);
            renderer.Draw(full, indices, Vector2.Zero, 0);
            AssertPixel(target, 8, 8, Color.Red);
            renderer.EnableClipMask(true);
            renderer.RenderToClipMask(RmlClipMaskOperation.Set, quad, indices, Vector2.Zero);
            for (int i = 0; i < 254; i++)
                renderer.RenderToClipMask(RmlClipMaskOperation.Intersect, [], [], Vector2.Zero);
            Assert.Throws<InvalidOperationException>(() => renderer.RenderToClipMask(RmlClipMaskOperation.Intersect, [], [], Vector2.Zero));
            renderer.EnableClipMask(false);

            using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
            using var context = ui.CreateContext("monogame-mask", 32, 32);
            using var document = context.LoadDocumentFromMemory("""
                <rml><head><style>
                  body { margin: 0; }
                  #round { display: block; width: 20px; height: 20px; border-radius: 10px; overflow: hidden; }
                  #inside { display: block; width: 30px; height: 30px; background-color: #0000ff; }
                </style></head><body><div id="round"><div id="inside"/></div></body></rml>
                """).Show();
            for (int i = 0; i < 2; i++)
            {
                GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.Stencil, Color.Transparent, 1, 12);
                context.Update().Render();
                AssertPixel(target, 10, 10, Color.Blue);
                AssertPixel(target, 0, 0, Color.Transparent);
                AssertPixel(target, 25, 10, Color.Transparent);
            }
            GraphicsDevice.SetRenderTarget(null);
        }

        private static Color Pixel(RenderTarget2D target, int x, int y)
        {
            var data = new Color[32 * 32];
            target.GetData(data);
            return data[y * 32 + x];
        }
        private static void AssertPixel(RenderTarget2D target, int x, int y, Color expected)
        {
            var pixel = Pixel(target, x, y);
            Assert.True(Math.Abs(pixel.R - expected.R) <= 8 && Math.Abs(pixel.G - expected.G) <= 8 &&
                Math.Abs(pixel.B - expected.B) <= 8 && Math.Abs(pixel.A - expected.A) <= 8,
                $"Expected {expected}, got {pixel} at {x},{y}");
        }
    }
}
