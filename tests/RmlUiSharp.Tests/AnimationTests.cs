using System.Globalization;
using System.Runtime.CompilerServices;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class AnimationTests
{
    [Theory]
    [InlineData(RmlTweenCurve.Back, -.0877)]
    [InlineData(RmlTweenCurve.Bounce, .234375)]
    [InlineData(RmlTweenCurve.Circular, .13397)]
    [InlineData(RmlTweenCurve.Cubic, .125)]
    [InlineData(RmlTweenCurve.Elastic, 0)]
    [InlineData(RmlTweenCurve.Exponential, .02678)]
    [InlineData(RmlTweenCurve.Linear, .5)]
    [InlineData(RmlTweenCurve.Quadratic, .25)]
    [InlineData(RmlTweenCurve.Quartic, .0625)]
    [InlineData(RmlTweenCurve.Quintic, .03125)]
    [InlineData(RmlTweenCurve.Sine, .29289)]
    public void InCurvesMatchNativeMidpoints(RmlTweenCurve curve, double midpoint)
    {
        var clock = new Clock();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("animation-curves", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>").Show();
        context.Update();
        var box = document["box"];
        Assert.True(box.Animate("opacity", "0.75", TimeSpan.FromSeconds(1), curve, RmlTweenDirection.In, start: "0.25"));
        Advance(clock, context, 10);
        Assert.Equal(.25 + midpoint * .5, Opacity(box), tolerance: .001);
        Advance(clock, context, 11);
        Assert.Equal(.75, Opacity(box), tolerance: .001);
    }

    [Fact]
    public void AnimatesAndExtendsKeysUsingTheHostClock()
    {
        var clock = new Clock();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("animation", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box' style='opacity:0'/></body></rml>").Show();
        context.Update();
        var box = document["box"];
        Assert.False(box.AddAnimationKey("opacity", "1", TimeSpan.FromSeconds(1)));
        Assert.True(box.Animate("opacity", "1", TimeSpan.FromSeconds(1), start: "0"));
        Assert.True(box.AddAnimationKey("opacity", "0", TimeSpan.FromSeconds(1)));
        Advance(clock, context, 10);
        Assert.InRange(Opacity(box), 0.45, 0.55);
        Advance(clock, context, 10);
        Assert.InRange(Opacity(box), 0.95, 1.0);
        Advance(clock, context, 10);
        Assert.InRange(Opacity(box), 0.45, 0.55);
        Advance(clock, context, 11);
        Assert.InRange(Opacity(box), 0, 0.05);
    }

    [Theory]
    [InlineData("all 1s linear-out")]
    [InlineData("opacity 1s linear-out, width 1s linear-out")]
    public void RuleChangesTransitionBothPropertiesWithoutSkippingEither(string transition)
    {
        var clock = new Clock();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("transition-erase", 160, 100);
        using var document = context.LoadDocumentFromMemory($$"""
            <rml><head><style>
            #box { display: block; width: 40px; height: 20px; opacity: 0.25; transition: {{transition}}; }
            #box.expanded { width: 80px; opacity: 0.75; }
            </style></head><body><div id="box"/></body></rml>
            """).Show();
        context.Update();

        var box = document["box"];
        Assert.Equal(40f, box.Bounds.Width);
        Assert.Equal(0.25, Opacity(box));

        box.SetClass("expanded");
        context.Update();
        Advance(clock, context, 10);
        Assert.Equal(60f, box.Bounds.Width, tolerance: 0.01f);
        Assert.Equal(0.5, Opacity(box), tolerance: 0.001);

        Advance(clock, context, 11);
        Assert.Equal(80f, box.Bounds.Width);
        Assert.Equal(0.75, Opacity(box));
    }

    [Fact]
    public void DelaysAndAlternatesIterationsAndRejectsBadValues()
    {
        var clock = new Clock();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("animation-options", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box' style='opacity:0'/></body></rml>").Show();
        context.Update();
        var box = document["box"];
        Assert.False(box.Animate("unknown-property", "1", TimeSpan.FromSeconds(1)));
        Assert.False(box.Animate("opacity", "not-a-value", TimeSpan.FromSeconds(1)));
        Assert.False(box.Animate("opacity", "1", TimeSpan.FromSeconds(1), start: "not-a-value"));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Animate("opacity", "1", TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Animate("opacity", "1", TimeSpan.FromSeconds(1), iterations: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Animate("opacity", "1", TimeSpan.FromSeconds(1), curve: (RmlTweenCurve)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Animate("opacity", "1", TimeSpan.FromSeconds(1), direction: (RmlTweenDirection)99));
        Assert.True(box.Animate("opacity", "1", TimeSpan.FromSeconds(1), iterations: 2, delay: TimeSpan.FromSeconds(.5), start: "0"));
        Advance(clock, context, 5);
        Assert.InRange(Opacity(box), 0, 0.05);
        Advance(clock, context, 25);
        Assert.InRange(Opacity(box), 0.95, 1.0);
        Advance(clock, context, 20);
        Assert.InRange(Opacity(box), 0, 0.05);
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => box.Animate("opacity", "1", TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void StandaloneTweensUseNativeCurvesAndNames()
    {
        Assert.Equal("linear-out", new RmlTween().ToString());
        Assert.Equal("none", default(RmlTween).ToString());
        Assert.Equal(.35f, default(RmlTween).Evaluate(.35f));
        Assert.Equal(new RmlTween(RmlTweenCurve.None), default(RmlTween));
        var mixed = new RmlTween(RmlTweenCurve.Quadratic, RmlTweenCurve.Cubic);
        Assert.Equal("quadratic-in-cubic-out", mixed.ToString());
        Assert.Equal(.125f, mixed.Evaluate(.25f));
        Assert.Equal(.9375f, mixed.Evaluate(.75f));
        Assert.Equal(.0625f, mixed.Reverse().Evaluate(.25f));
        Assert.Equal(mixed, mixed.Reverse().Reverse());
        Assert.Equal(new RmlTween(RmlTweenCurve.Cubic, RmlTweenDirection.InOut),
            new RmlTween(RmlTweenCurve.Cubic, RmlTweenCurve.Cubic));
        var custom = new RmlTween(static t => t * t);
        Assert.Equal("callback-in", custom.ToString());
        Assert.Equal("callback-out", custom.Reverse().ToString());
        Assert.Equal(.25f, custom.Evaluate(.5f));
        Assert.Equal(.75f, custom.Reverse().Evaluate(.5f));
        Assert.Equal(.125f, new RmlTween(static t => t * t, RmlTweenDirection.InOut).Evaluate(.25f));
        Assert.Equal(0f, custom.Evaluate(0));
        Assert.Equal(1f, custom.Evaluate(1));
        Assert.Throws<ArgumentNullException>(() => new RmlTween(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RmlTween(RmlTweenCurve.Linear, (RmlTweenCurve)12));
        Assert.Throws<ArgumentOutOfRangeException>(() => custom.Evaluate(float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => custom.Evaluate(-.1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => custom.Evaluate(1.1f));
        Assert.Throws<InvalidOperationException>(() => new RmlTween(static _ => float.NaN).Evaluate(.5f));
        var error = new FormatException("Invalid curve");
        Assert.Same(error, Assert.Throws<FormatException>(() => new RmlTween(_ => throw error).Evaluate(.25f)));
    }

    [Fact]
    public void MixedAndCustomCurvesStayAliveAcrossAnimationKeys()
    {
        var clock = new Clock();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("mixed-tweens", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>").Show();
        context.Update();
        var box = document["box"];
        var mixed = new RmlTween(RmlTweenCurve.Quadratic, RmlTweenCurve.Cubic);
        Assert.True(box.Animate("opacity", "1", TimeSpan.FromSeconds(1), mixed, start: "0"));
        var calls = 0;
        Assert.True(box.AddAnimationKey("opacity", "0", TimeSpan.FromSeconds(1),
            new RmlTween(t => { calls++; return t * t; })));
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Advance(clock, context, 5);
        Assert.Equal(.125, Opacity(box), tolerance: .002);
        Advance(clock, context, 10);
        Assert.Equal(.9375, Opacity(box), tolerance: .002);
        Advance(clock, context, 15);
        Assert.Equal(.75, Opacity(box), tolerance: .002);
        Assert.True(calls > 0);
    }

    [Fact]
    public void CustomTweenExceptionsReturnThroughTheUiBoundary()
    {
        var clock = new Clock();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("throwing-tweens", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>").Show();
        context.Update();
        var box = document["box"];
        var error = new FormatException("Invalid animation state");
        var fail = true;
        var tween = new RmlTween(t => fail && t > 0 ? throw error : t);
        Assert.True(box.Animate("opacity", "1", TimeSpan.FromSeconds(1), tween, start: "0"));
        Assert.Same(error, Assert.Throws<FormatException>(() => Advance(clock, context, 1)));
        fail = false;
        Advance(clock, context, 2);
        Assert.True(Opacity(box) > 0);
    }

    [Fact]
    public void AuthoredCallbackTweensPlayAfterTheirSourcePropertiesAndDictionaryAreDisposed()
    {
        var clock = new Clock();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("authored-tweens", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            @keyframes Pulse { from { opacity: 0; } to { opacity: 1; } }
            #transition { opacity: 0.25; }
            #transition.expanded { opacity: 0.75; }
            </style></head><body><div id="animation"/><div id="transition"/></body></rml>
            """).Show();
        context.Update();

        var animated = document["animation"];
        var transitioned = document["transition"];
        var calls = new TweenCalls();
        ApplyCallbackDeclarations(ui, animated, transitioned, calls);
        Assert.Equal(0, calls.Animation + calls.Transition);
        Assert.Equal(new RmlComputedTween("callback-in", null),
            Assert.IsAssignableFrom<IReadOnlyList<RmlComputedAnimation>>(animated.GetLocalStyleProperty("animation")!.Value)[0].Tween);
        Assert.Equal(new RmlComputedTween("callback-out", null),
            Assert.IsType<RmlComputedTransitionList>(transitioned.GetLocalStyleProperty("transition")!.Value).Entries[1].Tween);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        transitioned.SetClass("expanded");
        context.Update();
        Advance(clock, context, 10);

        Assert.Equal(.25, Opacity(animated), tolerance: .002);
        Assert.Equal(.625, Opacity(transitioned), tolerance: .002);
        Assert.True(calls.Animation > 0);
        Assert.True(calls.Transition > 0);
    }

    [Fact]
    public void AuthoredCallbackReportsExceptionsAndRejectsReentryDuringNativePlayback()
    {
        var clock = new Clock();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("authored-tween-errors", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>@keyframes Pulse { from { opacity: 0; } to { opacity: 1; } }</style></head>
            <body><div id="box"/></body></rml>
            """).Show();
        var box = document["box"];
        var error = new FormatException("Invalid authored easing state");
        var mode = 0;
        var tween = new RmlTween(progress =>
        {
            if (mode == 0) throw error;
            if (mode == 1) context.Update();
            return mode == 2 ? float.NaN : progress * progress;
        });
        using (var property = ui.CreateAnimationProperty([new("Pulse", 1, 0, tween)]))
            box.SetStyle(property);
        context.Update();

        Assert.Same(error, Assert.Throws<FormatException>(() => Advance(clock, context, 1)));
        mode = 1;
        Assert.Contains("re-enter", Assert.Throws<InvalidOperationException>(() => Advance(clock, context, 1)).Message);
        mode = 2;
        Assert.Contains("non-finite", Assert.Throws<InvalidOperationException>(() => Advance(clock, context, 1)).Message);
        mode = 3;
        Advance(clock, context, 1);
        Assert.Equal(.04, Opacity(box), tolerance: .002);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ApplyCallbackDeclarations(RmlUi ui, RmlElement animated, RmlElement transitioned, TweenCalls calls)
    {
        var animation = new RmlTween(progress =>
        {
            ++calls.Animation;
            return progress * progress;
        });
        using (var dictionary = ui.CreatePropertyDictionary())
        {
            using (var property = ui.CreateAnimationProperty([new("Pulse", 1, 0, animation)]))
                dictionary.Set(property);
            animated.SetStyles(dictionary);
        }
        Assert.Throws<RmlException>(() => ui.CreateAnimationProperty([new("Pulse", 0, 0, animation)]));

        var transition = new RmlTween(progress =>
        {
            ++calls.Transition;
            return progress * progress;
        }, RmlTweenDirection.Out);
        using var declaration = ui.CreateTransitionProperty(RmlComputedTransitionMode.ListedProperties,
            [new(RmlPropertyId.Width, 1, 0, new RmlTween()), new(RmlPropertyId.Opacity, 1, 0, transition)]);
        transitioned.SetStyle(declaration);
    }

    private sealed class TweenCalls
    {
        public int Animation { get; set; }
        public int Transition { get; set; }
    }

    private static double Opacity(RmlElement element) => double.Parse(element.GetStyle("opacity"), CultureInfo.InvariantCulture);

    private static void Advance(Clock clock, RmlContext context, int steps)
    {
        for (var i = 0; i < steps; i++)
        {
            clock.Time += .05;
            context.Update();
        }
    }

    private sealed class Clock : IRmlSystemInterface
    {
        public double Time { get; set; }
        public double? GetElapsedTime() => Time;
    }
}
