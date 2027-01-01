namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DocumentRootTagTests
{
    [Fact]
    public void EmptyAndParsedDocumentsUseTheRegisteredRootTag()
    {
        using var ui = RmlUi.Create();
        Assert.Same(ui, ui.RegisterDocumentRootTag("dialog-shell"));
        using var context = ui.CreateContext("custom-documents", 200, 80);
        using var otherContext = ui.CreateContext("default-documents", 200, 80);

        using var empty = context.CreateDocument("dialog-shell");
        Assert.Equal("dialog-shell", empty.Root.TagName);
        Assert.Equal("body", context.DocumentsBaseTag);
        empty.Title = "Empty document";
        Assert.Equal("Empty document", empty.Title);

        context.DocumentsBaseTag = "dialog-shell";
        using var loaded = context.LoadDocumentFromMemory("""
            <rml><head><title>Loaded document</title></head>
              <body id="custom-root" class="modal">
                <dialog-shell id="ordinary-child"/>
              </body>
            </rml>
            """);
        using var standard = otherContext.LoadDocumentFromMemory("<rml><body/></rml>");
        Assert.Equal("body", standard.Root.TagName);
        Assert.Equal("Loaded document", loaded.Title);
        Assert.True(loaded.Root.Matches("dialog-shell.modal"));
        Assert.Same(loaded, context.GetDocument("custom-root"));
        Assert.Equal(2, context.DocumentCount);
        Assert.Equal(1, otherContext.DocumentCount);

        // Both the parsed child and the detached tag must remain importable as regular elements.
        Assert.Equal("dialog-shell", loaded["ordinary-child"].TagName);
        standard.ImportElement(loaded["ordinary-child"]).ReleaseDetached();
        var detached = loaded.CreateElement("dialog-shell");
        standard.ImportElement(detached).ReleaseDetached();
        detached.ReleaseDetached();

        loaded.Dispose();
        context.Update();
        Assert.Null(context.GetDocument("custom-root"));
        Assert.Equal(1, context.DocumentCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Dialog-shell")]
    [InlineData("9dialog")]
    [InlineData("dialog shell")]
    [InlineData("dialog:shell")]
    [InlineData("dialog.shell")]
    [InlineData("dialog\0shell")]
    [InlineData("démo")]
    public void RootTagMustUseLowercaseAscii(string tag)
    {
        using var ui = RmlUi.Create();
        Assert.Throws<ArgumentException>(() => ui.RegisterDocumentRootTag(tag));
    }

    [Fact]
    public void ReservedAndDuplicateTagsAreRejectedAndRegistrationsEndWithTheSession()
    {
        using (var ui = RmlUi.Create())
        {
            Assert.Throws<RmlException>(() => ui.RegisterDocumentRootTag("body"));
            Assert.Throws<RmlException>(() => ui.RegisterDocumentRootTag("head"));
            Assert.Throws<RmlException>(() => ui.RegisterDocumentRootTag("textarea"));
            ui.RegisterDocumentRootTag("document_root-2");
            Assert.Throws<RmlException>(() => ui.RegisterDocumentRootTag("document_root-2"));
        }

        using var next = RmlUi.Create();
        using var context = next.CreateContext("new-session", 200, 80);
        Assert.Throws<RmlException>(() => context.CreateDocument("document_root-2"));
        Assert.Equal(0, context.DocumentCount);
        next.RegisterDocumentRootTag("document_root-2");
        using var document = context.CreateDocument("document_root-2");
        Assert.Equal("document_root-2", document.Root.TagName);
    }
}
