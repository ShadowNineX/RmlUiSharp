namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ComputedEffectsTests
{
    [Fact]
    public void EffectsKeepIndependentPresenceAcrossElementsAndUpdates()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed-effects", 240, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { font-effect: shadow(2px 3px #f00); }
            #foreground { width: 90px; height: 40px; image-color: #284a6c8e;
                          decorator: linear-gradient(to right, #f008, #00ff);
                          filter: brightness(0.5); mask-image: radial-gradient(circle, black, transparent); }
            #backdrop { width: 90px; height: 40px; backdrop-filter: blur(2px);
                        box-shadow: #000a 2px 3px 8px; font-effect: none; }
            </style></head><body>
            <div id="foreground"><div id="child"/></div><div id="backdrop"/>
            </body></rml>
            """).Show();
        context.Update();

        var foreground = document["foreground"];
        var before = foreground.GetComputedStyle();
        var child = document["child"].GetComputedStyle();
        var backdrop = document["backdrop"].GetComputedStyle();

        Assert.True(before.HasDecorator);
        Assert.True(before.HasMaskImage);
        Assert.True(before.HasFilter);
        Assert.False(before.HasBackdropFilter);
        Assert.False(before.HasBoxShadow);
        Assert.True(before.HasFontEffect);
        Assert.Equal(new RmlColor(40, 74, 108, 142), before.GetColor("image-color"));

        Assert.False(child.HasDecorator);
        Assert.False(child.HasMaskImage);
        Assert.False(child.HasFilter);
        Assert.True(child.HasFontEffect);
        Assert.Equal(new RmlColor(255, 255, 255), child.GetColor("image-color"));

        Assert.True(backdrop.HasBackdropFilter);
        Assert.True(backdrop.HasBoxShadow);
        Assert.False(backdrop.HasFilter);
        Assert.False(backdrop.HasFontEffect);

        foreground.SetStyle("decorator", "none").SetStyle("filter", "none")
            .SetStyle("mask-image", "none").SetStyle("image-color", "#76543210");
        document["backdrop"].SetStyle("backdrop-filter", "none").SetStyle("box-shadow", "none");
        context.Update();

        var after = foreground.GetComputedStyle();
        var cleared = document["backdrop"].GetComputedStyle();
        Assert.False(after.HasDecorator);
        Assert.False(after.HasFilter);
        Assert.False(after.HasMaskImage);
        Assert.True(after.HasFontEffect);
        Assert.Equal(new RmlColor(118, 84, 50, 16), after.GetColor("image-color"));
        Assert.False(cleared.HasBackdropFilter);
        Assert.False(cleared.HasBoxShadow);
        Assert.True(before.HasDecorator);
        Assert.True(backdrop.HasBackdropFilter);
    }

    [Fact]
    public void TransformAndPerspectiveOriginsRetainUnitsAndIndependentPresence()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed-origins", 240, 160).SetScale(2);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            #scene { perspective: 80dp; perspective-origin: 12dp 70%; }
            #object { transform: perspective(90px) translateX(10px); transform-origin: 25% 7dp 3dp; }
            </style></head><body><div id="scene"><div id="object"/></div></body></rml>
            """).Show();
        context.Update();

        var scene = document["scene"];
        var sceneStyle = scene.GetComputedStyle();
        var objectStyle = document["object"].GetComputedStyle();

        Assert.True(sceneStyle.HasLocalPerspective);
        Assert.False(sceneStyle.HasLocalTransform);
        Assert.Equal(160, sceneStyle.GetNumber("perspective"));
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Pixels, 24), sceneStyle.GetLength("perspective-origin-x"));
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Percentage, 70), sceneStyle.GetLength("perspective-origin-y"));

        Assert.True(objectStyle.HasLocalTransform);
        Assert.False(objectStyle.HasLocalPerspective);
        Assert.Equal(0, objectStyle.GetNumber("perspective"));
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Percentage, 50), objectStyle.GetLength("perspective-origin-x"));
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Percentage, 25), objectStyle.GetLength("transform-origin-x"));
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Pixels, 14), objectStyle.GetLength("transform-origin-y"));
        Assert.Equal(6, objectStyle.GetNumber("transform-origin-z"));

        scene.SetStyle("perspective", "-8px").SetStyle("perspective-origin", "right bottom");
        context.Update();
        var inactive = scene.GetComputedStyle();
        Assert.False(inactive.HasLocalPerspective);
        Assert.Equal(-8, inactive.GetNumber("perspective"));
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Percentage, 100), inactive.GetLength("perspective-origin-x"));
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Percentage, 100), inactive.GetLength("perspective-origin-y"));

        scene.SetStyle("perspective", "none");
        context.Update();
        var cleared = scene.GetComputedStyle();
        Assert.False(cleared.HasLocalPerspective);
        Assert.Equal(0, cleared.GetNumber("perspective"));
        Assert.True(sceneStyle.HasLocalPerspective);
        Assert.Equal(160, sceneStyle.GetNumber("perspective"));
    }
}
