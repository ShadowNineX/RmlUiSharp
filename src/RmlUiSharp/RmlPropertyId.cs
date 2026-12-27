namespace RmlUiSharp;

/// <summary>Identifies a built-in RmlUi 6.3 property by its native byte value.</summary>
public enum RmlPropertyId : byte
{
    /// <summary>No recognized identifier.</summary>
    Invalid = 0,
    /// <summary>The <c>margin-top</c> property.</summary>
    MarginTop = 1,
    /// <summary>The <c>margin-right</c> property.</summary>
    MarginRight = 2,
    /// <summary>The <c>margin-bottom</c> property.</summary>
    MarginBottom = 3,
    /// <summary>The <c>margin-left</c> property.</summary>
    MarginLeft = 4,
    /// <summary>The <c>padding-top</c> property.</summary>
    PaddingTop = 5,
    /// <summary>The <c>padding-right</c> property.</summary>
    PaddingRight = 6,
    /// <summary>The <c>padding-bottom</c> property.</summary>
    PaddingBottom = 7,
    /// <summary>The <c>padding-left</c> property.</summary>
    PaddingLeft = 8,
    /// <summary>The <c>border-top-width</c> property.</summary>
    BorderTopWidth = 9,
    /// <summary>The <c>border-right-width</c> property.</summary>
    BorderRightWidth = 10,
    /// <summary>The <c>border-bottom-width</c> property.</summary>
    BorderBottomWidth = 11,
    /// <summary>The <c>border-left-width</c> property.</summary>
    BorderLeftWidth = 12,
    /// <summary>The <c>border-top-color</c> property.</summary>
    BorderTopColor = 13,
    /// <summary>The <c>border-right-color</c> property.</summary>
    BorderRightColor = 14,
    /// <summary>The <c>border-bottom-color</c> property.</summary>
    BorderBottomColor = 15,
    /// <summary>The <c>border-left-color</c> property.</summary>
    BorderLeftColor = 16,
    /// <summary>The <c>border-top-left-radius</c> property.</summary>
    BorderTopLeftRadius = 17,
    /// <summary>The <c>border-top-right-radius</c> property.</summary>
    BorderTopRightRadius = 18,
    /// <summary>The <c>border-bottom-right-radius</c> property.</summary>
    BorderBottomRightRadius = 19,
    /// <summary>The <c>border-bottom-left-radius</c> property.</summary>
    BorderBottomLeftRadius = 20,
    /// <summary>The <c>display</c> property.</summary>
    Display = 21,
    /// <summary>The <c>position</c> property.</summary>
    Position = 22,
    /// <summary>The <c>top</c> property.</summary>
    Top = 23,
    /// <summary>The <c>right</c> property.</summary>
    Right = 24,
    /// <summary>The <c>bottom</c> property.</summary>
    Bottom = 25,
    /// <summary>The <c>left</c> property.</summary>
    Left = 26,
    /// <summary>The <c>float</c> property.</summary>
    Float = 27,
    /// <summary>The <c>clear</c> property.</summary>
    Clear = 28,
    /// <summary>The <c>box-sizing</c> property.</summary>
    BoxSizing = 29,
    /// <summary>The <c>z-index</c> property.</summary>
    ZIndex = 30,
    /// <summary>The <c>width</c> property.</summary>
    Width = 31,
    /// <summary>The <c>min-width</c> property.</summary>
    MinWidth = 32,
    /// <summary>The <c>max-width</c> property.</summary>
    MaxWidth = 33,
    /// <summary>The <c>height</c> property.</summary>
    Height = 34,
    /// <summary>The <c>min-height</c> property.</summary>
    MinHeight = 35,
    /// <summary>The <c>max-height</c> property.</summary>
    MaxHeight = 36,
    /// <summary>The <c>line-height</c> property.</summary>
    LineHeight = 37,
    /// <summary>The <c>vertical-align</c> property.</summary>
    VerticalAlign = 38,
    /// <summary>The <c>overflow-x</c> property.</summary>
    OverflowX = 39,
    /// <summary>The <c>overflow-y</c> property.</summary>
    OverflowY = 40,
    /// <summary>The <c>clip</c> property.</summary>
    Clip = 41,
    /// <summary>The <c>visibility</c> property.</summary>
    Visibility = 42,
    /// <summary>The <c>text-overflow</c> property.</summary>
    TextOverflow = 43,
    /// <summary>The <c>background-color</c> property.</summary>
    BackgroundColor = 44,
    /// <summary>The <c>color</c> property.</summary>
    Color = 45,
    /// <summary>The <c>caret-color</c> property.</summary>
    CaretColor = 46,
    /// <summary>The <c>image-color</c> property.</summary>
    ImageColor = 47,
    /// <summary>The <c>font-family</c> property.</summary>
    FontFamily = 48,
    /// <summary>The <c>font-style</c> property.</summary>
    FontStyle = 49,
    /// <summary>The <c>font-weight</c> property.</summary>
    FontWeight = 50,
    /// <summary>The <c>font-size</c> property.</summary>
    FontSize = 51,
    /// <summary>The <c>font-kerning</c> property.</summary>
    FontKerning = 52,
    /// <summary>The <c>letter-spacing</c> property.</summary>
    LetterSpacing = 53,
    /// <summary>The <c>text-align</c> property.</summary>
    TextAlign = 54,
    /// <summary>The <c>text-decoration</c> property.</summary>
    TextDecoration = 55,
    /// <summary>The <c>text-transform</c> property.</summary>
    TextTransform = 56,
    /// <summary>The <c>white-space</c> property.</summary>
    WhiteSpace = 57,
    /// <summary>The <c>word-break</c> property.</summary>
    WordBreak = 58,
    /// <summary>The <c>row-gap</c> property.</summary>
    RowGap = 59,
    /// <summary>The <c>column-gap</c> property.</summary>
    ColumnGap = 60,
    /// <summary>The <c>cursor</c> property.</summary>
    Cursor = 61,
    /// <summary>The <c>drag</c> property.</summary>
    Drag = 62,
    /// <summary>The <c>tab-index</c> property.</summary>
    TabIndex = 63,
    /// <summary>The <c>scrollbar-margin</c> property.</summary>
    ScrollbarMargin = 64,
    /// <summary>The <c>overscroll-behavior</c> property.</summary>
    OverscrollBehavior = 65,
    /// <summary>The <c>perspective</c> property.</summary>
    Perspective = 66,
    /// <summary>The <c>perspective-origin-x</c> property.</summary>
    PerspectiveOriginX = 67,
    /// <summary>The <c>perspective-origin-y</c> property.</summary>
    PerspectiveOriginY = 68,
    /// <summary>The <c>transform</c> property.</summary>
    Transform = 69,
    /// <summary>The <c>transform-origin-x</c> property.</summary>
    TransformOriginX = 70,
    /// <summary>The <c>transform-origin-y</c> property.</summary>
    TransformOriginY = 71,
    /// <summary>The <c>transform-origin-z</c> property.</summary>
    TransformOriginZ = 72,
    /// <summary>The <c>transition</c> property.</summary>
    Transition = 73,
    /// <summary>The <c>animation</c> property.</summary>
    Animation = 74,
    /// <summary>The <c>opacity</c> property.</summary>
    Opacity = 75,
    /// <summary>The <c>pointer-events</c> property.</summary>
    PointerEvents = 76,
    /// <summary>The <c>focus</c> property.</summary>
    Focus = 77,
    /// <summary>The <c>decorator</c> property.</summary>
    Decorator = 78,
    /// <summary>The <c>mask-image</c> property.</summary>
    MaskImage = 79,
    /// <summary>The <c>font-effect</c> property.</summary>
    FontEffect = 80,
    /// <summary>The <c>filter</c> property.</summary>
    Filter = 81,
    /// <summary>The <c>backdrop-filter</c> property.</summary>
    BackdropFilter = 82,
    /// <summary>The <c>box-shadow</c> property.</summary>
    BoxShadow = 83,
    /// <summary>The <c>fill-image</c> property.</summary>
    FillImage = 84,
    /// <summary>The <c>align-content</c> property.</summary>
    AlignContent = 85,
    /// <summary>The <c>align-items</c> property.</summary>
    AlignItems = 86,
    /// <summary>The <c>align-self</c> property.</summary>
    AlignSelf = 87,
    /// <summary>The <c>flex-basis</c> property.</summary>
    FlexBasis = 88,
    /// <summary>The <c>flex-direction</c> property.</summary>
    FlexDirection = 89,
    /// <summary>The <c>flex-grow</c> property.</summary>
    FlexGrow = 90,
    /// <summary>The <c>flex-shrink</c> property.</summary>
    FlexShrink = 91,
    /// <summary>The <c>flex-wrap</c> property.</summary>
    FlexWrap = 92,
    /// <summary>The <c>justify-content</c> property.</summary>
    JustifyContent = 93,
    /// <summary>The <c>nav-up</c> property.</summary>
    NavUp = 94,
    /// <summary>The <c>nav-right</c> property.</summary>
    NavRight = 95,
    /// <summary>The <c>nav-down</c> property.</summary>
    NavDown = 96,
    /// <summary>The <c>nav-left</c> property.</summary>
    NavLeft = 97,
    /// <summary>The <c>-rmlui-language</c> property.</summary>
    Language = 98,
    /// <summary>The <c>-rmlui-direction</c> property.</summary>
    Direction = 99,
}

/// <summary>Identifies a built-in RmlUi 6.3 shorthand by its native byte value.</summary>
public enum RmlShorthandId : byte
{
    /// <summary>No recognized identifier.</summary>
    Invalid = 0,
    /// <summary>The <c>margin</c> shorthand.</summary>
    Margin = 1,
    /// <summary>The <c>padding</c> shorthand.</summary>
    Padding = 2,
    /// <summary>The <c>border-width</c> shorthand.</summary>
    BorderWidth = 3,
    /// <summary>The <c>border-color</c> shorthand.</summary>
    BorderColor = 4,
    /// <summary>The <c>border-top</c> shorthand.</summary>
    BorderTop = 5,
    /// <summary>The <c>border-right</c> shorthand.</summary>
    BorderRight = 6,
    /// <summary>The <c>border-bottom</c> shorthand.</summary>
    BorderBottom = 7,
    /// <summary>The <c>border-left</c> shorthand.</summary>
    BorderLeft = 8,
    /// <summary>The <c>border</c> shorthand.</summary>
    Border = 9,
    /// <summary>The <c>border-radius</c> shorthand.</summary>
    BorderRadius = 10,
    /// <summary>The <c>inset</c> shorthand.</summary>
    Inset = 11,
    /// <summary>The <c>overflow</c> shorthand.</summary>
    Overflow = 12,
    /// <summary>The <c>background</c> shorthand.</summary>
    Background = 13,
    /// <summary>The <c>font</c> shorthand.</summary>
    Font = 14,
    /// <summary>The <c>gap</c> shorthand.</summary>
    Gap = 15,
    /// <summary>The <c>perspective-origin</c> shorthand.</summary>
    PerspectiveOrigin = 16,
    /// <summary>The <c>transform-origin</c> shorthand.</summary>
    TransformOrigin = 17,
    /// <summary>The <c>flex</c> shorthand.</summary>
    Flex = 18,
    /// <summary>The <c>flex-flow</c> shorthand.</summary>
    FlexFlow = 19,
    /// <summary>The <c>nav</c> shorthand.</summary>
    Nav = 20,
}
