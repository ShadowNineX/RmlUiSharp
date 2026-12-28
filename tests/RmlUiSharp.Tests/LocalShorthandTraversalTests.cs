namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class LocalShorthandTraversalTests
{
    [Fact]
    public void LocalShorthandsExpandToDistinctOrderedIdsThroughNestedOptionalItems()
    {
        using var ui = RmlUi.Create();
        var local = ui.CreatePropertySpecification("local-shorthands")
            .RegisterProperty(127, "wide", "12px", "length")
            .RegisterProperty(2, "short", "2px", "length")
            .RegisterProperty(51, "middle", "3px", "length")
            .RegisterProperty(44, "unused", "1px", "length")
            .RegisterShorthand(254, "pair", ["wide", "short?"], RmlShorthandType.FallThrough)
            .RegisterShorthand(7, "branch", ["pair", "middle"], RmlShorthandType.RecursiveRepeat)
            .RegisterShorthand(3, "all", ["branch", "pair", "wide", "branch"], RmlShorthandType.RecursiveRepeat);
        var view = local.View;
        var members = view.GetShorthandUnderlyingProperties("all");
        Assert.Equal<byte>([2, 51, 127], members);
        Assert.Equal<byte>(members, view.GetShorthandUnderlyingProperties(3));
        Assert.Equal<byte>([2, 127], view.GetShorthandUnderlyingProperties(254));
        Assert.True(view.GetShorthandDefinition("pair")!.Items[1].IsOptional);
        Assert.Empty(view.GetShorthandUnderlyingProperties("unused"));
        Assert.Empty(view.GetShorthandUnderlyingProperties("missing"));
        Assert.Empty(view.GetShorthandUnderlyingProperties(255));
        Assert.Throws<ArgumentException>(() => view.GetShorthandUnderlyingProperties(""));
        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<byte>>(members)[0] = 50);
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => view.GetShorthandUnderlyingProperties(3));
        Assert.Equal<byte>([2, 51, 127], members);
    }

    [Fact]
    public void NativeEffectShorthandsUseTheirOwnLonghandIds()
    {
        using var ui = RmlUi.Create();
        var shadow = Assert.IsType<RmlEffectSpecification>(ui.GetFontEffectSpecification("shadow"));
        var x = Assert.IsType<byte>(shadow.GetPropertyId("offset-x"));
        var y = Assert.IsType<byte>(shadow.GetPropertyId("offset-y"));
        var offset = Assert.IsType<byte>(shadow.GetShorthandId("offset"));
        Assert.Equal(new[] { x, y }.Order(), shadow.GetShorthandUnderlyingProperties("offset"));
        Assert.True(shadow.TryParseShorthand(offset, "3px 4px", out var declaration));
        Assert.Equal(declaration.Properties.Keys.Order(), shadow.GetShorthandUnderlyingProperties(offset));
    }
}
