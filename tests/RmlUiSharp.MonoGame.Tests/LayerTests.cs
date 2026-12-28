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
            Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters));
            Assert.False(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Shaders));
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
                CheckLayerStencil(renderer, target);
                CheckContextOpacity(renderer, target);

                renderer.PushLayer();
                renderer.Dispose();
                Assert.Same(target, Assert.Single(GraphicsDevice.GetRenderTargets()).RenderTarget);
                Assert.Throws<ObjectDisposedException>(() => renderer.PushLayer());
                Assert.Throws<ObjectDisposedException>(() => renderer.CompileFilter("opacity", default));
                Assert.Throws<ObjectDisposedException>(() => renderer.SaveLayerAsMaskImage());
            }
            finally { GraphicsDevice.SetRenderTarget(null); }
        }

        private void CheckNestedComposite(MonoGameRenderer renderer, RenderTarget2D target)
        {
            GraphicsDevice.Clear(Color.Blue);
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
            renderer.SetTransform(Matrix4x4.CreateTranslation(2, 3, 0));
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

        private void CheckContextOpacity(MonoGameRenderer renderer, RenderTarget2D target)
        {
            GraphicsDevice.Clear(Color.Blue);
            using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
            using var context = ui.CreateContext("layer-filter", 32, 32);
            using var document = context.LoadDocumentFromMemory("""
                <rml><head><style>
                   body { margin: 0; }
                   #box { display: block; width: 16px; height: 8px; background-color: #ff0000; filter: opacity(0.5); }
                </style></head><body><div id="box"/></body></rml>
                """).Show();
            context.Update().Render();
            Assert.Same(target, Assert.Single(GraphicsDevice.GetRenderTargets()).RenderTarget);
            AssertPixel(target, 3, 3, new(128, 0, 127));
            AssertPixel(target, 3, 12, Color.Blue);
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
