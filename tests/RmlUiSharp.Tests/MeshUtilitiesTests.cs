using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class MeshUtilitiesTests
{
    private static readonly RmlColor Tint = new(64, 32, 16, 128);

    [Fact]
    public void QuadOverloadsCopyNativePositionsIndicesAndUvs()
    {
        var plain = RmlMeshUtilities.GenerateQuad(new(2, 3), new(7, 11), Tint);
        var textured = RmlMeshUtilities.GenerateQuad(new(-1, -2), new(2, 4), Tint, new(0.25f, 0.125f), new(0.75f, 0.5f));

        Assert.False(plain.IsEmpty);
        Assert.Equal([0, 3, 1, 1, 3, 2], plain.Indices.ToArray());
        Assert.Equal(plain.Indices.ToArray(), textured.Indices.ToArray());
        Assert.Equal([
            new(new(2, 3), Tint, new(0, 0)), new(new(9, 3), Tint, new(1, 0)),
            new(new(9, 14), Tint, new(1, 1)), new(new(2, 14), Tint, new(0, 1))
        ], plain.Vertices.ToArray());
        Assert.Equal([
            new(new(-1, -2), Tint, new(0.25f, 0.125f)), new(new(1, -2), Tint, new(0.75f, 0.125f)),
            new(new(1, 2), Tint, new(0.75f, 0.5f)), new(new(-1, 2), Tint, new(0.25f, 0.5f))
        ], textured.Vertices.ToArray());
    }

    [Fact]
    public void ContentComparisonUsesOrderedMeshDataAndPreservesReferenceEquality()
    {
        var first = RmlMeshUtilities.GenerateQuad(Vector2.Zero, Vector2.One, Tint);
        var second = RmlMeshUtilities.GenerateQuad(Vector2.Zero, Vector2.One, Tint);
        var shifted = RmlMeshUtilities.GenerateQuad(Vector2.One, Vector2.One, Tint);
        var recolored = RmlMeshUtilities.GenerateQuad(Vector2.Zero, Vector2.One, new(0, 0, 0, 128));
        var remapped = RmlMeshUtilities.GenerateQuad(Vector2.Zero, Vector2.One, Tint, Vector2.Zero, new(2, 1));

        Assert.True(first.ContentEquals(second));
        Assert.False(first.Equals(second));
        Assert.False(first.ContentEquals(null));
        Assert.False(first.ContentEquals(shifted));
        Assert.False(first.ContentEquals(recolored));
        Assert.False(first.ContentEquals(remapped));
        Assert.False(RmlMesh.Combine(first, shifted).ContentEquals(RmlMesh.Combine(shifted, first)));
        Assert.True(RmlMesh.Combine().ContentEquals(RmlMesh.Combine()));
        Assert.False(first.ContentEquals(RmlMesh.Combine()));
    }

    [Fact]
    public void LineSnapsBothEndpointsUsingRmlRounding()
    {
        var mesh = RmlMeshUtilities.GenerateLine(new(-1.5f, 0.4f), new(3.1f, 1.2f), Tint);
        Assert.Equal(new Vector2(-1, 0), mesh.Vertices[0].Position);
        Assert.Equal(new Vector2(2, 2), mesh.Vertices[2].Position);
        Assert.Equal([0, 3, 1, 1, 3, 2], mesh.Indices.ToArray());
    }

    [Fact]
    public void RoundedFillUsesOffsetInsetAndDefaultUvs()
    {
        var box = new RmlRenderBox(new(80, 60), new(7, -5), new(3, 4, 5, 6), new(12, 16, 18, 14));
        var mesh = RmlMeshUtilities.GenerateBackground(box, Tint);
        Assert.True(mesh.Vertices.Length > 4);
        Assert.Equal(3 * (mesh.Vertices.Length - 2), mesh.Indices.Length);
        Assert.All(mesh.Vertices.ToArray(), vertex =>
        {
            Assert.Equal(Tint, vertex.Color);
            Assert.Equal(Vector2.Zero, vertex.TexCoord);
            Assert.InRange(vertex.Position.X, 12.999f, 93.001f);
            Assert.InRange(vertex.Position.Y, -2.001f, 58.001f);
        });
        Assert.DoesNotContain(new RmlVertex(new(13, -2), Tint), mesh.Vertices.ToArray());
        AssertValidIndices(mesh);
    }

    [Fact]
    public void BorderColorsFollowClockwiseEdgeOrderAndCanOmitFill()
    {
        var box = new RmlRenderBox(new(80, 60), new(7, -5), new(3, 4, 5, 6), new(12, 16, 18, 14));
        var red = new RmlColor(200, 0, 0, 200);
        var green = new RmlColor(0, 200, 0, 200);
        var blue = new RmlColor(0, 0, 200, 200);
        var gray = new RmlColor(55, 55, 55);
        var border = RmlMeshUtilities.GenerateBackgroundBorder(box, default, red, green, blue, gray);
        Assert.Contains(border.Vertices.ToArray(), v => v.Color == red && Math.Abs(v.Position.Y + 5) < 0.001f);
        Assert.Contains(border.Vertices.ToArray(), v => v.Color == green && Math.Abs(v.Position.X - 97) < 0.001f);
        Assert.Contains(border.Vertices.ToArray(), v => v.Color == blue && Math.Abs(v.Position.Y - 63) < 0.001f);
        Assert.Contains(border.Vertices.ToArray(), v => v.Color == gray && Math.Abs(v.Position.X - 7) < 0.001f);
        Assert.All(border.Vertices.ToArray(), v => Assert.Equal(Vector2.Zero, v.TexCoord));
        AssertValidIndices(border);

        var combined = RmlMeshUtilities.GenerateBackgroundBorder(box, Tint, red, green, blue, gray);
        Assert.Equal(border.Indices.Length + RmlMeshUtilities.GenerateBackground(box, Tint).Indices.Length, combined.Indices.Length);
        Assert.Contains(combined.Vertices.ToArray(), v => v.Color == Tint);
        AssertValidIndices(combined);
    }

    [Fact]
    public void CopiedRenderBoxEditsFeedNativeMeshWithoutChangingTheSource()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("render-box-copy", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="box" style="display:block;width:20px;height:15px;border-width:1px 2px 3px 4px;"/></body></rml>
            """).Show();
        context.Update();
        var element = document["box"];
        var original = element.GetRenderBox();
        var edited = original with
        {
            FillSize = new(80, 60),
            BorderOffset = new(7, -5),
            BorderWidths = new(3, 4, 5, 6),
            BorderRadius = new(0, 16, 18, 14)
        };

        var top = new RmlColor(255, 0, 0);
        var right = new RmlColor(0, 255, 0);
        var bottom = new RmlColor(0, 0, 255);
        var left = new RmlColor(255, 255, 0);
        var mesh = RmlMeshUtilities.GenerateBackgroundBorder(edited, Tint, top, right, bottom, left);
        var vertices = mesh.Vertices.ToArray();
        var fill = vertices.Where(vertex => vertex.Color == Tint).ToArray();
        Assert.Equal(new RmlBounds(13, -2, 80, 60), edited.FillBounds);
        Assert.Contains(fill, vertex => vertex.Position == new Vector2(13, -2));
        Assert.DoesNotContain(fill, vertex => vertex.Position == new Vector2(93, -2));
        Assert.Equal(93f, fill.Max(vertex => vertex.Position.X), 3);
        Assert.Equal(58f, fill.Max(vertex => vertex.Position.Y), 3);
        Assert.Contains(vertices, vertex => vertex.Color == top && Math.Abs(vertex.Position.Y + 5) < 0.001f);
        Assert.Contains(vertices, vertex => vertex.Color == right && Math.Abs(vertex.Position.X - 97) < 0.001f);
        Assert.Contains(vertices, vertex => vertex.Color == bottom && Math.Abs(vertex.Position.Y - 63) < 0.001f);
        Assert.Contains(vertices, vertex => vertex.Color == left && Math.Abs(vertex.Position.X - 7) < 0.001f);
        AssertValidIndices(mesh);

        Assert.Equal(new RmlRenderBox(new(20, 15), Vector2.Zero, new(1, 2, 3, 4), default), original);
        Assert.Equal(original, element.GetRenderBox());
    }

    [Fact]
    public void TransparentOrZeroAreaFillReturnsAnEmptyMeshAndDegenerateBordersStayValid()
    {
        var box = new RmlRenderBox(new(80, 60), Vector2.Zero, new(3, 4, 5, 6), new(12, 16, 18, 14));
        var empty = RmlMeshUtilities.GenerateBackground(box, default);
        Assert.True(empty.IsEmpty);
        Assert.True(empty.Vertices.IsEmpty);
        Assert.True(empty.Indices.IsEmpty);
        Assert.Throws<InvalidOperationException>(() => empty.ToElementGeometry());

        box = box with { FillSize = new(60, 0), BorderRadius = new(0, 10, 5, 0) };
        Assert.True(RmlMeshUtilities.GenerateBackground(box, Tint).IsEmpty);
        var border = RmlMeshUtilities.GenerateBackgroundBorder(box, default, Tint, Tint, Tint, Tint);
        Assert.False(border.IsEmpty);
        AssertValidIndices(border);
        Assert.All(border.Vertices.ToArray(), vertex => Assert.Equal(Tint, vertex.Color));
    }

    [Fact]
    public void InvalidCoordinatesAndRadiiAreRejectedWithoutPoisoningTheNextCall()
    {
        Assert.Throws<RmlException>(() => RmlMeshUtilities.GenerateLine(new(float.NaN, 0), Vector2.One, Tint));
        Assert.Throws<RmlException>(() => RmlMeshUtilities.GenerateQuad(new(float.MaxValue, 0), new(float.MaxValue, 2), Tint));
        Assert.Throws<RmlException>(() => RmlMeshUtilities.GenerateBackground(new(Vector2.One, Vector2.Zero, default, new(-1, 0, 0, 0)), Tint));
        Assert.Throws<RmlException>(() => RmlMeshUtilities.GenerateBackground(new(Vector2.One, Vector2.Zero, default, new(float.MaxValue, 0, 0, 0)), Tint));
        Assert.Equal(4, RmlMeshUtilities.GenerateQuad(Vector2.Zero, Vector2.One, Tint).Vertices.Length);
    }

    [Fact]
    public void CombineRebasesGeneratedTrianglesAndDrawsTheOwnedResult()
    {
        var quad = RmlMeshUtilities.GenerateQuad(new(2, 3), new(7, 11), Tint, new(0.25f, 0.125f), new(0.75f, 0.5f));
        var box = new RmlRenderBox(new(80, 60), new(7, -5), new(3, 4, 5, 6), new(12, 16, 18, 14));
        var rounded = RmlMeshUtilities.GenerateBackground(box, new(128, 0, 0, 128));
        var empty = RmlMeshUtilities.GenerateBackground(box, default);
        var line = RmlMeshUtilities.GenerateLine(new(4, 5), new(2, 3), new(0, 64, 0, 64));
        var quadIndices = quad.Indices.ToArray();
        var roundedIndices = rounded.Indices.ToArray();
        var lineIndices = line.Indices.ToArray();

        var mesh = RmlMesh.Combine(quad, empty, rounded, line);

        Assert.Equal([.. quad.Vertices, .. rounded.Vertices, .. line.Vertices], mesh.Vertices.ToArray());
        Assert.Equal([
            .. quadIndices,
            .. roundedIndices.Select(index => index + quad.Vertices.Length),
            .. lineIndices.Select(index => index + quad.Vertices.Length + rounded.Vertices.Length)
        ], mesh.Indices.ToArray());
        Assert.Equal(quadIndices, quad.Indices.ToArray());
        Assert.Equal(roundedIndices, rounded.Indices.ToArray());
        Assert.Equal(lineIndices, line.Indices.ToArray());
        AssertValidIndices(mesh);

        var renderer = new MeshRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterElementInstancer("native-mesh", _ => new MeshElement(mesh));
        using var context = ui.CreateContext("combined-native-mesh", 100, 100);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><native-mesh style='display:block;width:40px;height:20px;'/></body></rml>").Show();
        context.Update().Render();

        Assert.Equal(mesh.Vertices.ToArray(), Assert.Single(renderer.Draws));
        Assert.Equal(mesh.Indices.ToArray(), Assert.Single(renderer.IndexDraws));
    }

    [Fact]
    public void CombineAcceptsEmptyInputsAndRejectsNullParts()
    {
        var empty = RmlMesh.Combine();
        Assert.True(empty.IsEmpty);
        Assert.Empty(empty.Vertices.ToArray());
        Assert.Empty(empty.Indices.ToArray());
        Assert.True(RmlMesh.Combine(empty, empty).IsEmpty);
        Assert.Throws<ArgumentNullException>(() => RmlMesh.Combine(empty, null!));
    }

    [Fact]
    public void CombineRejectsAggregatesThatExceedTheArrayLimit()
    {
        var quad = RmlMeshUtilities.GenerateQuad(Vector2.Zero, Vector2.One, Tint);
        var smallParts = new RmlMesh[8192];
        Array.Fill(smallParts, quad);
        var part = RmlMesh.Combine(smallParts);
        var largeParts = new RmlMesh[Array.MaxLength / part.Indices.Length + 1];
        Array.Fill(largeParts, part);

        Assert.Throws<ArgumentException>(() => RmlMesh.Combine(largeParts));
    }

    [Fact]
    public void CustomElementCanGenerateAndDrawMeshInsideRenderCallback()
    {
        var renderer = new MeshRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        var element = new MeshElement();
        ui.RegisterElementInstancer("native-mesh", _ => element);
        using var context = ui.CreateContext("native-mesh", 100, 100);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><native-mesh style='display:block;width:40px;height:20px;'/></body></rml>").Show();
        context.Update();
        context.Render();
        context.Render();

        Assert.Equal(2, renderer.Draws.Count);
        Assert.Equal(element.Source!.Vertices.ToArray(), renderer.Draws[0]);
        Assert.Equal(renderer.Draws[0], renderer.Draws[1]);
        Assert.Equal(new Vector2(40, 20), renderer.Draws[0][2].Position);
    }

    private static void AssertValidIndices(RmlMesh mesh)
    {
        Assert.Equal(0, mesh.Indices.Length % 3);
        var last = mesh.Vertices.Length - 1;
        Assert.All(mesh.Indices.ToArray(), index => Assert.InRange(index, 0, last));
    }

    private sealed class MeshRenderer : IRmlRenderer
    {
        public List<RmlVertex[]> Draws { get; } = [];
        public List<int[]> IndexDraws { get; } = [];

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            Draws.Add(vertices.ToArray());
            IndexDraws.Add(indices.ToArray());
        }
    }

    private sealed class MeshElement(RmlMesh? source = null) : IRmlCustomElement
    {
        private RmlElementGeometry? _geometry;
        public RmlMesh? Source { get; private set; } = source;

        public void OnRender(RmlElementRenderContext context)
        {
            Source ??= RmlMeshUtilities.GenerateQuad(Vector2.Zero, context.Size, Tint);
            _geometry ??= Source.ToElementGeometry();
            context.Draw(_geometry);
        }
    }
}
