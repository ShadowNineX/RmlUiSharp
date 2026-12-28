namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ResourceUrlTests
{
    [Fact]
    public void RelativeAssetUsesNativePathAndQueryRulesAndOutlivesSession()
    {
        const string input = "ui/screens/../menu.final.rml?theme=dark&search=two+words&theme=light&caf%C3%A9=%E2%98%83&flag";
        RmlUrl? url;
        using (var ui = RmlUi.Create())
            Assert.True(ui.TryParseUrl(input, out url));

        Assert.NotNull(url);
        Assert.Equal(input, url.Original);
        Assert.Equal("file", url.Protocol);
        Assert.Equal("", url.Host);
        Assert.Equal(0, url.Port);
        Assert.Equal("ui/", url.Path);
        Assert.Equal("menu.final", url.FileName);
        Assert.Equal("rml", url.Extension);
        Assert.Equal("ui/menu.final.rml", url.PathedFileName);
        Assert.Equal(4, url.Parameters.Count);
        Assert.Equal("light", url.Parameters["theme"]);
        Assert.Equal("two words", url.Parameters["search"]);
        Assert.Equal("☃", url.Parameters["café"]);
        Assert.Equal("", url.Parameters["flag"]);
        Assert.Equal("caf%C3%A9=%E2%98%83&flag=&search=two%20words&theme=light", url.QueryString);
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)url.Parameters).Add("new", "value"));
    }

    [Fact]
    public void AuthorityAndFileUrlComponentsMatchNativeParsing()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParseUrl("https://sample-user@assets.invalid:8443/views/main.rml", out var absolute));
        Assert.Equal("https", absolute.Protocol);
        Assert.Equal("sample-user", absolute.Login);
        Assert.Equal("", absolute.Password);
        Assert.Equal("assets.invalid", absolute.Host);
        Assert.Equal(8443, absolute.Port);
        Assert.Equal("views/main.rml", absolute.PathedFileName);

        Assert.True(ui.TryParseUrl("file:///views/main.rml", out var file));
        Assert.Equal("file", file.Protocol);
        Assert.Equal("", file.Host);
        Assert.Equal(-1, file.Port);
        Assert.Equal("views/main.rml", file.PathedFileName);

        Assert.True(ui.TryParseUrl("file:///C|/views/screen%40home.rml", out var drivePath));
        Assert.Equal("C|/views/screen%40home.rml", drivePath.PathedFileName);

        Assert.True(ui.TryParseUrl("", out var empty));
        Assert.Equal("", empty.Protocol);
        Assert.Equal("", empty.PathedFileName);
        Assert.Empty(empty.Parameters);
    }

    [Fact]
    public void InvalidInputReturnsFalseWithoutReachingNativeUrlLogging()
    {
        var logger = new RecordingSystem();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(logger).Build();
        logger.Messages.Clear();
        string[] invalid =
        [
            "https:/example.invalid/sample-only",
            "https://sample-user:sample-only@example.invalid:not-a-port/ui.rml",
            "https://example.invalid:2147483648/ui.rml",
            "https://example.invalid:80x/ui.rml",
            "https://example.invalid/ui@screen.rml",
            "ui.rml?flag&&other",
            "ui.rml?\" \"",
            "ui.rml?name=%",
            "ui.rml?name=%GG",
            "ui.rml?name=%FF",
            "ui\0.rml",
            "ui\ud800.rml"
        ];
        foreach (var value in invalid)
        {
            Assert.False(ui.TryParseUrl(value, out var url));
            Assert.Null(url);
        }
        Assert.Empty(logger.Messages);

        Assert.True(ui.TryParseUrl("ui.rml", out var recovered));
        Assert.Equal("ui.rml", recovered.PathedFileName);
    }

    [Fact]
    public void QueryComponentRoundTripsUtf8AndRejectsMalformedEscapes()
    {
        const string original = "café ☃+/-._~";
        var encoded = RmlUrl.EncodeQueryComponent(original);
        Assert.Equal("caf%C3%A9%20%E2%98%83%2B%2F-._~", encoded);
        Assert.True(RmlUrl.TryDecodeQueryComponent(encoded, out var decoded));
        Assert.Equal(original, decoded);
        Assert.True(RmlUrl.TryDecodeQueryComponent("a+b%2bc", out var form));
        Assert.Equal("a b+c", form);
        Assert.True(RmlUrl.TryDecodeQueryComponent("", out var empty));
        Assert.Equal("", empty);
        Assert.False(RmlUrl.TryDecodeQueryComponent("%C3", out var invalidUtf8));
        Assert.Null(invalidUtf8);
        Assert.False(RmlUrl.TryDecodeQueryComponent("%0", out _));
        Assert.False(RmlUrl.TryDecodeQueryComponent("%zz", out _));
        Assert.False(RmlUrl.TryDecodeQueryComponent("\ud800", out _));
    }

    private sealed class RecordingSystem : IRmlSystemInterface
    {
        internal List<string> Messages { get; } = [];

        public bool? LogMessage(RmlLogType type, string message)
        {
            Messages.Add(message);
            return true;
        }
    }
}
