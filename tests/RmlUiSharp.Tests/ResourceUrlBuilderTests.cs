namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ResourceUrlBuilderTests
{
    [Fact]
    public void StartsFromOwnedSnapshotAndNormalizesAnEditedResourcePath()
    {
        RmlUrl? source;
        using (var ui = RmlUi.Create())
            Assert.True(ui.TryParseUrl("ui/old.rml?theme=dark", out source));

        var builder = source.ToBuilder()
            .WithPath("mezzanine/../panels")
            .PrefixPath("assets")
            .WithFileName("menu.final")
            .WithExtension("rcss");
        Assert.Equal("assets/mezzanine/../panels/menu.final.rcss?theme=dark", builder.ToUrlString());

        using var session = RmlUi.Create();
        var result = builder.Build(session);
        Assert.Equal("assets/panels/", result.Path);
        Assert.Equal("menu.final", result.FileName);
        Assert.Equal("rcss", result.Extension);
        Assert.Equal("assets/panels/menu.final.rcss", result.PathedFileName);
        Assert.Equal("file", result.Protocol);
        Assert.Equal(0, result.Port);
        Assert.Equal("ui/old.rml?theme=dark", source.Original);
        Assert.Equal("dark", source.Parameters["theme"]);
    }

    [Fact]
    public void AuthoritativeComponentsRoundTripIncludingExplicitZeroPort()
    {
        using var ui = RmlUi.Create();
        var builder = new RmlUrlBuilder()
            .WithProtocol("rml+cache")
            .WithHost("assets.invalid")
            .WithCredentials("reader", "sample:phrase")
            .WithPort(0)
            .WithFileName("panel")
            .WithExtension("rml");

        var url = builder.Build(ui);
        Assert.Equal("rml+cache://reader:sample:phrase@assets.invalid:0/panel.rml", url.Original);
        Assert.Equal("rml+cache", url.Protocol);
        Assert.Equal("assets.invalid", url.Host);
        Assert.Equal("reader", url.Login);
        Assert.Equal("sample:phrase", url.Password);
        Assert.Equal(0, url.Port);
        Assert.Equal(url.Original, url.ToBuilder().ToUrlString());

        var cleared = url.ToBuilder().WithPort(null).WithCredentials(null).Build(ui);
        Assert.Equal("rml+cache://assets.invalid/panel.rml", cleared.Original);
        Assert.Equal(-1, cleared.Port);
        Assert.Empty(cleared.Login);
        Assert.Empty(cleared.Password);
        Assert.Equal("panel", builder.AsRelative().WithExtension("").Build(ui).Original);
    }

    [Fact]
    public void HostlessFileUrlAndRelativeAssetsRemainDistinct()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParseUrl("file:///C|/views/screen%40home.rml", out var file));
        var builder = file.ToBuilder().PrefixPath("");
        var changed = builder.WithExtension("rcss").Build(ui);
        Assert.Equal("file:///C|/views/screen%40home.rcss", changed.Original);
        Assert.Equal("C|/views/screen%40home.rcss", changed.PathedFileName);
        Assert.Empty(changed.Host);
        Assert.Equal(-1, changed.Port);

        Assert.Equal("C|/views/screen%40home.rcss", builder.AsRelative().ToUrlString());
        Assert.Equal("file:///views/", new RmlUrlBuilder().WithHost("").WithPath("views").ToUrlString());
        Assert.Equal("", new RmlUrlBuilder().Build(ui).Original);
    }

    [Fact]
    public void ReplacingAndClearingQueriesNeverReusesSerializedOrCallerOwnedState()
    {
        using var ui = RmlUi.Create();
        var input = new[]
        {
            KeyValuePair.Create("theme", "blue"),
            KeyValuePair.Create("theme", "café + & ="),
            KeyValuePair.Create("empty", ""),
            KeyValuePair.Create("", "flag")
        };
        var builder = new RmlUrlBuilder().WithProtocol("https").WithHost("assets.invalid")
            .WithParameter("stale", "old").WithParameters(input);
        input[0] = KeyValuePair.Create("changed", "bad");
        var first = builder.Build(ui);
        Assert.Equal("https://assets.invalid/?=flag&empty=&theme=caf%C3%A9%20%2B%20%26%20%3D", first.Original);
        Assert.Equal("café + & =", first.Parameters["theme"]);
        Assert.Equal("", first.Parameters["empty"]);
        Assert.Equal("flag", first.Parameters[""]);
        Assert.False(first.Parameters.ContainsKey("stale"));
        Assert.Equal("https://assets.invalid/", builder.ClearParameters().ToUrlString());
        Assert.Empty(builder.Build(ui).Parameters);
        Assert.Equal("café + & =", first.Parameters["theme"]);
        Assert.Equal("https://assets.invalid/?theme=new", builder.WithParameter("theme", "new").ToUrlString());
    }

    [Fact]
    public void RejectsComponentInjectionAndLetsTheBuilderRecover()
    {
        var builder = new RmlUrlBuilder().WithProtocol("https");
        Assert.Throws<ArgumentException>(() => builder.WithProtocol("https://"));
        Assert.Throws<ArgumentException>(() => builder.WithHost("assets.invalid:42"));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.WithPort(-1));
        Assert.Throws<ArgumentException>(() => builder.WithCredentials(null, "sample"));
        Assert.Throws<ArgumentException>(() => builder.WithCredentials("reader@redirect.invalid"));
        Assert.Throws<ArgumentException>(() => builder.WithPath("views?query"));
        Assert.Throws<ArgumentException>(() => builder.WithFileName("other/resource"));
        Assert.Throws<ArgumentException>(() => builder.WithExtension(".rml"));
        Assert.Throws<InvalidOperationException>(() => builder.WithPort(0).ToUrlString());
        Assert.Throws<InvalidOperationException>(() => builder.WithHost("assets.invalid").WithFileName("test@screen").ToUrlString());
        Assert.Equal("https://assets.invalid:0/test%40screen", builder.WithFileName("test%40screen").ToUrlString());
        Assert.Throws<InvalidOperationException>(() => builder.AsRelative().WithPath("C:/views").ToUrlString());
        Assert.Equal("C|/views/test%40screen", builder.WithPath("C|/views").ToUrlString());
    }
}
