using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ManagerGeometryTests
{
    [Fact]
    public void SharedGeometryCompilesOnceAndResolvesTheFileForEachDocument()
    {
        var renderer = new Recorder();
        var paths = new Paths();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(paths).Build();
        using var origin = ui.CreateContext("geometry-origin", 120, 80);
        using var first = ui.CreateContext("geometry-first", 120, 80, renderer);
        using var second = ui.CreateContext("geometry-second", 120, 80, renderer);
        var manager = origin.GetRenderManager();
        var mesh = new RmlElementGeometry(Triangle, [0, 1, 2], "tile.tga");
        using var geometry = manager.MakeGeometry(mesh);
        Assert.Same(mesh, geometry.Mesh);
        Assert.Same(manager, geometry.Manager);
        Assert.Equal(0, renderer.Compiles);
        ui.RegisterElementInstancer("manager-mesh", _ => new Behavior(draw => draw.Draw(geometry)));
        using var firstDoc = first.LoadDocumentFromMemory(Markup, "first/view.rml").Show();
        using var secondDoc = second.LoadDocumentFromMemory(Markup, "second/view.rml").Show();
        Assert.Equal("first/view.rml", firstDoc.SourceUrl);
        Assert.Equal("second/view.rml", secondDoc.SourceUrl);
        origin.Dispose();
        ui.ReleaseRenderManagers();
        first.Update().Render();
        second.Update().Render();

        Assert.Equal(1, renderer.Compiles);
        Assert.Equal(Triangle, renderer.LastVertices);
        Assert.Equal([0, 1, 2], renderer.LastIndices);
        Assert.Equal([(nuint)51, (nuint)51], renderer.Meshes);
        Assert.Equal([("first/view.rml", "tile.tga"), ("second/view.rml", "tile.tga")], paths.Joins);
        Assert.Equal([(nuint)71, (nuint)72], renderer.Textures);
        geometry.Dispose();
        geometry.Dispose();
        Assert.Equal((nuint)51, Assert.Single(renderer.ReleasedGeometry));
        Assert.Throws<ObjectDisposedException>(() => second.Render());
        Assert.Equal(2, renderer.Meshes.Count);
    }

    [Fact]
    public void ThrowingPathLookupDoesNotLoadOrDrawBeforeRetry()
    {
        var renderer = new Recorder();
        var error = new InvalidOperationException("The geometry texture path failed.");
        var paths = new Paths();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(paths).Build();
        using var context = ui.CreateContext("geometry-path-retry", 120, 80);
        using var geometry = context.GetRenderManager().MakeGeometry(new(Triangle, [0, 1, 2], "tile.tga"));
        ui.RegisterElementInstancer("manager-mesh", _ => new Behavior(draw => draw.Draw(geometry)));
        using var document = context.LoadDocumentFromMemory(Markup, "view.rml").Show();
        context.Update();

        paths.NextError = error;
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Empty(renderer.Loads);
        Assert.Empty(renderer.Meshes);
        Assert.Equal(0, renderer.Compiles);
        context.Render();
        Assert.Equal("view.rml/tile.tga", Assert.Single(renderer.Loads));
        Assert.Equal((nuint)51, Assert.Single(renderer.Meshes));
        Assert.Equal(1, renderer.Compiles);
    }

    [Fact]
    public void DrawValidatesManagerBeforeUploadAndSupportsTextureAndShaderOverrides()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("geometry-paint", 120, 80);
        using var other = ui.CreateContext("geometry-foreign", 120, 80, new Recorder());
        var manager = context.GetRenderManager();
        var mesh = new RmlElementGeometry(Triangle, [0, 1, 2], "unused.tga");
        using var local = manager.MakeGeometry(mesh);
        using var foreign = other.GetRenderManager().MakeGeometry(mesh);
        using var shader = Assert.IsType<RmlCompiledShader>(manager.CompileShader("test"));
        int uploads = 0;
        using var texture = manager.MakeCallbackTexture(_ =>
        {
            uploads++;
            return new(88, 4, 4);
        });
        var geometry = foreign;
        bool useShader = false;
        ui.RegisterElementInstancer("manager-mesh", _ => new Behavior(draw =>
        {
            bool rendered = useShader ? draw.DrawWithShader(shader, geometry, texture) : draw.DrawWithTexture(texture, geometry);
            Assert.True(rendered);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        context.Update();
        Assert.Throws<RmlException>(() => context.Render());
        Assert.Equal(0, uploads);
        Assert.Equal(0, renderer.Compiles);
        geometry = local;
        context.Render();
        Assert.Equal((nuint)88, Assert.Single(renderer.Textures));
        useShader = true;
        context.Render();
        Assert.Equal(((nuint)99, (nuint)88), Assert.Single(renderer.ShaderDraws));
        Assert.Equal(1, uploads);
        Assert.Empty(renderer.Loads);

        context.Dispose();
        ui.ReleaseRenderManagers();
        Assert.Equal((nuint)51, Assert.Single(renderer.ReleasedGeometry));
        local.Dispose();
        Assert.Single(renderer.ReleasedGeometry);
    }

    [Fact]
    public void ReusesOneRetainedMeshAtRoundedOffsetsWithTextureAndShaderOverrides()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("geometry-offsets", 120, 80);
        using var other = ui.CreateContext("geometry-foreign-offsets", 120, 80, new Recorder());
        var manager = context.GetRenderManager();
        var mesh = new RmlElementGeometry(Triangle, [0, 1, 2], "tile.tga");
        using var geometry = manager.MakeGeometry(mesh);
        using var foreign = other.GetRenderManager().MakeGeometry(mesh);
        using var shader = Assert.IsType<RmlCompiledShader>(manager.CompileShader("test"));
        int uploads = 0;
        using var texture = manager.MakeCallbackTexture(_ =>
        {
            uploads++;
            return new(88, 4, 4);
        });
        var transform = Matrix4x4.CreateScale(2);
        ui.RegisterElementInstancer("manager-mesh", _ => new Behavior(draw =>
        {
            draw.SetTransform(transform);
            try
            {
                draw.DrawAt(geometry, new Vector2(float.NaN, 0), shader, texture);
                throw new InvalidOperationException("The nonfinite draw offset was accepted.");
            }
            catch (ArgumentOutOfRangeException error) { Assert.Equal("offset", error.ParamName); }
            try
            {
                draw.DrawAt(foreign, Vector2.One, shader, texture);
                throw new InvalidOperationException("The foreign geometry was accepted.");
            }
            catch (RmlException) { }
            Assert.Equal(0, uploads);
            Assert.Equal(0, renderer.Compiles);

            Assert.True(draw.DrawAt(geometry, new Vector2(4.4f, -2.4f)));
            Assert.True(draw.DrawAt(geometry, new Vector2(1.25f, -3.25f), texture: texture));
            Assert.True(draw.DrawAt(geometry, new Vector2(0.4f, 1.4f), shader));
            Assert.True(draw.DrawAt(geometry, new Vector2(-2.6f, 4.6f), shader, texture));
            draw.Draw(geometry);
            Assert.Equal(transform, draw.State.Transform);
        }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0">
            <manager-mesh style="position:absolute;left:6px;top:7px;width:20px;height:20px"/>
            </body></rml>
            """, "view.rml").Show();

        context.Update().Render();

        Assert.Equal(1, renderer.Compiles);
        Assert.Equal(1, uploads);
        Assert.Single(renderer.Loads);
        Assert.Equal(new nuint[] { 51, 51, 51 }, renderer.Meshes);
        Assert.Equal(new[] { new Vector2(10, 5), new Vector2(7, 4), new Vector2(6, 7) }, renderer.Translations);
        Assert.Equal(new nuint[] { 71, 88, 71 }, renderer.Textures);
        Assert.Equal(new[] { ((nuint)99, (nuint)71), ((nuint)99, (nuint)88) }, renderer.ShaderDraws);
        Assert.Equal(new[] { new Vector2(6, 8), new Vector2(3, 12) }, renderer.ShaderTranslations);
        geometry.Dispose();
        Assert.Equal((nuint)51, Assert.Single(renderer.ReleasedGeometry));
    }

    [Fact]
    public void ReplacingMeshPreservesSharedGeometryAndReleasesOnlyItsOldCompilation()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var origin = ui.CreateContext("replace-origin", 120, 80);
        using var sibling = ui.CreateContext("replace-sibling", 120, 80, renderer);
        var manager = origin.GetRenderManager();
        var initial = new RmlElementGeometry(Triangle, [0, 1, 2]);
        var updated = new RmlElementGeometry(ReplacementTriangle, [0, 2, 1]);
        using var geometry = manager.MakeGeometry(initial);
        using var unrelated = manager.MakeGeometry(initial);
        ui.RegisterElementInstancer("manager-mesh", _ => new Behavior(draw =>
        {
            Assert.Throws<InvalidOperationException>(() => geometry.ReplaceMesh(updated));
            draw.Draw(geometry);
            draw.Draw(unrelated);
        }));
        using var document = sibling.LoadDocumentFromMemory(Markup).Show();
        sibling.Update().Render();
        origin.Dispose();
        ui.ReleaseRenderManagers();

        geometry.ReplaceMesh(updated);

        Assert.Same(updated, geometry.Mesh);
        Assert.Equal(2, renderer.Compiles);
        Assert.Equal((nuint)51, Assert.Single(renderer.ReleasedGeometry));
        sibling.Render();
        Assert.Equal(3, renderer.Compiles);
        Assert.Equal(new nuint[] { 51, 52, 53, 52 }, renderer.Meshes);
        Assert.Equal(ReplacementTriangle, renderer.LastVertices);
        Assert.Equal([0, 2, 1], renderer.LastIndices);

        sibling.Dispose();
        ui.ReleaseRenderManagers();
        Assert.Throws<RmlException>(() => geometry.ReplaceMesh(initial));
        Assert.Same(updated, geometry.Mesh);
        Assert.Equal(new nuint[] { 51, 52, 53 }, renderer.ReleasedGeometry.Order());
    }

    [Fact]
    public void ReleaseCallbackFailureReportsTheErrorAfterPublishingTheReplacement()
    {
        var renderer = new Recorder();
        var paths = new Paths();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(paths).Build();
        using var context = ui.CreateContext("replace-release-error", 120, 80);
        var updated = new RmlElementGeometry(ReplacementTriangle, [0, 2, 1], "after.tga");
        using var geometry = context.GetRenderManager().MakeGeometry(new(Triangle, [0, 1, 2], "before.tga"));
        ui.RegisterElementInstancer("manager-mesh", _ => new Behavior(draw => draw.Draw(geometry)));
        using var document = context.LoadDocumentFromMemory(Markup, "view.rml").Show();
        context.Update().Render();

        var error = new InvalidOperationException("The renderer could not release the old geometry.");
        renderer.NextGeometryReleaseError = error;
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => geometry.ReplaceMesh(updated)));
        Assert.Same(updated, geometry.Mesh);
        Assert.Equal((nuint)51, Assert.Single(renderer.ReleasedGeometry));

        context.Render();
        Assert.Equal(new nuint[] { 51, 52 }, renderer.Meshes);
        Assert.Equal(ReplacementTriangle, renderer.LastVertices);
        Assert.Equal([0, 2, 1], renderer.LastIndices);
        Assert.Equal(new[] { "view.rml/before.tga", "view.rml/after.tga" }, renderer.Loads);
        Assert.Equal(new nuint[] { 71, 72 }, renderer.Textures);
        geometry.Dispose();
        Assert.Equal(new nuint[] { 51, 52 }, renderer.ReleasedGeometry);
    }

    [Fact]
    public void ReleasingGeometryReturnsItsCurrentMeshAndPreservesTheRelativeTexture()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(new Paths()).Build();
        using var context = ui.CreateContext("release-return-mesh", 120, 80);
        var manager = context.GetRenderManager();
        using var geometry = manager.MakeGeometry(new(Triangle, [0, 1, 2]));
        var updated = new RmlElementGeometry(ReplacementTriangle, [0, 2, 1], "after.tga");
        geometry.ReplaceMesh(updated);

        var active = geometry;
        bool tryReentry = true;
        ui.RegisterElementInstancer("manager-mesh", _ => new Behavior(draw =>
        {
            if (tryReentry) Assert.Throws<InvalidOperationException>(() => active.ReleaseMesh());
            draw.Draw(active);
        }));
        using var document = context.LoadDocumentFromMemory(Markup, "view.rml").Show();
        context.Update().Render();
        Assert.Empty(renderer.ReleasedGeometry);
        tryReentry = false;

        var mesh = geometry.ReleaseMesh();
        Assert.Same(updated, mesh);
        Assert.Equal((nuint)51, Assert.Single(renderer.ReleasedGeometry));
        Assert.Throws<ObjectDisposedException>(() => geometry.Mesh);
        Assert.Throws<ObjectDisposedException>(() => geometry.ReleaseMesh());
        Assert.Throws<ObjectDisposedException>(() => context.Render());
        geometry.Dispose();
        Assert.Single(renderer.ReleasedGeometry);

        using var reused = manager.MakeGeometry(mesh);
        active = reused;
        context.Render();
        Assert.Equal(new nuint[] { 51, 52 }, renderer.Meshes);
        Assert.Equal(ReplacementTriangle, renderer.LastVertices);
        Assert.Equal([0, 2, 1], renderer.LastIndices);
        Assert.Equal("view.rml/after.tga", Assert.Single(renderer.Loads));
        Assert.Equal(new nuint[] { 71, 71 }, renderer.Textures);
        reused.Dispose();
        Assert.Same(mesh, reused.Mesh);
        Assert.Throws<ObjectDisposedException>(() => reused.ReleaseMesh());
        Assert.Equal(new nuint[] { 51, 52 }, renderer.ReleasedGeometry);
    }

    [Fact]
    public void FailedRendererReleaseConsumesGeometryAndLeavesItsMeshRecoverable()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("release-return-failure", 120, 80);
        var mesh = new RmlElementGeometry(Triangle, [0, 1, 2]);
        using var geometry = context.GetRenderManager().MakeGeometry(mesh);
        ui.RegisterElementInstancer("manager-mesh", _ => new Behavior(draw => draw.Draw(geometry)));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();

        var error = new InvalidOperationException("The renderer could not release the compiled geometry.");
        renderer.NextGeometryReleaseError = error;
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => geometry.ReleaseMesh()));
        Assert.Same(mesh, geometry.Mesh);
        Assert.Throws<ObjectDisposedException>(() => geometry.ReleaseMesh());
        Assert.Throws<ObjectDisposedException>(() => context.Render());
        geometry.Dispose();
        Assert.Equal((nuint)51, Assert.Single(renderer.ReleasedGeometry));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReturnsTheMeshAfterTheManagerOrSessionHasReleasedGeometry(bool closeSession)
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("release-return-after-retirement", 120, 80);
        var mesh = new RmlElementGeometry(Triangle, [0, 1, 2]);
        using var geometry = context.GetRenderManager().MakeGeometry(mesh);
        ui.RegisterElementInstancer("manager-mesh", _ => new Behavior(draw => draw.Draw(geometry)));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();

        if (closeSession) ui.Dispose();
        else
        {
            context.Dispose();
            ui.ReleaseRenderManagers();
        }

        Assert.Equal((nuint)51, Assert.Single(renderer.ReleasedGeometry));
        Assert.Same(mesh, geometry.ReleaseMesh());
        Assert.Single(renderer.ReleasedGeometry);
    }

    [Fact]
    public void BorrowedFileTextureUsesItsDeclaringSourceAndReloadsOnTheSameManager()
    {
        var renderer = new Recorder();
        var otherRenderer = new Recorder();
        var paths = new Paths();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(paths).Build();
        using var owner = ui.CreateContext("file-owner", 120, 80);
        using var drawing = ui.CreateContext("file-drawing", 120, 80, renderer);
        using var other = ui.CreateContext("file-foreign", 120, 80, otherRenderer);
        var manager = owner.GetRenderManager();
        var first = manager.GetTexture(new("atlas.tga", "theme/definition.rcss"));
        var defaultSource = manager.GetTexture(new("fallback.tga"));
        var foreign = other.GetRenderManager().GetTexture(new("atlas.tga", "foreign.rcss"));
        using var geometry = manager.MakeGeometry(new(Triangle, [0, 1, 2], "unused.tga"));
        using var shader = Assert.IsType<RmlCompiledShader>(manager.CompileShader("test"));
        var view = foreign;
        bool useShader = false;
        ui.RegisterElementInstancer("manager-mesh", _ => new Behavior(draw =>
            Assert.True(draw.DrawWithFileTexture(view, geometry, new(2.4f, 1.4f), useShader ? shader : null))));
        using var document = drawing.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><manager-mesh style="display:block;width:20px;height:20px"/></body></rml>
            """, "drawing/page.rml").Show();
        Assert.Equal(new[] { ("theme/definition.rcss", "atlas.tga"), ("", "fallback.tga"), ("foreign.rcss", "atlas.tga") }, paths.Joins);
        paths.Joins.Clear();

        drawing.Update();
        Assert.Throws<RmlException>(() => drawing.Render());
        Assert.Empty(renderer.Loads);
        Assert.Empty(otherRenderer.Loads);
        Assert.Empty(paths.Joins);

        view = first;
        drawing.Render();
        Assert.Equal("theme/definition.rcss/atlas.tga", Assert.Single(renderer.Loads));
        Assert.Equal(new Vector2(2, 1), Assert.Single(renderer.Translations));
        Assert.Equal((nuint)71, Assert.Single(renderer.Textures));

        view = defaultSource;
        useShader = true;
        drawing.Render();
        Assert.Equal("/fallback.tga", renderer.Loads[1]);
        Assert.Equal(((nuint)99, (nuint)72), Assert.Single(renderer.ShaderDraws));
        Assert.Equal(new Vector2(2, 1), Assert.Single(renderer.ShaderTranslations));

        view = first;
        useShader = false;
        Assert.True(ui.ReleaseTexture("theme/definition.rcss/atlas.tga", renderer));
        drawing.Render();
        Assert.Equal("theme/definition.rcss/atlas.tga", renderer.Loads[2]);
        Assert.Equal((nuint)73, renderer.Textures[^1]);

        owner.Dispose();
        ui.ReleaseRenderManagers();
        Assert.Throws<ObjectDisposedException>(() => drawing.Render());
        view = first.Source.GetTexture(drawing.GetRenderManager());
        drawing.Render();
        Assert.Equal(new nuint[] { 71, 73, 73 }, renderer.Textures);
        Assert.Equal(3, renderer.Loads.Count);
        Assert.Equal(1, renderer.Compiles);
        Assert.Empty(paths.Joins);
    }

    private const string Markup = """
        <rml><head/><body><manager-mesh style="display:block;width:20px;height:20px"/></body></rml>
        """;
    private static readonly RmlVertex[] Triangle =
        [new(new(0, 0), new(255, 0, 0)), new(new(16, 0), new(255, 0, 0)), new(new(0, 16), new(255, 0, 0))];

    private static readonly RmlVertex[] ReplacementTriangle =
        [new(new(0, 0), new(0, 255, 0)), new(new(8, 0), new(0, 255, 0)), new(new(0, 8), new(0, 255, 0))];

    private delegate void DrawCallback(RmlElementRenderContext context);
    private sealed class Behavior(DrawCallback draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private sealed class Paths : IRmlSystemInterface
    {
        public List<(string Document, string Source)> Joins { get; } = [];
        public Exception? NextError { get; set; }
        public string? JoinPath(string document, string path)
        {
            Joins.Add((document, path));
            if (NextError is { } error)
            {
                NextError = null;
                throw error;
            }
            return $"{document}/{path}";
        }
    }

    private sealed class Recorder : IRmlCompiledGeometryRenderer, IRmlShaderParameterRenderer
    {
        public int Compiles { get; private set; }
        public Exception? NextGeometryReleaseError { get; set; }
        public RmlVertex[] LastVertices { get; private set; } = [];
        public int[] LastIndices { get; private set; } = [];
        public List<string> Loads { get; } = [];
        public List<nuint> Meshes { get; } = [];
        public List<nuint> Textures { get; } = [];
        public List<Vector2> Translations { get; } = [];
        public List<Vector2> ShaderTranslations { get; } = [];
        public List<nuint> ReleasedGeometry { get; } = [];
        public List<(nuint Shader, nuint Texture)> ShaderDraws { get; } = [];

        public RmlTexture LoadTexture(string source)
        {
            Loads.Add(source);
            return new((nuint)(70 + Loads.Count), 4, 4);
        }
        public nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
        {
            LastVertices = vertices.ToArray();
            LastIndices = indices.ToArray();
            return (nuint)(50 + ++Compiles);
        }
        public void RenderGeometry(nuint geometry, Vector2 translation, nuint texture)
        {
            Meshes.Add(geometry);
            Textures.Add(texture);
            Translations.Add(translation);
        }
        public void ReleaseGeometry(nuint geometry)
        {
            ReleasedGeometry.Add(geometry);
            if (NextGeometryReleaseError is { } error)
            {
                NextGeometryReleaseError = null;
                throw error;
            }
        }
        public nuint CompileShaderWithParameters(string name, RmlShaderParameters projected, IReadOnlyDictionary<string, object?> parameters) => 99;
        public void RenderShader(nuint shader, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation,
            nuint texture, double elapsedTime)
        {
            ShaderDraws.Add((shader, texture));
            ShaderTranslations.Add(translation);
        }
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
