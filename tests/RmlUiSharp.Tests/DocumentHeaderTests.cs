using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DocumentHeaderTests
{
    private const string Markup = """
        <rml><head><title>Before</title><style>#panel { width: 10px; height: 11px; }</style></head>
        <body><div id="panel"/></body></rml>
        """;

    [Fact]
    public void ProcessHeaderResolvesOrderedResourcesAndUpdatesDocumentLifecycle()
    {
        var opened = new List<string>();
        using var ui = RmlUi.CreateBuilder().WithFileInterface(path =>
        {
            opened.Add(path);
            var content = path switch
            {
                "ui/templates/first.rml" => "<template name=\"first\"><head><style>#panel { width: 20px; }</style></head><body></body></template>",
                "ui/templates/second.rml" => "<template name=\"second\"><head><style>#panel { width: 30px; }</style></head><body></body></template>",
                "ui/styles/first.rcss" => "#panel { width: 40px; }",
                "ui/styles/second.rcss" => "#panel { width: 50px; }",
                _ => null
            };
            return content is null ? null : new MemoryStream(Encoding.UTF8.GetBytes(content));
        }).Build();
        using var context = ui.CreateContext("header-resources", 200, 200);
        using var document = context.LoadDocumentFromMemory(Markup, "old/menu.rml").Show();
        context.Update();
        Assert.True(document.IsVisible);

        var templates = new[] { "templates/first.rml", "templates/second.rml" };
        var header = new RmlDocumentHeader("ui/menu.rml", "置換", templates,
            [
                RmlDocumentResource.External("styles/first.rcss"),
                RmlDocumentResource.Inline("#panel { width: 45px; }"),
                RmlDocumentResource.External("styles/second.rcss"),
                RmlDocumentResource.Inline("#panel { width: 55px; }\n#panel { min-width: 1px; }", "inline/new.rcss", 70)
            ],
            [RmlDocumentResource.External("ignored.lua")]);
        templates[0] = "changed-after-snapshot.rml";
        Assert.Same(document, document.ProcessHeader(header));
        Assert.Equal("置換", document.Title);
        Assert.Equal("ui/menu.rml", document.SourceUrl);
        Assert.False(document.IsVisible);
        Assert.Equal(
            ["ui/templates/first.rml", "ui/templates/second.rml", "ui/styles/first.rcss", "ui/styles/second.rcss"],
            opened);

        document.Show();
        context.Update();
        var panel = document["panel"];
        Assert.True(document.IsVisible);
        var width = Assert.IsType<RmlStyleProperty>(panel.GetStyleProperty("width"));
        Assert.Equal(new RmlNumericValue(55, RmlUnit.Px), width.NumericValue);
        Assert.Equal("inline/new.rcss", width.Source!.Path);
        Assert.Equal(70, width.Source.LineNumber);
        Assert.Equal(71, panel.GetStyleProperty("min-width")!.Source!.LineNumber);
        Assert.NotEqual(new RmlNumericValue(11, RmlUnit.Px), panel.GetStyleProperty("height")?.NumericValue);

        document.ProcessHeader(new("ui/empty.rml"));
        Assert.Empty(document.Title);
        Assert.Equal("ui/empty.rml", document.SourceUrl);
        Assert.False(document.IsVisible);
        document.Show();
        context.Update();
        Assert.Equal(new RmlNumericValue(55, RmlUnit.Px), panel.GetStyleProperty("width")?.NumericValue);
    }

    [Fact]
    public void InvalidResourcesLeaveTheDocumentUsableAndCallbackFailuresKeepTheirException()
    {
        var failure = new IOException("Header style source failed");
        using var ui = RmlUi.CreateBuilder().WithFileInterface(path =>
            path == "ui/broken.rcss" ? throw failure : null).Build();
        using var context = ui.CreateContext("header-validation", 200, 200);
        using var document = context.LoadDocumentFromMemory(Markup, "old/menu.rml").Show();
        context.Update();
        Assert.Throws<ArgumentNullException>(() => document.ProcessHeader(null!));
        Assert.Throws<ArgumentException>(() => RmlDocumentResource.External("bad\0path"));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlDocumentResource.Inline("#panel {}", sourceLine: 0));
        Assert.Throws<RmlException>(() => document.ProcessHeader(new("ui/menu.rml", "Invalid",
            styleSheets: [RmlDocumentResource.External("style.rcss?flag&&other")])));
        Assert.Throws<RmlException>(() => document.ProcessHeader(new("ui/menu.rml", "Invalid",
            styleSheets: [RmlDocumentResource.Inline("#panel {}\n", sourceLine: int.MaxValue)])));
        Assert.Equal("Before", document.Title);
        Assert.Equal("old/menu.rml", document.SourceUrl);
        Assert.True(document.IsVisible);

        var error = Assert.Throws<IOException>(() => document.ProcessHeader(new("ui/menu.rml", "Partial",
            styleSheets: [RmlDocumentResource.External("broken.rcss")])));
        Assert.Same(failure, error);
        Assert.False(document.IsVisible);
        document.Show();
        context.Update();
        Assert.Equal(new RmlNumericValue(10, RmlUnit.Px), document["panel"].GetStyleProperty("width")?.NumericValue);
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => document.ProcessHeader(new("ui/menu.rml")));
    }

    [Fact]
    public void CyclicTemplatesAreSkippedAlongTheirBranchAndOtherReferencesStillMerge()
    {
        var log = new TemplateLog();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(log).WithFileInterface(path =>
        {
            var template = path switch
            {
                "ui/a.rml" => Template("a", "b.rml", 20),
                "ui/b.rml" => Template("b", "a.rml", 30),
                "ui/c.rml" => Template("c", "b.rml", 40),
                _ => null
            };
            return template is null ? null : new MemoryStream(Encoding.UTF8.GetBytes(template));
        }).Build();
        using var context = ui.CreateContext("header-cycle", 200, 200);
        using var document = context.LoadDocumentFromMemory(Markup);
        document.ProcessHeader(new("ui/menu.rml", "With templates",
            templateResources: ["a.rml", "c.rml"],
            styleSheets: [RmlDocumentResource.Inline("#panel { height: 60px; }")])).Show();
        context.Update();

        var panel = document["panel"];
        Assert.Equal("With templates", document.Title);
        Assert.Equal(new RmlNumericValue(20, RmlUnit.Px), panel.GetStyleProperty("width")?.NumericValue);
        Assert.Equal(new RmlNumericValue(60, RmlUnit.Px), panel.GetStyleProperty("height")?.NumericValue);
        Assert.Equal(
            ["Skipping cyclic template reference ui/a.rml", "Skipping cyclic template reference ui/b.rml"],
            log.Cycles);
    }

    [Fact]
    public void DotSegmentTemplateCycleIsSkippedBeforeOpeningTheAlias()
    {
        var opened = new List<string>();
        var log = new TemplateLog();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(log).WithFileInterface(path =>
        {
            opened.Add(path);
            Assert.True(opened.Count <= 8, "Template resolution must stop on the repeated branch.");
            return new MemoryStream(Encoding.UTF8.GetBytes(Template("a", "./a.rml", 20)));
        }).Build();
        using var context = ui.CreateContext("header-cycle-alias", 200, 200);
        using var document = context.LoadDocumentFromMemory(Markup);
        document.ProcessHeader(new("ui/menu.rml", templateResources: ["a.rml"])).Show();
        context.Update();

        Assert.Equal(["ui/a.rml"], opened);
        Assert.Equal(["Skipping cyclic template reference ui/./a.rml"], log.Cycles);
        Assert.Equal(new RmlNumericValue(20, RmlUnit.Px), document["panel"].GetStyleProperty("width")?.NumericValue);
    }

    [Fact]
    public void OpaqueTemplateAliasesStopAtTheBranchDepthLimit()
    {
        const int maxDepth = 64;
        var log = new TemplateLog();
        int reads = 0;
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(log).WithFileInterface(_ =>
        {
            Assert.True(++reads <= maxDepth + 1, "Template resolution must stop at the branch depth limit.");
            return new MemoryStream(Encoding.UTF8.GetBytes(Template("a", FormattableString.Invariant($"alias-{reads}.rml"), reads)));
        }).Build();
        using var context = ui.CreateContext("header-cycle-depth", 200, 200);
        using var document = context.LoadDocumentFromMemory(Markup);
        document.ProcessHeader(new("ui/menu.rml", templateResources: ["alias-0.rml"])).Show();
        context.Update();

        Assert.Equal(maxDepth, reads);
        Assert.Equal(["Skipping template reference beyond depth 64: ui/alias-64.rml"], log.DepthLimits);
        Assert.Equal(new RmlNumericValue(maxDepth, RmlUnit.Px), document["panel"].GetStyleProperty("width")?.NumericValue);
    }

    [Fact]
    public void RepeatedTemplateBranchesStopAtTheHeaderBudgetAndApplyDocumentStyles()
    {
        const int maxReferences = 4096;
        var log = new TemplateLog(maxReferences);
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(log).WithFileInterface(path =>
        {
            if (!path.StartsWith("ui/node-", StringComparison.Ordinal) ||
                !int.TryParse(Path.GetFileNameWithoutExtension(path).AsSpan("node-".Length), out int level) || level > 15)
                return null;

            var link = FormattableString.Invariant($"<link type=\"text/template\" href=\"node-{level + 1}.rml\"/>");
            string content = $"<template name=\"branch\"><head>{link}{link}</head><body></body></template>";
            return new MemoryStream(Encoding.UTF8.GetBytes(content));
        }).Build();
        using var context = ui.CreateContext("header-template-budget", 200, 200);
        using var document = context.LoadDocumentFromMemory(Markup);
        document.ProcessHeader(new("ui/menu.rml", "Bounded",
            templateResources: ["node-0.rml"],
            styleSheets: [RmlDocumentResource.Inline("#panel { height: 73px; }")])).Show();
        context.Update();

        Assert.Equal(maxReferences, log.ResolvedReferences);
        Assert.Equal(["Skipping template references beyond the document limit of 4096"], log.BudgetLimits);
        Assert.Equal("Bounded", document.Title);
        Assert.Equal(new RmlNumericValue(73, RmlUnit.Px), document["panel"].GetStyleProperty("height")?.NumericValue);
    }

    private static string Template(string name, string dependency, int width) => $$"""
        <template name="{{name}}"><head>
        <link type="text/template" href="{{dependency}}"/>
        <style>#panel { width: {{width}}px; }</style>
        </head><body></body></template>
        """;

    private sealed class TemplateLog(int maxReferences = int.MaxValue) : IRmlSystemInterface
    {
        internal List<string> Cycles { get; } = [];
        internal List<string> DepthLimits { get; } = [];
        internal List<string> BudgetLimits { get; } = [];
        internal int ResolvedReferences { get; private set; }

        public string? JoinPath(string documentPath, string path)
        {
            if (path.StartsWith("node-", StringComparison.Ordinal) && ++ResolvedReferences > maxReferences)
                return "missing-template.rml"; // Keep the fixture bounded even against an unguarded Core.
            return null;
        }

        public bool? LogMessage(RmlLogType type, string message)
        {
            if (type == RmlLogType.Warning && message.StartsWith("Skipping cyclic template", StringComparison.Ordinal))
                Cycles.Add(message);
            if (type == RmlLogType.Warning && message.StartsWith("Skipping template reference beyond depth", StringComparison.Ordinal))
                DepthLimits.Add(message);
            if (type == RmlLogType.Warning && message.StartsWith("Skipping template references beyond the document limit", StringComparison.Ordinal))
                BudgetLimits.Add(message);
            return true;
        }
    }
}
