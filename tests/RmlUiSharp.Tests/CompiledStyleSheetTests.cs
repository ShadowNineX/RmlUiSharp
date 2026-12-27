namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CompiledStyleSheetTests
{
    private const string Rules = """
        @keyframes fade {
            from { opacity: 0; }
            50% { opacity: 0.5; }
            to { opacity: 1; }
        }
        @decorator shine : horizontal-gradient {
            start-color: #ff0000;
            stop-color: #0000ff;
        }
        @spritesheet icons {
            src: /assets/icons.tga;
            pilot: 16px 32px 24px 12px;
            resolution: 2x;
        }
        #box { width: 10px; height: 12px; }
        """;

    [Fact]
    public void CompiledContainerExposesKeyframesDecoratorSpritesAndRuleProperties()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("compiled-style", 160, 120);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'/><div id='other'/></body></rml>").Show();
        context.Update();
        using var container = ui.LoadStyleSheetFromMemory(Rules, "ui/theme.rcss", 5);
        container.UpdateCompiledStyleSheet(context);
        var sheet = Assert.IsAssignableFrom<RmlStyleSheet>(container.GetCompiledStyleSheet());

        var fade = Assert.IsType<RmlKeyframes>(sheet.GetKeyframes("fade"));
        Assert.Contains(RmlPropertyId.Opacity, fade.PropertyIds);
        Assert.Equal(3, fade.Blocks.Count);
        Assert.Equal(new[] { 0f, .5f, 1f }, fade.Blocks.Select(block => block.NormalizedTime));
        Assert.All(fade.Blocks, block => Assert.Contains(block.Properties, property => property.Name == "opacity"));
        Assert.Null(sheet.GetKeyframes("missing"));

        var decorator = Assert.IsType<RmlNamedDecorator>(sheet.GetNamedDecorator("shine"));
        Assert.Equal("horizontal-gradient", decorator.Type);
        Assert.NotEmpty(decorator.Properties);
        Assert.Null(sheet.GetNamedDecorator("missing"));

        var sprite = Assert.IsType<RmlSprite>(sheet.GetSprite("pilot"));
        Assert.Equal("icons", sprite.SheetName);
        Assert.Equal("/assets/icons.tga", sprite.ImageSource);
        Assert.Equal("ui/theme.rcss", sprite.DefinitionSource);
        Assert.True(sprite.DefinitionLineNumber >= 5);
        Assert.Equal(.5f, sprite.DisplayScale);
        Assert.Equal(new RmlBounds(16, 32, 24, 12), sprite.Rectangle);
        Assert.Null(sheet.GetSprite("missing"));

        var properties = sheet.GetElementProperties(document["box"]);
        Assert.Contains(properties, property => property.Name == "width" && property.NumericValue.Number == 10);
        Assert.Contains(properties, property => property.Name == "height" && property.NumericValue.Number == 12);
        Assert.DoesNotContain(sheet.GetElementProperties(document["other"]), property => property.Name == "width");
        container.UpdateCompiledStyleSheet(context);
        Assert.NotNull(sheet.GetKeyframes("fade"));
        container.Dispose();
        Assert.Throws<ObjectDisposedException>(() => sheet.GetKeyframes("fade"));
        // Returned keyframe, decorator and sprite values are snapshots.
        Assert.Equal(3, fade.Blocks.Count);
        Assert.Equal("horizontal-gradient", decorator.Type);
        Assert.Equal("icons", sprite.SheetName);
    }

    [Fact]
    public void DocumentAndElementViewsTrackDocumentLifetime()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("document-style", 160, 120);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>@keyframes fade { from { opacity: 0; } to { opacity: 1; } }
            #box { width: 23px; }</style></head><body><div id="box"/></body></rml>
            """).Show();
        context.Update();
        var box = document["box"];
        var sheet = Assert.IsAssignableFrom<RmlStyleSheet>(document.GetStyleSheet());
        var elementSheet = Assert.IsAssignableFrom<RmlStyleSheet>(box.GetStyleSheet());
        Assert.NotNull(sheet.GetKeyframes("fade"));
        Assert.NotNull(elementSheet.GetKeyframes("fade"));
        Assert.Contains(elementSheet.GetElementProperties(box), property => property.Name == "width" && property.NumericValue.Number == 23);
        var detached = document.CreateElement("div");
        Assert.Null(detached.GetStyleSheet());
        detached.ReleaseDetached();
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => sheet.GetKeyframes("fade"));
        Assert.Throws<ObjectDisposedException>(() => elementSheet.GetKeyframes("fade"));
    }

    [Fact]
    public void CombinedAndMergedSheetsOwnTheirRulesAndHonorCascade()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("combined-style", 160, 120);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>").Show();
        context.Update();
        using var first = ui.LoadStyleSheetFromMemory("#box { width: 10px; height: 11px; }");
        using var second = ui.LoadStyleSheetFromMemory("#box { width: 20px; }");
        using var third = ui.LoadStyleSheetFromMemory("#box { width: 30px; height: 33px; }");
        first.UpdateCompiledStyleSheet(context);
        second.UpdateCompiledStyleSheet(context);
        third.UpdateCompiledStyleSheet(context);
        var a = Assert.IsAssignableFrom<RmlStyleSheet>(first.GetCompiledStyleSheet());
        var b = Assert.IsAssignableFrom<RmlStyleSheet>(second.GetCompiledStyleSheet());
        var c = Assert.IsAssignableFrom<RmlStyleSheet>(third.GetCompiledStyleSheet());
        using var combined = a.Combine(b);
        Assert.Same(combined, combined.BuildNodeIndex());
        Assert.Contains(combined.GetElementProperties(document["box"]), p => p.Name == "width" && p.NumericValue.Number == 20);
        Assert.Contains(combined.GetElementProperties(document["box"]), p => p.Name == "height" && p.NumericValue.Number == 11);
        Assert.Same(combined, combined.Merge(c));
        Assert.Same(combined, combined.BuildNodeIndex());
        Assert.Contains(combined.GetElementProperties(document["box"]), p => p.Name == "width" && p.NumericValue.Number == 30);
        Assert.Contains(combined.GetElementProperties(document["box"]), p => p.Name == "height" && p.NumericValue.Number == 33);
        first.Dispose(); second.Dispose(); third.Dispose();
        Assert.Contains(combined.GetElementProperties(document["box"]), p => p.Name == "width" && p.NumericValue.Number == 30);
        combined.Dispose();
        Assert.Throws<ObjectDisposedException>(() => combined.GetKeyframes("fade"));
        Assert.Throws<ObjectDisposedException>(() => combined.BuildNodeIndex());
    }

    [Fact]
    public void BorrowedContainerViewTracksRecompiledMediaRules()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("sheet-live-media", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>").Show();
        context.Update();
        using var container = ui.LoadStyleSheetFromMemory("""
            #box { width: 10px; }
            @media (min-width: 200px) { #box { width: 30px; } }
            """);
        container.UpdateCompiledStyleSheet(context);
        var view = Assert.IsAssignableFrom<RmlStyleSheet>(container.GetCompiledStyleSheet());
        var initial = Assert.Single(view.GetElementProperties(document["box"]), p => p.Name == "width");
        Assert.Equal(10, initial.NumericValue.Number);
        context.Resize(250, 100).Update();
        Assert.True(container.UpdateCompiledStyleSheet(context));
        Assert.Contains(view.GetElementProperties(document["box"]), p => p.Name == "width" && p.NumericValue.Number == 30);
        Assert.Equal(10, initial.NumericValue.Number);
        context.Resize(100, 100).Update();
        Assert.True(container.UpdateCompiledStyleSheet(context));
        Assert.Contains(view.GetElementProperties(document["box"]), p => p.Name == "width" && p.NumericValue.Number == 10);
    }

    [Fact]
    public void BorrowedDocumentAndElementViewsTrackSheetReplacement()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("sheet-live-replacement", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>@keyframes old { from { opacity:0; } to { opacity:1; } }
            #box { width:10px; }</style></head><body><div id="box"/></body></rml>
            """).Show();
        context.Update();
        var box = document["box"];
        var docView = Assert.IsAssignableFrom<RmlStyleSheet>(document.GetStyleSheet());
        var elementView = Assert.IsAssignableFrom<RmlStyleSheet>(box.GetStyleSheet());
        Assert.NotNull(docView.GetKeyframes("old"));
        Assert.NotNull(elementView.GetKeyframes("old"));
        using var replacement = ui.LoadStyleSheetFromMemory("""
            @keyframes new_name { from { opacity:1; } to { opacity:0; } }
            #box { width:35px; }
            """);
        document.SetStyleSheetContainer(replacement);
        context.Update();
        Assert.Null(docView.GetKeyframes("old"));
        Assert.Null(elementView.GetKeyframes("old"));
        Assert.NotNull(docView.GetKeyframes("new_name"));
        Assert.NotNull(elementView.GetKeyframes("new_name"));
        Assert.Contains(docView.GetElementProperties(box), p => p.Name == "width" && p.NumericValue.Number == 35);
        Assert.Contains(elementView.GetElementProperties(box), p => p.Name == "width" && p.NumericValue.Number == 35);
    }
}
