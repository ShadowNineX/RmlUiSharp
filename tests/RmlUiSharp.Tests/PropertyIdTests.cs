namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class PropertyIdTests
{
    private static readonly (RmlPropertyId Id, byte Native, string Name)[] PropertyCases =
    [
        (RmlPropertyId.MarginTop, 1, "margin-top"),
        (RmlPropertyId.MarginRight, 2, "margin-right"),
        (RmlPropertyId.MarginBottom, 3, "margin-bottom"),
        (RmlPropertyId.MarginLeft, 4, "margin-left"),
        (RmlPropertyId.PaddingTop, 5, "padding-top"),
        (RmlPropertyId.PaddingRight, 6, "padding-right"),
        (RmlPropertyId.PaddingBottom, 7, "padding-bottom"),
        (RmlPropertyId.PaddingLeft, 8, "padding-left"),
        (RmlPropertyId.BorderTopWidth, 9, "border-top-width"),
        (RmlPropertyId.BorderRightWidth, 10, "border-right-width"),
        (RmlPropertyId.BorderBottomWidth, 11, "border-bottom-width"),
        (RmlPropertyId.BorderLeftWidth, 12, "border-left-width"),
        (RmlPropertyId.BorderTopColor, 13, "border-top-color"),
        (RmlPropertyId.BorderRightColor, 14, "border-right-color"),
        (RmlPropertyId.BorderBottomColor, 15, "border-bottom-color"),
        (RmlPropertyId.BorderLeftColor, 16, "border-left-color"),
        (RmlPropertyId.BorderTopLeftRadius, 17, "border-top-left-radius"),
        (RmlPropertyId.BorderTopRightRadius, 18, "border-top-right-radius"),
        (RmlPropertyId.BorderBottomRightRadius, 19, "border-bottom-right-radius"),
        (RmlPropertyId.BorderBottomLeftRadius, 20, "border-bottom-left-radius"),
        (RmlPropertyId.Display, 21, "display"),
        (RmlPropertyId.Position, 22, "position"),
        (RmlPropertyId.Top, 23, "top"),
        (RmlPropertyId.Right, 24, "right"),
        (RmlPropertyId.Bottom, 25, "bottom"),
        (RmlPropertyId.Left, 26, "left"),
        (RmlPropertyId.Float, 27, "float"),
        (RmlPropertyId.Clear, 28, "clear"),
        (RmlPropertyId.BoxSizing, 29, "box-sizing"),
        (RmlPropertyId.ZIndex, 30, "z-index"),
        (RmlPropertyId.Width, 31, "width"),
        (RmlPropertyId.MinWidth, 32, "min-width"),
        (RmlPropertyId.MaxWidth, 33, "max-width"),
        (RmlPropertyId.Height, 34, "height"),
        (RmlPropertyId.MinHeight, 35, "min-height"),
        (RmlPropertyId.MaxHeight, 36, "max-height"),
        (RmlPropertyId.LineHeight, 37, "line-height"),
        (RmlPropertyId.VerticalAlign, 38, "vertical-align"),
        (RmlPropertyId.OverflowX, 39, "overflow-x"),
        (RmlPropertyId.OverflowY, 40, "overflow-y"),
        (RmlPropertyId.Clip, 41, "clip"),
        (RmlPropertyId.Visibility, 42, "visibility"),
        (RmlPropertyId.TextOverflow, 43, "text-overflow"),
        (RmlPropertyId.BackgroundColor, 44, "background-color"),
        (RmlPropertyId.Color, 45, "color"),
        (RmlPropertyId.CaretColor, 46, "caret-color"),
        (RmlPropertyId.ImageColor, 47, "image-color"),
        (RmlPropertyId.FontFamily, 48, "font-family"),
        (RmlPropertyId.FontStyle, 49, "font-style"),
        (RmlPropertyId.FontWeight, 50, "font-weight"),
        (RmlPropertyId.FontSize, 51, "font-size"),
        (RmlPropertyId.FontKerning, 52, "font-kerning"),
        (RmlPropertyId.LetterSpacing, 53, "letter-spacing"),
        (RmlPropertyId.TextAlign, 54, "text-align"),
        (RmlPropertyId.TextDecoration, 55, "text-decoration"),
        (RmlPropertyId.TextTransform, 56, "text-transform"),
        (RmlPropertyId.WhiteSpace, 57, "white-space"),
        (RmlPropertyId.WordBreak, 58, "word-break"),
        (RmlPropertyId.RowGap, 59, "row-gap"),
        (RmlPropertyId.ColumnGap, 60, "column-gap"),
        (RmlPropertyId.Cursor, 61, "cursor"),
        (RmlPropertyId.Drag, 62, "drag"),
        (RmlPropertyId.TabIndex, 63, "tab-index"),
        (RmlPropertyId.ScrollbarMargin, 64, "scrollbar-margin"),
        (RmlPropertyId.OverscrollBehavior, 65, "overscroll-behavior"),
        (RmlPropertyId.Perspective, 66, "perspective"),
        (RmlPropertyId.PerspectiveOriginX, 67, "perspective-origin-x"),
        (RmlPropertyId.PerspectiveOriginY, 68, "perspective-origin-y"),
        (RmlPropertyId.Transform, 69, "transform"),
        (RmlPropertyId.TransformOriginX, 70, "transform-origin-x"),
        (RmlPropertyId.TransformOriginY, 71, "transform-origin-y"),
        (RmlPropertyId.TransformOriginZ, 72, "transform-origin-z"),
        (RmlPropertyId.Transition, 73, "transition"),
        (RmlPropertyId.Animation, 74, "animation"),
        (RmlPropertyId.Opacity, 75, "opacity"),
        (RmlPropertyId.PointerEvents, 76, "pointer-events"),
        (RmlPropertyId.Focus, 77, "focus"),
        (RmlPropertyId.Decorator, 78, "decorator"),
        (RmlPropertyId.MaskImage, 79, "mask-image"),
        (RmlPropertyId.FontEffect, 80, "font-effect"),
        (RmlPropertyId.Filter, 81, "filter"),
        (RmlPropertyId.BackdropFilter, 82, "backdrop-filter"),
        (RmlPropertyId.BoxShadow, 83, "box-shadow"),
        (RmlPropertyId.FillImage, 84, "fill-image"),
        (RmlPropertyId.AlignContent, 85, "align-content"),
        (RmlPropertyId.AlignItems, 86, "align-items"),
        (RmlPropertyId.AlignSelf, 87, "align-self"),
        (RmlPropertyId.FlexBasis, 88, "flex-basis"),
        (RmlPropertyId.FlexDirection, 89, "flex-direction"),
        (RmlPropertyId.FlexGrow, 90, "flex-grow"),
        (RmlPropertyId.FlexShrink, 91, "flex-shrink"),
        (RmlPropertyId.FlexWrap, 92, "flex-wrap"),
        (RmlPropertyId.JustifyContent, 93, "justify-content"),
        (RmlPropertyId.NavUp, 94, "nav-up"),
        (RmlPropertyId.NavRight, 95, "nav-right"),
        (RmlPropertyId.NavDown, 96, "nav-down"),
        (RmlPropertyId.NavLeft, 97, "nav-left"),
        (RmlPropertyId.Language, 98, "-rmlui-language"),
        (RmlPropertyId.Direction, 99, "-rmlui-direction"),
    ];

    [Fact]
    public void PropertyIdsMatchEveryNativeNameAndByteValue()
    {
        using var ui = RmlUi.Create();
        Assert.Equal(Enum.GetValues<RmlPropertyId>().Length - 1, PropertyCases.Length);
        foreach (var (id, native, name) in PropertyCases)
        {
            Assert.Equal(native, (byte)id);
            Assert.Equal(id, ui.GetPropertyId(name));
            Assert.Equal(name, ui.GetPropertyName(id));
        }
        Assert.Equal(RmlPropertyId.Invalid, ui.GetPropertyId("not-a-real-rcss-name"));
        Assert.Null(ui.GetPropertyName(RmlPropertyId.Invalid));
    }

    private static readonly (RmlShorthandId Id, byte Native, string Name)[] ShorthandCases =
    [
        (RmlShorthandId.Margin, 1, "margin"),
        (RmlShorthandId.Padding, 2, "padding"),
        (RmlShorthandId.BorderWidth, 3, "border-width"),
        (RmlShorthandId.BorderColor, 4, "border-color"),
        (RmlShorthandId.BorderTop, 5, "border-top"),
        (RmlShorthandId.BorderRight, 6, "border-right"),
        (RmlShorthandId.BorderBottom, 7, "border-bottom"),
        (RmlShorthandId.BorderLeft, 8, "border-left"),
        (RmlShorthandId.Border, 9, "border"),
        (RmlShorthandId.BorderRadius, 10, "border-radius"),
        (RmlShorthandId.Inset, 11, "inset"),
        (RmlShorthandId.Overflow, 12, "overflow"),
        (RmlShorthandId.Background, 13, "background"),
        (RmlShorthandId.Font, 14, "font"),
        (RmlShorthandId.Gap, 15, "gap"),
        (RmlShorthandId.PerspectiveOrigin, 16, "perspective-origin"),
        (RmlShorthandId.TransformOrigin, 17, "transform-origin"),
        (RmlShorthandId.Flex, 18, "flex"),
        (RmlShorthandId.FlexFlow, 19, "flex-flow"),
        (RmlShorthandId.Nav, 20, "nav"),
    ];

    [Fact]
    public void ShorthandIdsMatchEveryNativeNameAndByteValue()
    {
        using var ui = RmlUi.Create();
        Assert.Equal(Enum.GetValues<RmlShorthandId>().Length - 1, ShorthandCases.Length);
        foreach (var (id, native, name) in ShorthandCases)
        {
            Assert.Equal(native, (byte)id);
            Assert.Equal(id, ui.GetShorthandId(name));
            Assert.Equal(name, ui.GetShorthandName(id));
        }
        Assert.Equal(RmlShorthandId.Invalid, ui.GetShorthandId("not-a-real-rcss-name"));
        Assert.Null(ui.GetShorthandName(RmlShorthandId.Invalid));
    }

}
