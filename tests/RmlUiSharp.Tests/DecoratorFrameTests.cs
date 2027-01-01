using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DecoratorFrameTests
{
    private static readonly RmlDecoratorProperty[] Schema = [new("tint", "red", "color")];
    private static readonly RmlClip Clip = new(2, 3, 20, 20);
    private static readonly RmlColor Red = new(255, 0, 0);
    private static readonly RmlColor Blue = new(0, 0, 255);

    [Fact]
    public void FrameCallbackReusesCachedGeometryAndRestoresStateBeforeDefaultReplay()
    {
        var renderer = new Recorder();
        var clock = new Clock { Time = 1.5 };
        var framed = new Quad(Red);
        var ordinary = new Quad(Blue);
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(clock).Build())
        {
            using var context = ui.CreateContext("canvas", 40, 30);
            var times = new List<double>();
            ui.RegisterDecoratorInstancer("frame-quad", Schema, _ => framed.WithRenderCallback(draw =>
            {
                Assert.Equal(RmlBoxArea.Content, draw.Area);
                Assert.Equal(new Vector2(10, 8), draw.Size);
                Assert.Equal(1, draw.MeshCount);
                Assert.Equal(Matrix4x4.Identity, draw.Transform);
                Assert.Throws<InvalidOperationException>(() => context.Update());
                times.Add(draw.ElapsedTime);
                draw.SetTransform(Matrix4x4.CreateTranslation(times.Count, 4, 0)).IntersectScissor(Clip)
                    .DrawRetainedMesh(0, new(1.4f, 2.4f));
            }));
            ui.RegisterDecoratorInstancer("ordinary-quad", Schema, _ => ordinary);
            using var document = context.LoadDocumentFromMemory("""
                <rml><head><style>
                body { margin: 0; }
                #frame { position: absolute; left: 4px; top: 5px; width: 10px; height: 8px;
                         decorator: ordinary-quad(blue) content-box, frame-quad(red) content-box; }
                </style></head><body><div id="frame"/></body></rml>
                """).Show();

            context.Update().Render();
            int generations = framed.Generates;
            clock.Time = 2.75;
            context.Render();

            Assert.Equal(new[] { 1.5, 2.75 }, times);
            Assert.Equal(generations, framed.Generates);
            Assert.Equal(2, renderer.Compiles);
            var rendered = renderer.Draws.Where(call => call.Color == Red).ToArray();
            Assert.Equal(2, rendered.Length);
            Assert.Equal(rendered[0].Handle, rendered[1].Handle);
            Assert.All(rendered, call =>
            {
                Assert.Equal(new Vector2(5, 7), call.Translation);
                Assert.Equal(Clip, call.Scissor);
            });
            Assert.Equal(Matrix4x4.CreateTranslation(1, 4, 0), rendered[0].Transform);
            Assert.Equal(Matrix4x4.CreateTranslation(2, 4, 0), rendered[1].Transform);
            var replayed = renderer.Draws.Where(call => call.Color == Blue).ToArray();
            Assert.Equal(2, replayed.Length);
            Assert.All(replayed, call =>
            {
                Assert.Equal(new Vector2(4, 5), call.Translation);
                Assert.Equal(Matrix4x4.Identity, call.Transform);
                Assert.Null(call.Scissor);
            });
        }
        Assert.Equal(1, framed.Releases);
        Assert.Equal(1, ordinary.Releases);
        Assert.Equal(2, renderer.Releases);
    }

    [Fact]
    public void FailedResourceAwareFrameRestoresDrawingStateAndCanReuseTheSavedMeshes()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        var quad = new Quad(Red);
        var error = new InvalidOperationException("The decorator frame could not draw.");
        bool fail = true;
        ui.RegisterDecoratorInstancerWithResources("frame-quad", Schema, _ => quad.WithRenderCallback(draw =>
        {
            draw.SetTransform(Matrix4x4.CreateScale(2)).IntersectScissor(Clip);
            if (fail) throw error;
            draw.DrawRetainedGeometry();
        }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin: 0; }
            #frame { width: 10px; height: 8px; decorator: frame-quad(red) content-box; }
            </style></head><body><div id="frame"/></body></rml>
            """).Show();

        context.Update();
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Empty(renderer.Draws);
        Assert.Null(renderer.Scissor);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);
        int generations = quad.Generates;

        fail = false;
        context.Render();
        Assert.Equal(generations, quad.Generates);
        Assert.Equal(Clip, Assert.Single(renderer.Draws).Scissor);
        Assert.Null(renderer.Scissor);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);
    }

    [Fact]
    public void RetainedDecoratorMeshBorrowsAFileTextureWithoutChangingItsDefaultReplay()
    {
        var renderer = new Recorder();
        var otherRenderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(new Paths()).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var other = ui.CreateContext("other", 40, 30, otherRenderer);
        const string selectedPath = "theme/definition.rcss/atlas.tga";
        var declaration = new RmlTextureSource("atlas.tga", "theme/definition.rcss");
        var selected = context.GetRenderManager().GetTexture(declaration);
        var missing = context.GetRenderManager().GetTexture(new("?missing"));
        var texture = other.GetRenderManager().GetTexture(declaration);
        var quad = new Quad(Red, "?original");
        ui.RegisterDecoratorInstancer("frame-quad", Schema, _ => quad.WithRenderCallback(draw =>
        {
            Assert.Equal(ReferenceEquals(texture, selected), draw.DrawRetainedMeshWithFileTexture(0, texture, new(1.4f, 2.4f)));
            draw.DrawRetainedMesh(0);
        }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin: 0; }
            #frame { position: absolute; left: 4px; top: 5px; width: 10px; height: 8px;
                     decorator: frame-quad(red) content-box; }
            </style></head><body><div id="frame"/></body></rml>
            """, "drawing/page.rml").Show();

        context.Update();
        Assert.Throws<RmlException>(() => context.Render());
        Assert.Empty(renderer.Draws);
        Assert.Empty(otherRenderer.Loads);
        Assert.Equal("?original", Assert.Single(renderer.Loads));

        texture = missing;
        context.Render();
        var original = Assert.Single(renderer.Draws);
        Assert.Equal((nuint)81, original.Texture);
        Assert.Equal(new Vector2(4, 5), original.Translation);

        texture = selected;
        context.Render();
        Assert.Equal(new[] { "?original", "?missing", selectedPath }, renderer.Loads);
        var overridden = renderer.Draws[1];
        Assert.Equal(new Vector2(5, 7), overridden.Translation);
        Assert.Equal((nuint)83, overridden.Texture);
        Assert.Equal(original, renderer.Draws[2]);

        Assert.True(ui.ReleaseTexture(selectedPath, renderer));
        context.Render();
        Assert.Equal((nuint)84, renderer.Draws[3].Texture);
        Assert.Equal(original, renderer.Draws[4]);
        Assert.All(renderer.Draws, draw => Assert.Equal(original.Handle, draw.Handle));
        Assert.Equal(1, renderer.Compiles);
    }

    [Fact]
    public void RetainedDecoratorMeshRetriesCallbackTextureUploadsAndKeepsItsOriginalTexture()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var sibling = ui.CreateContext("owner", 40, 30, renderer);
        using var other = ui.CreateContext("other", 40, 30, new Recorder());
        int foreignUploads = 0, attempts = 0;
        using var foreign = other.GetRenderManager().MakeCallbackTexture(_ =>
        {
            foreignUploads++;
            return new(101, 4, 4);
        });
        var failure = new InvalidOperationException("The decorator upload failed.");
        using var selected = sibling.GetRenderManager().MakeCallbackTexture(backend =>
        {
            Assert.Same(renderer, backend);
            Assert.Throws<InvalidOperationException>(() => context.Update());
            return ++attempts switch
            {
                1 => throw failure,
                2 => default,
                _ => new((nuint)(100 + attempts), 4, 4)
            };
        });
        var texture = foreign;
        List<bool> drawn = [];
        var quad = new Quad(Red, "?original");
        ui.RegisterDecoratorInstancer("frame-quad", Schema, _ => quad.WithRenderCallback(draw =>
        {
            drawn.Add(draw.DrawRetainedMeshWithTexture(0, texture, new(1.4f, 2.4f)));
            draw.DrawRetainedMesh(0);
        }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin: 0; }
            #frame { position: absolute; left: 4px; top: 5px; width: 10px; height: 8px;
                     decorator: frame-quad(red) content-box; }
            </style></head><body><div id="frame"/></body></rml>
            """).Show();

        context.Update();
        Assert.Throws<RmlException>(() => context.Render());
        Assert.Equal(0, foreignUploads);
        texture = selected;
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Empty(renderer.Draws);

        context.Render().Render().Render();
        Assert.Equal([false, true, true], drawn);
        Assert.Equal(3, attempts);
        Assert.Equal([(nuint)81, 103, 81, 103, 81], renderer.Draws.Select(call => call.Texture));
        Assert.Equal(new Vector2(5, 7), renderer.Draws[1].Translation);
        Assert.Equal(renderer.Draws[0], renderer.Draws[2]);

        ui.ReleaseTextures(renderer);
        Assert.Contains((nuint)103, renderer.ReleasedTextures);
        context.Render();
        Assert.Equal((nuint)104, renderer.Draws[^2].Texture);
        Assert.Equal((nuint)82, renderer.Draws[^1].Texture);
        Assert.Equal(1, renderer.Compiles);
        Assert.All(renderer.Draws, call => Assert.Equal(renderer.Draws[0].Handle, call.Handle));
        selected.Dispose();
        Assert.Contains((nuint)104, renderer.ReleasedTextures);
        Assert.Throws<ObjectDisposedException>(() => context.Render());
        Assert.Equal(7, renderer.Draws.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetainedDecoratorShaderBorrowsTheMeshAndItsOriginalTexture(bool textured)
    {
        var renderer = new ShaderRecorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var owner = ui.CreateContext("owner", 40, 30, renderer);
        using var other = ui.CreateContext("other", 40, 30, new ShaderRecorder());
        using var selected = Assert.IsType<RmlCompiledShader>(owner.GetRenderManager().CompileShader("custom"));
        using var foreign = Assert.IsType<RmlCompiledShader>(other.GetRenderManager().CompileShader("custom"));
        owner.Dispose();
        var shader = foreign;
        var quad = new Quad(Red, textured ? "?original" : null);
        ui.RegisterDecoratorInstancer("frame-quad", Schema, _ => quad.WithRenderCallback(draw =>
        {
            draw.IntersectScissor(Clip).DrawRetainedMeshWithShader(0, shader, new(1.4f, 2.4f));
            draw.DrawRetainedMesh(0);
        }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin: 0; }
            #frame { position: absolute; left: 4px; top: 5px; width: 10px; height: 8px;
                     decorator: frame-quad(red) content-box; }
            </style></head><body><div id="frame"/></body></rml>
            """).Show();

        context.Update();
        Assert.Throws<RmlException>(() => context.Render());
        Assert.Empty(renderer.ShaderDraws);
        Assert.Empty(renderer.Draws);
        shader = selected;
        var error = new InvalidOperationException("The decorator shader draw failed.");
        renderer.Failure = error;
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Single(renderer.ShaderDraws);
        Assert.Empty(renderer.Draws);
        Assert.Null(renderer.Scissor);

        renderer.Failure = null;
        context.Render().Render();
        Assert.Equal(1, renderer.Compiles);
        Assert.Equal(3, renderer.ShaderDraws.Count);
        Assert.Equal(2, renderer.Draws.Count);
        var original = renderer.Draws[0];
        Assert.Equal(new Vector2(4, 5), original.Translation);
        Assert.Equal(textured ? (nuint)81 : 0, original.Texture);
        Assert.Equal(original, renderer.Draws[1]);
        Assert.All(renderer.ShaderDraws, call =>
        {
            Assert.Equal((nuint)71, call.Shader);
            Assert.Equal(original.Handle, call.Geometry);
            Assert.Equal(original.Texture, call.Texture);
            Assert.Equal(new Vector2(5, 7), call.Translation);
        });
        Assert.Empty(renderer.ReleasedShaders);
        selected.Dispose();
        Assert.Equal((nuint)71, Assert.Single(renderer.ReleasedShaders));
        Assert.Throws<ObjectDisposedException>(() => context.Render());
        Assert.Equal(3, renderer.ShaderDraws.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetainedDecoratorShaderBorrowsAnExplicitTextureWithoutChangingOrdinaryDraws(bool useFileTexture)
    {
        var renderer = new ShaderRecorder();
        var otherRenderer = new ShaderRecorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(new Paths()).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var other = ui.CreateContext("other", 40, 30, otherRenderer);
        var manager = context.GetRenderManager();
        var otherManager = other.GetRenderManager();
        using var localShader = Assert.IsType<RmlCompiledShader>(manager.CompileShader("custom"));
        using var foreignShader = Assert.IsType<RmlCompiledShader>(otherManager.CompileShader("custom"));
        var declaration = new RmlTextureSource("atlas.tga", "theme/definition.rcss");
        var localFile = manager.GetTexture(declaration);
        var foreignFile = otherManager.GetTexture(declaration);
        var missingFile = manager.GetTexture(new("?missing"));
        int uploads = 0, foreignUploads = 0;
        using var localTexture = manager.MakeCallbackTexture(_ => ++uploads == 1 ? default : new(104, 4, 4));
        using var foreignTexture = otherManager.MakeCallbackTexture(_ => { ++foreignUploads; return new(105, 4, 4); });
        var shader = foreignShader;
        bool foreign = false, missing = true;
        var quad = new Quad(Red, "?original");
        ui.RegisterDecoratorInstancer("frame-quad", Schema, _ => quad.WithRenderCallback(draw =>
        {
            draw.IntersectScissor(Clip);
            var offset = new Vector2(1.4f, 2.4f);
            bool drawn = useFileTexture
                ? draw.DrawRetainedMeshWithTextureAndShader(0, foreign ? foreignFile : missing ? missingFile : localFile, shader, offset)
                : draw.DrawRetainedMeshWithTextureAndShader(0, foreign ? foreignTexture : localTexture, shader, offset);
            Assert.Equal(!missing, drawn);
            draw.DrawRetainedMesh(0);
        }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin: 0; }
            #frame { position: absolute; left: 4px; top: 5px; width: 10px; height: 8px;
                     decorator: frame-quad(red) content-box; }
            </style></head><body><div id="frame"/></body></rml>
            """).Show();

        context.Update();
        Assert.Throws<RmlException>(() => context.Render());
        shader = localShader;
        foreign = true;
        Assert.Throws<RmlException>(() => context.Render());
        Assert.Empty(renderer.Draws);
        Assert.Empty(renderer.ShaderDraws);
        Assert.Empty(otherRenderer.Loads);
        Assert.Equal(0, uploads);
        Assert.Equal(0, foreignUploads);
        Assert.Null(renderer.Scissor);

        foreign = false;
        context.Render();
        Assert.Empty(renderer.ShaderDraws);
        var original = Assert.Single(renderer.Draws);
        Assert.Equal((nuint)81, original.Texture);
        missing = false;

        var failure = new InvalidOperationException("The decorator shader draw with an explicit texture failed.");
        renderer.Failure = failure;
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => context.Render()));
        var failedDraw = Assert.Single(renderer.ShaderDraws);
        Assert.Single(renderer.Draws);
        Assert.Null(renderer.Scissor);

        renderer.Failure = null;
        context.Render();

        Assert.Equal(2, renderer.ShaderDraws.Count);
        var shaded = renderer.ShaderDraws[1];
        Assert.Equal(failedDraw, shaded);
        Assert.Equal((nuint)71, shaded.Shader);
        Assert.Equal(original.Handle, shaded.Geometry);
        Assert.Equal(new Vector2(5, 7), shaded.Translation);
        Assert.Equal(useFileTexture ? (nuint)83 : 104, shaded.Texture);
        Assert.Equal(Clip, shaded.Scissor);
        Assert.Equal(original, renderer.Draws[1]);
        Assert.Equal(1, renderer.Compiles);
        Assert.Equal(useFileTexture ? 0 : 2, uploads);
        Assert.Equal(useFileTexture ? ["?original", "?missing", "theme/definition.rcss/atlas.tga"] : ["?original"], renderer.Loads);
        Assert.Null(renderer.Scissor);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FilteredMeshBlendsOntoTheEnclosingTargetAndRestoresTheDecoratorState(bool nested)
    {
        var renderer = new LayerRecorder { DeclaresLayers = !nested };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var owner = ui.CreateContext("owner", 40, 30, renderer);
        using var first = Assert.IsType<RmlCompiledFilter>(owner.GetRenderManager().CompileFilter("custom"));
        using var second = Assert.IsType<RmlCompiledFilter>(context.GetRenderManager().CompileFilter("custom"));
        owner.Dispose();
        var quad = new Quad(Red, "?original");
        var transform = Matrix4x4.CreateTranslation(1, 2, 0);
        ui.RegisterDecoratorInstancer("frame-quad", Schema, _ => quad.WithRenderCallback(draw =>
        {
            draw.SetTransform(transform);
            if (nested) draw.IntersectScissor(Clip);
            Assert.True(draw.TryDrawRetainedMeshWithFilters(0, [second, first], new(1.4f, 2.4f)));
            Assert.Equal(transform, draw.Transform);
            draw.DrawRetainedMesh(0);
        }));
        using var document = context.LoadDocumentFromMemory(FilterMarkup(nested)).Show();
        context.Update().Render();

        var viewport = new RmlClip(0, 0, 40, 30);
        Assert.Equal(viewport, renderer.PushScissors[^1]);
        var composite = renderer.Composites[0];
        Assert.Equal(nested ? (nuint)2 : 1, composite.Source);
        Assert.Equal(nested ? (nuint)1 : 0, composite.Destination);
        Assert.Equal(RmlBlendMode.Blend, composite.Blend);
        Assert.Equal([(nuint)62, 61], composite.Filters);
        Assert.Equal(nested ? Clip : viewport, composite.Scissor);
        Assert.Equal(nested ? 2 : 1, renderer.Composites.Count);
        Assert.Equal(nested ? new[] { 2, 1 } : [1, 0], renderer.DrawDepths);
        Assert.Equal(2, renderer.Draws.Count);
        var original = renderer.Draws[1];
        Assert.Equal((nuint)81, original.Texture);
        Assert.Equal(new Vector2(4, 5), original.Translation);
        Assert.Equal(transform, original.Transform);
        Assert.Equal(nested ? Clip : (RmlClip?)null, original.Scissor);
        Assert.Equal(original with { Translation = new(5, 7) }, renderer.Draws[0]);
        Assert.Equal(1, renderer.Compiles);
        Assert.Equal(0, renderer.Depth);
        Assert.Null(renderer.Scissor);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);
    }

    [Fact]
    public void FilteredMeshRejectsInvalidFiltersAndSkipsEmptyClipsOrFailedPushes()
    {
        var renderer = new LayerRecorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var other = ui.CreateContext("other", 40, 30, new LayerRecorder());
        using var local = Assert.IsType<RmlCompiledFilter>(context.GetRenderManager().CompileFilter("custom"));
        using var foreign = Assert.IsType<RmlCompiledFilter>(other.GetRenderManager().CompileFilter("custom"));
        RmlCompiledFilter[] filters = [local, foreign];
        bool empty = false;
        var quad = new Quad(Red);
        ui.RegisterDecoratorInstancer("frame-quad", Schema, _ => quad.WithRenderCallback(draw =>
        {
            if (empty) draw.IntersectScissor(new(0, 0, 0, 0));
            Assert.False(draw.TryDrawRetainedMeshWithFilters(0, filters));
        }));
        using var document = context.LoadDocumentFromMemory(FilterMarkup(false)).Show();
        context.Update();
        Assert.Throws<RmlException>(() => context.Render());
        filters = [];
        Assert.Throws<ArgumentException>(() => context.Render());
        filters = [local];
        empty = true;
        context.Render();
        Assert.Empty(renderer.PushScissors);
        empty = false;
        renderer.RefusePush = true;
        context.Render();
        Assert.Single(renderer.PushScissors);
        Assert.Equal(0, renderer.Pops);
        local.Dispose();
        Assert.Throws<ObjectDisposedException>(() => context.Render());
        Assert.Single(renderer.PushScissors);
        Assert.Empty(renderer.Draws);
        Assert.Empty(renderer.Composites);
        Assert.Null(renderer.Scissor);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FilteredMeshDeclinesUndeclaredLayerSupportOrOverlappingHandlesWithoutTouchingTheParent(bool nested)
    {
        var renderer = new LayerRecorder { DeclaresLayers = false, OverlapHandles = true };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var filter = Assert.IsType<RmlCompiledFilter>(context.GetRenderManager().CompileFilter("custom"));
        var quad = new Quad(Red);
        ui.RegisterDecoratorInstancer("frame-quad", Schema, _ => quad.WithRenderCallback(draw =>
        {
            Assert.False(draw.TryDrawRetainedMeshWithFilters(0, [filter]));
            draw.DrawRetainedMesh(0);
        }));
        using var document = context.LoadDocumentFromMemory(FilterMarkup(nested)).Show();
        context.Update().Render();
        Assert.Equal(nested ? 1 : 0, Assert.Single(renderer.DrawDepths));
        Assert.Equal(nested ? 2 : 0, renderer.PushScissors.Count);
        Assert.Equal(nested ? 2 : 0, renderer.Pops);
        Assert.Equal(nested ? 1 : 0, renderer.Composites.Count);
        Assert.Equal(0, renderer.Depth);
    }

    [Theory]
    [InlineData("draw")]
    [InlineData("restore")]
    [InlineData("composite")]
    public void FilteredMeshAlwaysPopsAfterRendererFailureAndCanRetry(string stage)
    {
        var renderer = new LayerRecorder { FailedStage = stage };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var filter = Assert.IsType<RmlCompiledFilter>(context.GetRenderManager().CompileFilter("custom"));
        var quad = new Quad(Red);
        ui.RegisterDecoratorInstancer("frame-quad", Schema, _ => quad.WithRenderCallback(draw =>
            Assert.True(draw.TryDrawRetainedMeshWithFilters(0, [filter]))));
        using var document = context.LoadDocumentFromMemory(FilterMarkup(false)).Show();
        context.Update();
        Assert.Same(renderer.Failure, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Equal(stage == "draw" ? 0 : 1, renderer.Draws.Count);
        Assert.Empty(renderer.Composites);
        Assert.Equal(0, renderer.Depth);
        Assert.Equal(1, renderer.Pops);
        Assert.Null(renderer.Scissor);
        renderer.FailedStage = null;
        context.Render();
        Assert.Single(renderer.Composites);
        Assert.Equal(2, renderer.Pops);
        Assert.Equal(0, renderer.Depth);
        Assert.Null(renderer.Scissor);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    public void FilteredMeshReassertsThePreLayerScissorAfterARejectedRestore(bool clipped, bool refusePush, bool afterPop)
    {
        var renderer = new LayerRecorder { RefusePush = refusePush };
        RmlClip? expected = clipped ? Clip : null;
        renderer.FailNextScissor = region => renderer.PushScissors.Count > 0 && region == expected &&
            (!afterPop || renderer.Pops > 0);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var filter = Assert.IsType<RmlCompiledFilter>(context.GetRenderManager().CompileFilter("custom"));
        var quad = new Quad(Red);
        ui.RegisterDecoratorInstancer("frame-quad", Schema, _ => quad.WithRenderCallback(draw =>
        {
            if (clipped) draw.IntersectScissor(Clip);
            try { Assert.True(draw.TryDrawRetainedMeshWithFilters(0, [filter])); }
            finally { draw.DrawRetainedMesh(0); }
        }));
        using var document = context.LoadDocumentFromMemory(FilterMarkup(false)).Show();
        context.Update();
        Assert.Same(renderer.Failure, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Null(renderer.FailNextScissor);
        Assert.Equal(afterPop ? 1 : 0, renderer.Composites.Count);
        Assert.Equal(refusePush ? 0 : 1, renderer.Pops);
        Assert.Equal(0, renderer.Depth);
        Assert.Equal(0, renderer.DrawDepths[^1]);
        Assert.Equal(expected, renderer.Draws[^1].Scissor);
        Assert.Null(renderer.Scissor);

        renderer.RefusePush = false;
        context.Render();
        Assert.Equal(afterPop ? 2 : 1, renderer.Composites.Count);
        Assert.Equal(expected, renderer.Draws[^2].Scissor);
        Assert.Equal(expected, renderer.Draws[^1].Scissor);
        Assert.Equal(0, renderer.Depth);
        Assert.Null(renderer.Scissor);
    }

    // RmlUi needs a document style sheet to instance even inline decorators.
    private static string FilterMarkup(bool nested) => $$"""
        <rml><head><style>body { margin: 0; }</style></head><body>
            <div style="width:40px;height:30px;{{(nested ? "filter:opacity(0.7)" : "")}}">
                <div style="position:absolute;left:4px;top:5px;width:10px;height:8px;clip:none;
                            decorator:frame-quad(red) content-box;"/>
            </div>
        </body></rml>
        """;

    private sealed class Paths : IRmlSystemInterface
    {
        public string? JoinPath(string document, string path) => $"{document}/{path}";
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ElementDataFollowsNativePaintBoxesAcrossRenderManagersAndFailedRegeneration(bool withResources)
    {
        var renderer = new Recorder();
        var otherRenderer = new Recorder();
        var behavior = new StatefulQuad();
        var rendered = behavior.WithRenderCallback(draw =>
        {
            var state = Assert.IsType<PaintBoxState>(draw.ElementData);
            Assert.Equal(draw.Size, state.Size);
            Assert.Equal(0, state.Releases);
            Assert.Equal(MathF.Abs(state.Size.X - 18) < 0.00001f ? 0 : 1, draw.MeshCount);
            state.Frames++;
            draw.DrawRetainedGeometry();
        });
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        int factories = 0;
        IRmlCustomDecorator Create()
        {
            factories++;
            return rendered;
        }
        if (withResources) ui.RegisterDecoratorInstancerWithResources("frame-quad", Schema, _ => Create());
        else ui.RegisterDecoratorInstancer("frame-quad", Schema, _ => Create());

        using var sheet = ui.LoadStyleSheetFromMemory("""
            body {margin:0;}
            #frame {display:block;width:10px;height:8px;decorator:frame-quad(red) content-box;}
            """, "state.rcss");
        using var first = ui.CreateContext("first", 40, 30);
        using var second = ui.CreateContext("second", 40, 30, otherRenderer);
        const string markup = "<rml><body><div id='frame'/></body></rml>";
        using var firstDocument = first.LoadDocumentFromMemory(markup).SetStyleSheetContainer(sheet).Show();
        using var secondDocument = second.LoadDocumentFromMemory(markup).SetStyleSheetContainer(sheet).Show();
        secondDocument["frame"].SetStyle("width", "12px");
        first.Update().Render();
        second.Update().Render();
        first.Render();
        Assert.Equal(1, factories);
        Assert.Equal(2, behavior.Generated.Count);
        var firstState = behavior.Generated[0];
        var secondState = behavior.Generated[1];
        Assert.Equal(2, firstState.Frames);
        Assert.Equal(1, secondState.Frames);
        Assert.Equal(2, renderer.Draws.Count);
        Assert.Single(otherRenderer.Draws);

        firstDocument["frame"].SetStyle("width", "14px");
        first.Update().Render();
        var replacement = behavior.Generated[2];
        Assert.Equal(1, firstState.Releases);
        Assert.Equal(1, replacement.Frames);
        Assert.Equal(0, replacement.Releases);
        Assert.Equal(0, secondState.Releases);

        firstDocument["frame"].SetStyle("width", "16px");
        first.Update();
        Assert.Same(behavior.GenerationFailure, Assert.Throws<InvalidOperationException>(() => first.Render()));
        Assert.Equal(4, behavior.Generated.Count);
        var failed = behavior.Generated[3];
        Assert.Equal(0, failed.Frames);
        Assert.Equal(1, failed.Releases);
        Assert.Equal(1, replacement.Releases);
        Assert.Equal(0, secondState.Releases);

        firstDocument.Dispose();
        first.Dispose();
        ui.ReleaseRenderManagers();
        second.Render();
        var refreshed = Assert.Single(behavior.Generated.Skip(4));
        Assert.Equal(secondState.Size, refreshed.Size);
        Assert.Equal(1, refreshed.Frames);
        Assert.Equal(1, secondState.Releases);

        secondDocument["frame"].SetStyle("width", "18px");
        second.Update().Render();
        var dataOnly = behavior.Generated[5];
        Assert.Equal(1, dataOnly.Frames);
        Assert.Equal(1, refreshed.Releases);
        Assert.Equal(2, otherRenderer.Draws.Count);
        secondDocument.Dispose();
        second.Dispose();
        Assert.All(behavior.Generated, state => Assert.Equal(1, state.Releases));
    }

    private sealed class PaintBoxState(Vector2 size)
    {
        public Vector2 Size { get; } = size;
        public int Frames { get; set; }
        public int Releases { get; set; }
    }

    private sealed class StatefulQuad : IRmlCustomDecorator
    {
        public List<PaintBoxState> Generated { get; } = [];
        public InvalidOperationException GenerationFailure { get; } = new("The paint box could not be generated.");

        public void GenerateGeometry(RmlDecoratorGeometryContext context)
        {
            var state = new PaintBoxState(context.Size);
            context.SetElementData(state, Release);
            Generated.Add(state);
            if (MathF.Abs(state.Size.X - 16) < 0.00001f) throw GenerationFailure;
            if (MathF.Abs(state.Size.X - 18) < 0.00001f) return;
            context.AddMesh([new(Vector2.Zero, Red), new(new(context.Size.X, 0), Red), new(context.Size, Red)], [0, 1, 2]);
        }

        private static void Release(object value)
        {
            var state = Assert.IsType<PaintBoxState>(value);
            state.Releases++;
            if (MathF.Abs(state.Size.X - 16) < 0.00001f) throw new InvalidOperationException("Cleanup also failed.");
        }
    }

    private sealed class Quad(RmlColor color, string? textureSource = null) : IRmlCustomDecorator
    {
        public int Generates { get; private set; }
        public int Releases { get; private set; }

        public void GenerateGeometry(RmlDecoratorGeometryContext context)
        {
            Generates++;
            context.AddMesh([new(Vector2.Zero, color), new(new(context.Size.X, 0), color), new(context.Size, color),
                new(new(0, context.Size.Y), color)], [0, 1, 2, 0, 2, 3], textureSource);
        }

        public void OnRelease() => Releases++;
    }

    private sealed class Clock : IRmlSystemInterface
    {
        public double Time { get; set; }
        public double? GetElapsedTime() => Time;
    }

    private readonly record struct DrawCall(nuint Handle, RmlColor Color, Vector2 Translation, Matrix4x4 Transform,
        RmlClip? Scissor, nuint Texture);

    private sealed class ShaderRecorder : Recorder, IRmlCompiledShaderRenderer
    {
        public InvalidOperationException? Failure { get; set; }
        public List<(nuint Shader, nuint Geometry, Vector2 Translation, nuint Texture, RmlClip? Scissor)> ShaderDraws { get; } = [];
        public List<nuint> ReleasedShaders { get; } = [];

        public nuint CompileShader(string name, RmlShaderParameters parameters) => name == "custom" ? 71u : 0;
        public void ReleaseShader(nuint shader) => ReleasedShaders.Add(shader);

        public void RenderCompiledShader(nuint shader, nuint geometry, Vector2 translation, nuint texture, double elapsedTime)
        {
            ShaderDraws.Add((shader, geometry, translation, texture, Scissor));
            if (Failure is { } error) throw error;
        }
    }

    private sealed class LayerRecorder : Recorder, IRmlCompiledGeometryRenderer
    {
        private nuint _nextFilter = 60;
        public bool DeclaresLayers { get; init; } = true;
        public bool OverlapHandles { get; init; }
        public bool RefusePush { get; set; }
        public string? FailedStage { get; set; }
        public Func<RmlClip?, bool>? FailNextScissor { get; set; }
        public InvalidOperationException Failure { get; } = new("Decorator renderer failed.");
        public RmlRendererCapabilities Capabilities => DeclaresLayers ? RmlRendererCapabilities.Layers : RmlRendererCapabilities.None;
        public int Depth { get; private set; }
        public int Pops { get; private set; }
        public List<int> DrawDepths { get; } = [];
        public List<RmlClip?> PushScissors { get; } = [];
        public List<(nuint Source, nuint Destination, RmlBlendMode Blend, nuint[] Filters, RmlClip? Scissor)> Composites { get; } = [];

        public nuint CompileFilter(string name, RmlFilterParameters parameters) => name is "custom" or "opacity" ? ++_nextFilter : 0;
        public nuint PushLayer()
        {
            PushScissors.Add(Scissor);
            if (RefusePush) return 0;
            Depth++;
            return OverlapHandles ? 1 : (nuint)Depth;
        }

        public void PopLayer()
        {
            Pops++;
            Depth--;
        }

        public void CompositeLayers(nuint source, nuint destination, RmlBlendMode blendMode, ReadOnlySpan<nuint> filters)
        {
            if (FailedStage == "composite") throw Failure;
            Composites.Add((source, destination, blendMode, filters.ToArray(), Scissor));
        }

        public override void SetScissor(RmlClip? region)
        {
            if (FailNextScissor?.Invoke(region) == true)
            {
                FailNextScissor = null;
                throw Failure;
            }
            if (Depth > 0 && region is not null && FailedStage == "restore") throw Failure;
            base.SetScissor(region);
        }

        public override void RenderGeometry(nuint geometry, Vector2 translation, nuint texture)
        {
            if (FailedStage == "draw") throw Failure;
            DrawDepths.Add(Depth);
            base.RenderGeometry(geometry, translation, texture);
        }
    }

    private class Recorder : IRmlCompiledGeometryRenderer
    {
        private readonly Dictionary<nuint, RmlColor> _colors = [];
        public int Compiles { get; private set; }
        public int Releases { get; private set; }
        public Matrix4x4 Transform { get; private set; } = Matrix4x4.Identity;
        public RmlClip? Scissor { get; private set; }
        public List<DrawCall> Draws { get; } = [];
        public List<string> Loads { get; } = [];
        public List<nuint> ReleasedTextures { get; } = [];

        public RmlTexture LoadTexture(string source)
        {
            Loads.Add(source);
            return source == "?missing" ? default : new((nuint)(80 + Loads.Count), 4, 4);
        }

        public void ReleaseTexture(nuint texture) => ReleasedTextures.Add(texture);
        public virtual void SetScissor(RmlClip? region) => Scissor = region;
        public void SetTransform(Matrix4x4 transform) => Transform = transform;

        public nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
        {
            var handle = (nuint)(++Compiles);
            _colors.Add(handle, vertices[0].Color);
            return handle;
        }

        public virtual void RenderGeometry(nuint geometry, Vector2 translation, nuint texture) =>
            Draws.Add(new(geometry, _colors[geometry], translation, Transform, Scissor, texture));

        public void ReleaseGeometry(nuint geometry)
        {
            Assert.True(_colors.Remove(geometry));
            Releases++;
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
