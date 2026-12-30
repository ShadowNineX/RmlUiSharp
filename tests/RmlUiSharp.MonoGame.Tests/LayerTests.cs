using System.Numerics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Color = Microsoft.Xna.Framework.Color;

namespace RmlUiSharp.MonoGame.Tests;

public partial class GraphicsTests
{
    private sealed partial class TestGame
    {
        private static readonly int[] QuadIndices = [0, 1, 2, 0, 2, 3];
        private static readonly Color HostBlendFactor = new(13, 29, 47, 61);

        private void CheckLayers()
        {
            using var renderer = MonoGameRenderer.CreateWithLayers(GraphicsDevice, enableStencilClipMask: true);
            Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters | RmlRendererCapabilities.Shaders));
            Assert.Throws<InvalidOperationException>(renderer.PopLayer);
            Assert.Throws<InvalidOperationException>(() => renderer.PushLayer());

            using (var discard = new RenderTarget2D(GraphicsDevice, 32, 32, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8))
            {
                GraphicsDevice.SetRenderTarget(discard);
                try
                {
                    GraphicsDevice.Clear(Color.Blue);
                    Assert.Throws<InvalidOperationException>(() => DrawBox(renderer, 0, 0, 8, 8, new(255, 0, 0)));
                    Assert.Throws<InvalidOperationException>(() => renderer.PushLayer());
                    AssertPixel(discard, 3, 3, Color.Blue);
                }
                finally { GraphicsDevice.SetRenderTarget(null); }
            }

            using var target = new RenderTarget2D(GraphicsDevice, 32, 32, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8,
                0, RenderTargetUsage.PreserveContents);
            GraphicsDevice.SetRenderTarget(target);
            try
            {
                CheckNestedComposite(renderer, target);
                CheckFilterCapture(renderer, target);
                CheckColorFilters(renderer, target);
                CheckSpatialFilters(renderer, target);
                CheckLayerStencil(renderer, target);
                CheckContextOpacity(renderer, target);
                CheckCustomBackdropBlur(renderer, target);
                CheckShaderEffects(renderer, target);

                renderer.PushLayer();
                renderer.Dispose();
                Assert.Same(target, Assert.Single(GraphicsDevice.GetRenderTargets()).RenderTarget);
                Assert.Throws<ObjectDisposedException>(() => renderer.PushLayer());
                Assert.Throws<ObjectDisposedException>(() => renderer.CompileFilter("opacity", default));
                Assert.Throws<ObjectDisposedException>(() => renderer.SaveLayerAsMaskImage());
            }
            finally { GraphicsDevice.SetRenderTarget(null); }
        }

        private (Viewport Viewport, Rectangle Scissor) SetHostState()
        {
            GraphicsDevice.BlendState = BlendState.Additive;
            GraphicsDevice.BlendFactor = HostBlendFactor;
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.RasterizerState = RasterizerState.CullClockwise;
            GraphicsDevice.SamplerStates[0] = SamplerState.PointWrap;
            var scissor = new Rectangle(2, 1, 18, 19);
            GraphicsDevice.ScissorRectangle = scissor;
            var viewport = GraphicsDevice.Viewport;
            viewport.MinDepth = .125f;
            GraphicsDevice.Viewport = viewport;
            return (viewport, scissor);
        }

        private void CheckNestedComposite(MonoGameRenderer renderer, RenderTarget2D target)
        {
            GraphicsDevice.Clear(Color.Blue);
            var (viewport, scissor) = SetHostState();
            var outer = renderer.PushLayer();
            var outerTarget = Assert.Single(GraphicsDevice.GetRenderTargets()).RenderTarget;
            CheckDeviceState(outerTarget, viewport, scissor);
            DrawBox(renderer, 1, 1, 16, 9, new(128, 0, 0, 128));
            var inner = renderer.PushLayer();
            var innerTarget = Assert.Single(GraphicsDevice.GetRenderTargets()).RenderTarget;
            DrawBox(renderer, 4, 3, 4, 3, new(0, 255, 0));
            renderer.SetScissor(new(3, 2, 8, 6));
            Assert.Throws<ArgumentException>(() => renderer.CompositeLayers(inner, outer, RmlBlendMode.Replace, [999]));
            Assert.Throws<ArgumentOutOfRangeException>(() => renderer.CompositeLayers(inner, outer, (RmlBlendMode)999, []));
            renderer.CompositeLayers(inner, outer, RmlBlendMode.Replace, []);
            CheckDeviceState(innerTarget, viewport, scissor);
            renderer.PopLayer();
            CheckDeviceState(outerTarget, viewport, scissor);
            Assert.Throws<ArgumentOutOfRangeException>(() => renderer.CompositeLayers(inner, 0, RmlBlendMode.Blend, []));
            renderer.SetScissor(null);
            renderer.SetTransform(Matrix4x4.CreateTranslation(12, 14, 0));
            renderer.CompositeLayers(outer, 0, RmlBlendMode.Blend, []);
            renderer.PopLayer();
            CheckDeviceState(target, viewport, scissor);
            DrawBox(renderer, 0, 0, 2, 2, new(255, 255, 255));
            renderer.SetTransform(Matrix4x4.Identity);

            AssertPixel(target, 2, 2, new(128, 0, 127));
            AssertPixel(target, 5, 4, new(0, 255, 0));
            AssertPixel(target, 10, 6, Color.Blue);
            AssertPixel(target, 1, 20, Color.Blue);
            AssertPixel(target, 12, 14, Color.White);
            renderer.SetScissor(new(int.MinValue, 0, -2, 8));
            DrawBox(renderer, 0, 0, 16, 16, new(255, 255, 255));
            AssertPixel(target, 2, 2, new(128, 0, 127));
            renderer.SetScissor(null);
        }

        private void CheckDeviceState(GraphicsResource target, Viewport viewport, Rectangle scissor)
        {
            Assert.Same(target, Assert.Single(GraphicsDevice.GetRenderTargets()).RenderTarget);
            Assert.Equal(viewport, GraphicsDevice.Viewport);
            Assert.Equal(scissor, GraphicsDevice.ScissorRectangle);
            Assert.Same(BlendState.Additive, GraphicsDevice.BlendState);
            Assert.Equal(HostBlendFactor, GraphicsDevice.BlendFactor);
            Assert.Same(DepthStencilState.Default, GraphicsDevice.DepthStencilState);
            Assert.Same(RasterizerState.CullClockwise, GraphicsDevice.RasterizerState);
            Assert.Same(SamplerState.PointWrap, GraphicsDevice.SamplerStates[0]);
        }

        private void CheckFilterCapture(MonoGameRenderer renderer, RenderTarget2D target)
        {
            GraphicsDevice.Clear(Color.Transparent);
            renderer.PushLayer();
            DrawBox(renderer, 4, 3, 6, 8, new(0, 0, 0, 128));
            renderer.SetScissor(new(4, 3, 4, 6));
            var mask = renderer.SaveLayerAsMaskImage();
            Assert.NotEqual((nuint)0, mask);
            renderer.PopLayer();

            renderer.SetScissor(null);
            var layer = renderer.PushLayer();
            DrawBox(renderer, 2, 1, 16, 12, new(255, 0, 0));
            var opacity = renderer.CompileFilter("opacity", new(.5f, 0, default, default));
            Assert.NotEqual((nuint)0, opacity);
            Assert.Equal((nuint)0, renderer.CompileFilter("opacity", new(float.NaN, 0, default, default)));
            Assert.Equal((nuint)0, renderer.CompileFilter("unknown", default));
            renderer.CompositeLayers(layer, layer, RmlBlendMode.Replace, [mask, opacity]);
            Assert.Equal((nuint)0, renderer.SaveLayerAsTexture());
            renderer.SetScissor(new(-1, 0, 4, 4));
            Assert.Equal((nuint)0, renderer.SaveLayerAsTexture());
            renderer.SetScissor(new(2, 1, 10, 10));
            var cropped = renderer.SaveLayerAsTexture();
            Assert.NotEqual((nuint)0, cropped);
            renderer.PopLayer();
            renderer.ReleaseFilter(mask);
            renderer.ReleaseFilter(mask);
            renderer.ReleaseFilter(opacity);

            renderer.SetScissor(null);
            renderer.Draw(Box(13, 16, 10, 10, new(255, 255, 255)), QuadIndices, default, cropped);
            AssertPixel(target, 16, 20, new(64, 0, 0, 64));
            AssertPixel(target, 19, 20, Color.Transparent);
            AssertPixel(target, 16, 17, Color.Transparent);
            AssertPixel(target, 5, 5, Color.Transparent);
            renderer.ReleaseTexture(cropped);
            Assert.Throws<ArgumentException>(() => renderer.Draw([], [], default, cropped));
        }

        private void CheckLayerStencil(MonoGameRenderer renderer, RenderTarget2D target)
        {
            GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.Stencil, Color.Transparent, 1, 0);
            renderer.EnableClipMask(true);
            var geometry = Box(0, 0, 16, 16, default);
            renderer.SetTransform(Matrix4x4.CreateTranslation(2, 3, 100));
            renderer.RenderToClipMask(RmlClipMaskOperation.Set, geometry, QuadIndices, default);
            var layer = renderer.PushLayer();
            renderer.SetTransform(Matrix4x4.Identity);
            DrawBox(renderer, 0, 0, 32, 32, new(255, 0, 0));
            renderer.RenderToClipMask(RmlClipMaskOperation.Intersect, geometry, QuadIndices, new(6, 0));
            renderer.CompositeLayers(layer, 0, RmlBlendMode.Blend, []);
            renderer.PopLayer();
            DrawBox(renderer, 0, 0, 32, 5, new(0, 255, 0));
            renderer.EnableClipMask(false);
            AssertPixel(target, 8, 3, new(0, 255, 0));
            AssertPixel(target, 8, 7, Color.Red);
            AssertPixel(target, 4, 7, Color.Transparent);
            AssertPixel(target, 18, 7, Color.Transparent);
            AssertPixel(target, 8, 17, Color.Transparent);
        }

        private void CheckColorFilters(MonoGameRenderer renderer, RenderTarget2D target)
        {
            (string Name, float Value, Color Expected)[] cases =
            [
                ("brightness", 2, new(200, 100, 50, 128)),
                ("contrast", 0, new(64, 64, 64, 128)),
                ("invert", 1, new(28, 78, 103, 128)),
                ("grayscale", 1, new(59, 59, 59, 128)),
                ("sepia", 1, new(82, 73, 57, 128)),
                ("saturate", 0, new(59, 59, 59, 128)),
                ("hue-rotate", MathF.PI / 2, new(25, 73, 18, 128))
            ];
            foreach (var (name, value, expected) in cases)
            {
                GraphicsDevice.Clear(Color.Blue);
                var layer = renderer.PushLayer();
                DrawBox(renderer, 4, 3, 10, 8, new(100, 50, 25, 128));
                var filter = renderer.CompileFilter(name, new(value, 0, default, default));
                Assert.NotEqual((nuint)0, filter);
                renderer.SetScissor(new(6, 2, 8, 8));
                renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, [filter]);
                renderer.ReleaseFilter(filter);
                renderer.PopLayer();
                renderer.SetScissor(null);
                AssertPixel(target, 7, 7, expected);
                AssertPixel(target, 7, 2, Color.Transparent);
                AssertPixel(target, 5, 5, Color.Blue);
            }

            GraphicsDevice.Clear(Color.Transparent);
            var source = renderer.PushLayer();
            DrawBox(renderer, 4, 3, 10, 8, new(100, 50, 25, 128));
            var black = renderer.CompileFilter("brightness", default);
            var invert = renderer.CompileFilter("invert", new(1, 0, default, default));
            var opacity = renderer.CompileFilter("opacity", new(.5f, 0, default, default));
            renderer.CompositeLayers(source, source, RmlBlendMode.Replace, [black, invert, opacity]);
            renderer.CompositeLayers(source, 0, RmlBlendMode.Replace, []);
            renderer.PopLayer();
            renderer.ReleaseFilter(black);
            renderer.ReleaseFilter(invert);
            renderer.ReleaseFilter(opacity);
            AssertPixel(target, 7, 7, new(64, 64, 64, 64));
        }

        private void CheckSpatialFilters(MonoGameRenderer renderer, RenderTarget2D target)
        {
            GraphicsDevice.Clear(Color.Transparent);
            var layer = renderer.PushLayer();
            DrawBox(renderer, 10, 8, 8, 8, new(255, 0, 0));
            Assert.Equal((nuint)0, renderer.CompileFilter("blur", new(0, -1, default, default)));
            var blur = renderer.CompileFilter("blur", new(0, 1, default, default));
            Assert.NotEqual((nuint)0, blur);
            renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, [blur]);
            renderer.ReleaseFilter(blur);
            renderer.PopLayer();
            var glow = Pixel(target, 9, 12);
            Assert.InRange(glow.A, 60, 95);
            Assert.Equal(glow.A, glow.R);
            AssertPixel(target, 14, 7, glow);
            AssertPixel(target, 13, 12, Color.Red);
            AssertPixel(target, 5, 12, Color.Transparent);

            GraphicsDevice.Clear(Color.Transparent);
            var larger = renderer.PushLayer();
            DrawBox(renderer, 10, 8, 8, 8, new(255, 0, 0));
            blur = renderer.CompileFilter("blur", new(0, 6, default, default));
            renderer.SetScissor(new(2, 1, 25, 24));
            renderer.CompositeLayers(larger, 0, RmlBlendMode.Replace, [blur]);
            renderer.ReleaseFilter(blur);
            renderer.PopLayer();
            renderer.SetScissor(null);
            Assert.InRange(Pixel(target, 14, 12).A, 40, 160);
            Assert.InRange(Pixel(target, 6, 12).A, 5, 85);
            AssertPixel(target, 1, 12, Color.Transparent);

            CheckFramebufferAlignedBlur(renderer, target);

            GraphicsDevice.Clear(Color.Transparent);
            var source = renderer.PushLayer();
            DrawBox(renderer, 4, 3, 10, 10, new(128, 0, 0, 128));
            Assert.Equal((nuint)0, renderer.CompileFilter("drop-shadow", new(0, 0, default, new(float.PositiveInfinity, 0))));
            var shadow = renderer.CompileFilter("drop-shadow", new(0, 1, new(0, 0, 255, 128), new(9, 3)));
            Assert.NotEqual((nuint)0, shadow);
            renderer.CompositeLayers(source, 0, RmlBlendMode.Replace, [shadow]);
            renderer.ReleaseFilter(shadow);
            renderer.PopLayer();
            AssertPixel(target, 6, 4, new(128, 0, 0, 128));
            AssertPixel(target, 19, 10, new(0, 0, 64, 64));
            var fringe = Pixel(target, 23, 10);
            Assert.InRange(fringe.B, 12, 27);
            Assert.Equal(fringe.B, fringe.A);
        }

        private void CheckFramebufferAlignedBlur(MonoGameRenderer renderer, RenderTarget2D target)
        {
            var viewport = GraphicsDevice.Viewport;
            var hostScissor = new Rectangle(1, 2, 28, 27);
            GraphicsDevice.ScissorRectangle = hostScissor;
            GraphicsDevice.SamplerStates[0] = SamplerState.PointWrap;
            GraphicsDevice.Clear(Color.Blue);
            var layer = renderer.PushLayer();
            DrawBox(renderer, 3, 5, 8, 7, new(255, 0, 0));
            var blur = renderer.CompileFilter("blur", new(0, 6, default, default));
            renderer.SetScissor(new(2, 1, 25, 24));
            renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, [blur]);
            renderer.PopLayer();
            renderer.SetScissor(null);

            // Pinned GL3 readback for the same source, scissor and sigma, in top-down pixel coordinates.
            foreach (var (x, y, expected) in new[] { (5, 5, 35), (5, 7, 41), (5, 11, 37), (5, 15, 23), (3, 5, 38), (2, 1, 17) })
            {
                var pixel = Pixel(target, x, y);
                Assert.InRange((int)pixel.A, expected - 2, expected + 2);
                Assert.Equal(pixel.A, pixel.R);
                Assert.Equal((byte)0, pixel.B);
            }
            AssertPixel(target, 1, 7, Color.Blue);
            AssertPixel(target, 27, 8, Color.Blue);
            Assert.Equal(viewport, GraphicsDevice.Viewport);
            Assert.Equal(hostScissor, GraphicsDevice.ScissorRectangle);
            Assert.Same(SamplerState.PointWrap, GraphicsDevice.SamplerStates[0]);
            Assert.Same(target, Assert.Single(GraphicsDevice.GetRenderTargets()).RenderTarget);

            GraphicsDevice.Clear(Color.Blue);
            layer = renderer.PushLayer();
            DrawBox(renderer, 7, 3, 1, 16, new(255, 0, 0));
            renderer.SetScissor(new(7, 3, 1, 16));
            renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, [blur]);
            renderer.ReleaseFilter(blur);
            renderer.PopLayer();
            renderer.SetScissor(null);
            Assert.InRange(Pixel(target, 7, 10).A, 1, 254);
            AssertPixel(target, 6, 10, Color.Blue);
        }

        private void CheckContextOpacity(MonoGameRenderer renderer, RenderTarget2D target)
        {
            GraphicsDevice.Clear(Color.Blue);
            using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
            using var context = ui.CreateContext("layer-filter", 32, 32);
            using var document = context.LoadDocumentFromMemory("""
                <rml><head><style>
                   body { margin: 0; }
                   #box { display: block; width: 16px; height: 8px; background-color: #ff0000; filter: opacity(0.5); }
                   #colored { display: block; position: absolute; left: 18px; top: 0; width: 8px; height: 8px;
                       background-color: #ff0000; filter: grayscale(1) opacity(0.5); }
                   #backdrop { display: block; position: absolute; left: 18px; top: 12px; width: 8px; height: 8px;
                       backdrop-filter: invert(1); }
                </style></head><body><div id="box"/><div id="colored"/><div id="backdrop"/></body></rml>
                """).Show();
            context.Update().Render();
            Assert.Same(target, Assert.Single(GraphicsDevice.GetRenderTargets()).RenderTarget);
            AssertPixel(target, 3, 3, new(128, 0, 127));
            AssertPixel(target, 3, 12, Color.Blue);
            AssertPixel(target, 20, 3, new(27, 27, 154));
            AssertPixel(target, 20, 15, new(255, 255, 0));
        }

        private void CheckCustomBackdropBlur(MonoGameRenderer renderer, RenderTarget2D target)
        {
            using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
            using var context = ui.CreateContext("custom-backdrop", 32, 32);
            using var blur = Assert.IsType<RmlCompiledFilter>(context.GetRenderManager().CompileFilter("blur",
                new Dictionary<string, object?> { ["sigma"] = 1f }));
            ui.RegisterElementInstancer("backdrop-box", _ => new BackdropBox(blur));
            using var document = context.LoadDocumentFromMemory("""
                <rml><body style="margin:0"><backdrop-box style="display:block;width:32px;height:32px;clip:none"/></body></rml>
                """).Show();

            GraphicsDevice.Clear(Color.Blue);
            DrawBox(renderer, 0, 0, 12, 32, new(255, 0, 0));
            var (viewport, scissor) = SetHostState();
            context.Update().Render();
            CheckDeviceState(target, viewport, scissor);

            // At sigma 1 the three taps left of the scissor contribute about 30% red.
            AssertPixel(target, 12, 8, new(77, 0, 178));
            AssertPixel(target, 11, 8, Color.Red);
            AssertPixel(target, 12, 12, Color.Blue); // Inside the scissor, outside the stencil mask.
            AssertPixel(target, 12, 22, new(77, 0, 178));
            AssertPixel(target, 11, 22, Color.Red);
            AssertPixel(target, 12, 18, Color.Blue);
        }

        private sealed class BackdropBox(RmlCompiledFilter blur) : IRmlCustomElement
        {
            public void OnRender(RmlElementRenderContext draw)
            {
                draw.SetScissor(new(12, 20, 8, 6));
                Assert.True(draw.TryDrawLayer(layer =>
                {
                    Assert.True(layer.TryCompositeBackdrop(new(8, 16, 16, 14), [blur], RmlBackdropSource.EnclosingLayer));
                }));

                draw.SetScissor(new(12, 4, 8, 10));
                draw.ApplyClipMask(RmlClipMaskOperation.Set, Box(8, 6, 16, 4, default), QuadIndices);
                var before = draw.State;
                Assert.True(draw.TryCompositeBackdrop(new(8, 0, 16, 16), [blur]));
                Assert.Equal(before, draw.State);
            }
        }

        private static void DrawBox(MonoGameRenderer renderer, float x, float y, float width, float height, RmlColor color) =>
            renderer.Draw(Box(x, y, width, height, color), QuadIndices, default, 0);

        private static RmlVertex[] Box(float x, float y, float width, float height, RmlColor color) =>
        [
            new(new(x, y), color, new(0, 0)), new(new(x + width, y), color, new(1, 0)),
            new(new(x + width, y + height), color, new(1, 1)), new(new(x, y + height), color, new(0, 1))
        ];
    }
}
