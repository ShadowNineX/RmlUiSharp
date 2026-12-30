namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class PropertyIdSetTests
{
    [Fact]
    public void ValueEditsAndAlgebraPreserveOrderedIdsAcrossBothWords()
    {
        var low = (RmlPropertyId)63;
        var high = (RmlPropertyId)64;
        var highest = (RmlPropertyId)127;
        var empty = default(RmlPropertyIdSet);
        Assert.True(empty.IsEmpty);
        Assert.Empty(empty);
        var original = new RmlPropertyIdSet([highest, high, RmlPropertyId.MarginTop, low, high]);
        Assert.Equal(4, original.Count);
        Assert.False(original.IsEmpty);
        Assert.True(original.Contains(low));
        Assert.True(original.Contains(high));
        Assert.True(original.Contains(highest));
        Assert.Equal([RmlPropertyId.MarginTop, low, high, highest], original.ToArray());

        var edited = original.With(RmlPropertyId.Width).Without(high);
        Assert.Equal([RmlPropertyId.MarginTop, RmlPropertyId.Width, low, highest], edited.ToArray());
        Assert.True(original.Contains(high));
        Assert.False(original.Contains(RmlPropertyId.Width));
        Assert.Equal(original, original.With(high));
        Assert.Equal(original, original.Without(RmlPropertyId.Width));
        Assert.Equal([RmlPropertyId.MarginTop, RmlPropertyId.Width, low, high, highest], original.Union(edited).ToArray());
        Assert.Equal([RmlPropertyId.MarginTop, low, highest], original.Intersect(edited).ToArray());
        Assert.Equal(empty, original.Intersect(empty));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(128)]
    [InlineData(255)]
    public void RejectsIdsOutsideTheNativeRangeWithoutAliasingOtherBits(int index)
    {
        var id = (RmlPropertyId)index;
        var set = new RmlPropertyIdSet([(RmlPropertyId)127, RmlPropertyId.MarginTop]);
        Assert.False(set.Contains(id));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RmlPropertyIdSet([id]));
        Assert.Throws<ArgumentOutOfRangeException>(() => set.With(id));
        Assert.Throws<ArgumentOutOfRangeException>(() => set.Without(id));
        Assert.Equal([RmlPropertyId.MarginTop, (RmlPropertyId)127], set.ToArray());
    }

    [Fact]
    public void NativePropertySetsPreserveRegisteredIdsAndDeduplicateNestedShorthands()
    {
        using var ui = RmlUi.Create();
        var local = ui.CreatePropertySpecification("id-set-local").View;
        Assert.Empty(local.GetRegisteredProperties());
        Assert.Empty(local.GetRegisteredInheritedProperties());
        var initial = new RmlPropertyIdSet(ui.GetRegisteredProperties());
        var property = ui.RegisterStyleProperty("review-extent", "2px", "length", inherited: true, forcesLayout: true);
        ui.RegisterStyleShorthand("review-first", ["review-extent", "margin-right"], RmlShorthandType.FallThrough);
        ui.RegisterStyleShorthand("review-second", ["width", "review-extent"], RmlShorthandType.FallThrough);
        var combined = ui.RegisterStyleShorthand("review-combined",
            ["review-second", "review-first"], RmlShorthandType.RecursiveRepeat);

        var registered = new RmlPropertyIdSet(ui.GetRegisteredProperties());
        var inherited = new RmlPropertyIdSet(ui.GetRegisteredInheritedProperties());
        var layout = new RmlPropertyIdSet(ui.GetRegisteredPropertiesForcingLayout());
        var expandedIds = ui.GetShorthandUnderlyingProperties(combined);
        var expanded = new RmlPropertyIdSet(expandedIds);
        var expected = new[] { RmlPropertyId.MarginRight, RmlPropertyId.Width, property };
        Assert.Equal(expected, expandedIds);
        Assert.Equal(initial.With(property), registered);
        Assert.False(initial.Contains(property));
        Assert.Equal([property], expanded.Intersect(inherited).ToArray());
        Assert.Equal(expected, expanded.Intersect(layout).ToArray());
    }
}
