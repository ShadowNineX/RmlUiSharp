using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class LogTests
{
    [Fact]
    public void MessageDeliversEachSeverityAndTreatsPercentSequencesAsText()
    {
        var logger = new RecordingLogger();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(logger).Build();
        logger.Messages.Clear();
        const string message = "航路 100%: %s %% %d";
        var severities = Enum.GetValues<RmlLogType>();

        foreach (var type in severities)
            ui.LogMessage(type, message);

        Assert.Equal(severities.Select(type => (type, message)), logger.Messages);
    }

    [Theory]
    [InlineData(true, 0, "0")]
    [InlineData(false, -17, "-17")]
    [InlineData(true, int.MaxValue, "2147483647")]
    public void ReportAssertionReturnsTheLoggerDecisionAndPreservesTheFullSite(bool resume, int line, string expectedLine)
    {
        var logger = new RecordingLogger { ContinueExecution = resume };
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(logger).Build();
        logger.Messages.Clear();
        var message = new string('x', 1100) + " 航路 100% %s";
        const string fileName = "views/飛行%02d.rml";

        Assert.Equal(resume, ui.ReportAssertion(message, fileName, line));

        Assert.Equal((RmlLogType.Assert, $"{message}\n{fileName}:{expectedLine}"), Assert.Single(logger.Messages));
    }

    [Fact]
    public void MissingFontDiagnosticUsesTheInheritedNamedProperty()
    {
        var logger = new RecordingLogger();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(logger).Build();
        using var context = ui.CreateContext("missing-font-family", 200, 150);
        logger.Messages.Clear();

        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            p { display: block; }
            #named { display: block; font-family: rmlsharp-unregistered-test-family; }
            </style></head><body>
            <p id="unspecified">No family</p>
            <div id="named"><p id="inherits">Inherited family</p></div>
            </body></rml>
            """).Show();
        context.Update();

        Assert.Contains(logger.Messages, entry => entry.Type == RmlLogType.Warning &&
            entry.Message.StartsWith("No font face defined. Missing 'font-family' property.", StringComparison.Ordinal) &&
            entry.Message.Contains("p#unspecified", StringComparison.Ordinal));
        Assert.Contains(logger.Messages, entry => entry.Type == RmlLogType.Warning &&
            entry.Message.StartsWith("No font face defined. Ensure ", StringComparison.Ordinal) &&
            entry.Message.Contains("'rmlsharp-unregistered-test-family' [regular]", StringComparison.Ordinal));
    }

    [Fact]
    public void AssertionCallbackFailurePropagatesWithoutPoisoningTheNextReport()
    {
        var logger = new RecordingLogger();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(logger).Build();
        logger.Messages.Clear();
        var failure = new InvalidOperationException("Assertion callback failed.");
        logger.Failure = failure;

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => ui.ReportAssertion("first", "view.rml", 4)));
        logger.Failure = null;
        Assert.True(ui.ReportAssertion("second", "view.rml", 5));
        Assert.Equal((RmlLogType.Assert, "second\nview.rml:5"), Assert.Single(logger.Messages));
    }

    [Fact]
    public void ParseErrorDeliversNativeFileAndLinePrefix()
    {
        var logger = new RecordingLogger();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(logger).Build();
        logger.Messages.Clear();
        const string fileName = "views/航路%02d.rml";
        const string message = "unexpected %s";

        ui.LogParseError(fileName, 17, message);
        ui.LogParseError(fileName, 0, message);
        ui.LogParseError(fileName, int.MinValue, message);

        Assert.Equal(
            new[]
            {
                (RmlLogType.Error, $"{fileName}:17: {message}"),
                (RmlLogType.Error, $"{fileName}:0: {message}"),
                (RmlLogType.Error, $"{fileName}: {message}")
            },
            logger.Messages);
    }

    [Fact]
    public void NativeCapacityIncludesParsePrefixAndMaySplitUtf8()
    {
        var logger = new RecordingLogger();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(logger).Build();
        logger.Messages.Clear();
        var fits = new string('a', 1021);
        var almostFits = fits[..^1];
        const string prefix = "view.rml:7: ";

        ui.LogMessage(RmlLogType.Info, fits);
        ui.LogMessage(RmlLogType.Info, fits + "z");
        ui.LogMessage(RmlLogType.Info, almostFits + "é");
        ui.LogParseError("view.rml", 7, fits);

        Assert.Equal(
            new[]
            {
                (RmlLogType.Info, fits),
                (RmlLogType.Info, fits),
                (RmlLogType.Info, almostFits + "\uFFFD"),
                (RmlLogType.Error, prefix + fits[..(fits.Length - prefix.Length)])
            },
            logger.Messages);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CallbackExceptionPropagatesAndDoesNotPoisonNextLog(bool parseError)
    {
        var logger = new RecordingLogger();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(logger).Build();
        logger.Messages.Clear();
        var failure = new InvalidOperationException("Logging callback failed.");
        logger.Failure = failure;

        void Write()
        {
            if (parseError)
                ui.LogParseError("view.rml", 3, "diagnostic");
            else
                ui.LogMessage(RmlLogType.Warning, "diagnostic");
        }

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(Write));
        logger.Failure = null;
        Write();
        Assert.Single(logger.Messages);
    }

    [Fact]
    public void RejectsInvalidInputBeforeEnteringNativeLogging()
    {
        var logger = new RecordingLogger();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(logger).Build();
        logger.Messages.Clear();

        Assert.Throws<ArgumentNullException>("message", () => ui.ReportAssertion(null!, "view.rml", 1));
        Assert.Throws<ArgumentNullException>("fileName", () => ui.ReportAssertion("message", null!, 1));
        Assert.Throws<ArgumentException>("message", () => ui.ReportAssertion("bad\0text", "view.rml", 1));
        Assert.Throws<ArgumentException>("fileName", () => ui.ReportAssertion("message", "bad\0file", 1));
        Assert.Throws<EncoderFallbackException>(() => ui.ReportAssertion("\uD800", "view.rml", 1));
        Assert.Throws<EncoderFallbackException>(() => ui.ReportAssertion("message", "\uD800", 1));
        Assert.Throws<ArgumentOutOfRangeException>("type", () => ui.LogMessage((RmlLogType)6, "reserved"));
        Assert.Throws<ArgumentNullException>("message", () => ui.LogMessage(RmlLogType.Warning, null!));
        Assert.Throws<ArgumentException>("message", () => ui.LogMessage(RmlLogType.Warning, "a\0b"));
        Assert.Throws<ArgumentException>("fileName", () => ui.LogParseError("a\0b", -1, "message"));
        Assert.Throws<EncoderFallbackException>(() => ui.LogMessage(RmlLogType.Warning, "\uD800"));
        Assert.Throws<EncoderFallbackException>(() => ui.LogParseError("a.rml", 1, "\uD800"));
        Assert.Throws<EncoderFallbackException>(() => ui.LogParseError("\uD800", 1, "message"));
        Assert.Empty(logger.Messages);
    }

    private sealed class RecordingLogger : IRmlSystemInterface
    {
        public List<(RmlLogType Type, string Message)> Messages { get; } = [];
        public Exception? Failure { get; set; }
        public bool ContinueExecution { get; init; } = true;

        public bool? LogMessage(RmlLogType type, string message)
        {
            if (Failure is { } failure) throw failure;
            Messages.Add((type, message));
            return ContinueExecution;
        }
    }
}
