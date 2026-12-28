using System.Numerics;
using Microsoft.Xna.Framework.Graphics;
using Color = Microsoft.Xna.Framework.Color;

namespace RmlUiSharp.MonoGame.Tests;

public partial class GraphicsTests
{
    private sealed partial class TestGame
    {
        private const string LinearGradient = "linear-gradient";
        private const string RadialGradient = "radial-gradient";
        private const string ConicGradient = "conic-gradient";

        private static RmlShaderParameters Gradient => new(false, default, new(16, 0), new(8.5f, 8.5f), new(8, 8),
            0, "", default, [new(0, new(128, 0, 0, 128)), new(1, new(0, 0, 128, 128))]);

        private void CheckShaderEffects(MonoGameRenderer renderer, RenderTarget2D target)
        {
            Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Shaders));
            CheckGradientShapes(renderer, target);
            CheckRepeatedGradients(renderer, target);
            CheckShaderValidation(renderer, target);
            CheckGradientClipping(renderer, target);
            CheckCreation(renderer, target);
            CheckCssGradientDecorator(renderer, target);
            CheckCssDepthTransforms(renderer, target);
        }

        private void CheckGradientShapes(MonoGameRenderer renderer, RenderTarget2D target)
        {
            var geometry = ShaderBox(16, new(255, 255, 255));
            Render(LinearGradient);
            AssertGradientDirection(Pixel(target, 1, 8), Pixel(target, 14, 8));
            AssertPixel(target, 7, 8, new(70, 0, 58, 128));
            Render(RadialGradient);
            AssertGradientDirection(Pixel(target, 8, 8), Pixel(target, 1, 8));
            Render(ConicGradient);
            AssertGradientDirection(Pixel(target, 14, 8), Pixel(target, 1, 8));

            void Render(string name)
            {
                GraphicsDevice.Clear(Color.Transparent);
                var handle = renderer.CompileShader(name, Gradient);
                Assert.NotEqual((nuint)0, handle);
                renderer.RenderShader(handle, geometry, QuadIndices, default, nuint.MaxValue);
                renderer.ReleaseShader(handle);
            }
        }

        private void CheckRepeatedGradients(MonoGameRenderer renderer, RenderTarget2D target)
        {
            var stops = new RmlColorStop[] { new(0, new(128, 0, 0, 128)), new(.5f, new(0, 0, 128, 128)) };
            var repeat = Gradient with { Repeating = true, ColorStops = stops };
            var geometry = ShaderBox(16, new(255, 255, 255));
            Render(LinearGradient);
            AssertPixel(target, 9, 8, Pixel(target, 1, 8));
            AssertGradientDirection(Pixel(target, 1, 8), Pixel(target, 6, 8));
            Render(RadialGradient);
            AssertPixel(target, 13, 8, Pixel(target, 9, 8));
            AssertGradientDirection(Pixel(target, 9, 8), Pixel(target, 11, 8));
            Render(ConicGradient);
            AssertPixel(target, 14, 8, Pixel(target, 2, 8));
            AssertGradientDirection(Pixel(target, 14, 6), Pixel(target, 10, 14));

            void Render(string name)
            {
                GraphicsDevice.Clear(Color.Transparent);
                var handle = renderer.CompileShader(name, repeat);
                Assert.NotEqual((nuint)0, handle);
                renderer.RenderShader(handle, geometry, QuadIndices, default, 0);
                renderer.ReleaseShader(handle);
            }
        }

        private void CheckShaderValidation(MonoGameRenderer renderer, RenderTarget2D target)
        {
            var stops = Gradient.ColorStops;
            Assert.Equal((nuint)0, renderer.CompileShader("not-a-decorator", Gradient));
            Assert.Equal((nuint)0, renderer.CompileShader(LinearGradient, Gradient with { ColorStops = [] }));
            Assert.Equal((nuint)0, renderer.CompileShader(LinearGradient, Gradient with { ColorStops = [stops[1], stops[0]] }));
            Assert.Equal((nuint)0, renderer.CompileShader(LinearGradient, Gradient with { ColorStops = [new(float.NaN, default)] }));
            Assert.Equal((nuint)0, renderer.CompileShader(LinearGradient, Gradient with { Repeating = true, ColorStops = [stops[0], stops[0]] }));
            Assert.Equal((nuint)0, renderer.CompileShader(RadialGradient, Gradient with { Radius = Vector2.Zero }));
            Assert.Equal((nuint)0, renderer.CompileShader(ConicGradient, Gradient with { Angle = float.NaN }));

            GraphicsDevice.Clear(Color.Transparent);
            var geometry = ShaderBox(16, new(255, 255, 255));
            var solid = renderer.CompileShader(LinearGradient, Gradient with { P1 = Vector2.Zero });
            Assert.NotEqual((nuint)0, solid);
            renderer.RenderShader(solid, geometry, QuadIndices, default, 0);
            AssertPixel(target, 14, 8, new(128, 0, 0, 128));
            Assert.Throws<ArgumentException>(() => renderer.RenderShader(solid, geometry, [0], default, 0));
            renderer.ReleaseShader(solid);
            renderer.ReleaseShader(solid);
            Assert.Throws<ArgumentException>(() => renderer.RenderShader(solid, geometry, QuadIndices, default, 0));
        }

        private void CheckGradientClipping(MonoGameRenderer renderer, RenderTarget2D target)
        {
            var geometry = ShaderBox(16, new(128, 128, 128, 128));
            var red = new RmlColor(128, 0, 0, 128);
            var blue = new RmlColor(0, 0, 128, 128);
            var stops = new RmlColorStop[] { new(0, red), new(.5f, red), new(.5f, blue), new(1, blue) };
            var handle = renderer.CompileShader(LinearGradient, Gradient with { ColorStops = stops });
            Assert.NotEqual((nuint)0, handle);
            try
            {
                GraphicsDevice.Clear(ClearOptions.Target | ClearOptions.Stencil, Color.Transparent, 1, 0);
                renderer.EnableClipMask(true);
                renderer.RenderToClipMask(RmlClipMaskOperation.Set, Box(4, 4, 13, 10, new(255, 255, 255)), QuadIndices, default);
                renderer.SetScissor(new RmlClip(6, 5, 14, 12));
                renderer.SetTransform(Matrix4x4.CreateTranslation(2, 1, 0));
                renderer.RenderShader(handle, geometry, QuadIndices, new Vector2(1, 1), 0);
                AssertPixel(target, 10, 8, new(64, 0, 0, 64));
                AssertPixel(target, 11, 8, new(0, 0, 64, 64));
                AssertPixel(target, 5, 8, Color.Transparent);
                AssertPixel(target, 17, 8, Color.Transparent);
                AssertPixel(target, 10, 4, Color.Transparent);
            }
            finally
            {
                renderer.ReleaseShader(handle);
                renderer.SetTransform(Matrix4x4.Identity);
                renderer.SetScissor(null);
                renderer.EnableClipMask(false);
            }
        }

        private void CheckCreation(MonoGameRenderer renderer, RenderTarget2D target)
        {
            var creation = Gradient with { Value = "creation", Dimensions = new(16, 16), ColorStops = [] };
            Assert.Equal((nuint)0, renderer.CompileShader("shader", creation with { Dimensions = Vector2.Zero }));
            var handle = renderer.CompileShader("shader", creation);
            Assert.NotEqual((nuint)0, handle);
            var geometry = ShaderBox(1, new(128, 128, 128, 128));
            try
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => renderer.RenderShader(handle, geometry, QuadIndices, default, 0, double.NaN));
                GraphicsDevice.Clear(Color.Transparent);
                renderer.RenderShader(handle, geometry, QuadIndices, default, 0, .1);
                var first = Pixel(target, 4, 3);
                GraphicsDevice.Clear(Color.Transparent);
                renderer.RenderShader(handle, geometry, QuadIndices, default, 0, 1.5);
                var second = Pixel(target, 4, 3);
                Assert.InRange(first.A, (byte)127, (byte)129);
                Assert.InRange(second.A, (byte)127, (byte)129);
                Assert.NotEqual(first, second);
            }
            finally { renderer.ReleaseShader(handle); }
        }

        private void CheckCssGradientDecorator(MonoGameRenderer renderer, RenderTarget2D target)
        {
            GraphicsDevice.Clear(Color.Transparent);
            using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
            using var context = ui.CreateContext("mono-game-gradient", 32, 32);
            using var document = context.LoadDocumentFromMemory("""
                <rml><head><style>
                body { margin: 0; }
                #gradient { display: block; width: 16px; height: 16px; decorator: linear-gradient(to right, #f008, #00f8); }
                </style></head><body><div id="gradient"/></body></rml>
                """).Show();
            context.Update().Render();
            AssertGradientDirection(Pixel(target, 1, 8), Pixel(target, 14, 8));
            AssertPixel(target, 16, 8, Color.Transparent);
        }

        private static void AssertGradientDirection(Color red, Color blue)
        {
            Assert.True(red.R > red.B && blue.B > blue.R, $"Expected a red-to-blue gradient, got {red} then {blue}.");
        }

        private void CheckCssDepthTransforms(MonoGameRenderer renderer, RenderTarget2D target)
        {
            GraphicsDevice.Clear(Color.Transparent);
            using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
            using var context = ui.CreateContext("mono-game-depth", 32, 32);
            using var document = context.LoadDocumentFromMemory("""
                <rml><head><style>
                body { margin: 0; }
                div { display: block; position: absolute; left: 2px; height: 8px; }
                #solid { top: 2px; width: 8px; background-color: red; transform: translate(4px, 3px) translateZ(100px); }
                #gradient { top: 17px; width: 16px; decorator: linear-gradient(to right, red, blue);
                            transform: translate3d(4px, 1px, -100px); }
                </style></head><body><div id="solid"/><div id="gradient"/></body></rml>
                """).Show();
            context.Update().Render();
            AssertPixel(target, 7, 6, Color.Red);
            AssertPixel(target, 3, 3, Color.Transparent);
            AssertGradientDirection(Pixel(target, 7, 22), Pixel(target, 20, 22));
            AssertPixel(target, 3, 22, Color.Transparent);
        }

        private static RmlVertex[] ShaderBox(float uvSize, RmlColor color) =>
        [
            new(new(0, 0), color, new(0, 0)), new(new(16, 0), color, new(uvSize, 0)),
            new(new(16, 16), color, new(uvSize, uvSize)), new(new(0, 16), color, new(0, uvSize))
        ];
    }
}
