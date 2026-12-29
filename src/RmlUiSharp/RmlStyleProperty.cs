using System.Runtime.InteropServices;

namespace RmlUiSharp;

/// <summary>Individual RmlUi property units and masks for groups of units.</summary>
[Flags]
public enum RmlUnit : int
{
    /// <summary>No recognized unit.</summary>
    Unknown = 0,
    /// <summary>A property-specific integer keyword.</summary>
    Keyword = 1 << 0,
    /// <summary>A string value.</summary>
    String = 1 << 1,
    /// <summary>A color value.</summary>
    Color = 1 << 2,
    /// <summary>A two-component ratio.</summary>
    Ratio = 1 << 3,
    /// <summary>A unitless number.</summary>
    Number = 1 << 4,
    /// <summary>A percentage.</summary>
    Percent = 1 << 5,
    /// <summary>Pixels.</summary>
    Px = 1 << 6,
    /// <summary>Density-independent pixels.</summary>
    Dp = 1 << 7,
    /// <summary>Percentage of viewport width.</summary>
    Vw = 1 << 8,
    /// <summary>Percentage of viewport height.</summary>
    Vh = 1 << 9,
    /// <summary>Dots per pixel.</summary>
    X = 1 << 10,
    /// <summary>Relative to the element's font size.</summary>
    Em = 1 << 11,
    /// <summary>Relative to the root font size.</summary>
    Rem = 1 << 12,
    /// <summary>Inches.</summary>
    Inch = 1 << 13,
    /// <summary>Centimeters.</summary>
    Cm = 1 << 14,
    /// <summary>Millimeters.</summary>
    Mm = 1 << 15,
    /// <summary>Points.</summary>
    Pt = 1 << 16,
    /// <summary>Picas.</summary>
    Pc = 1 << 17,
    /// <summary>Degrees.</summary>
    Deg = 1 << 18,
    /// <summary>Radians.</summary>
    Rad = 1 << 19,
    /// <summary>An opaque transform value.</summary>
    Transform = 1 << 20,
    /// <summary>A transition list.</summary>
    Transition = 1 << 21,
    /// <summary>An animation list.</summary>
    Animation = 1 << 22,
    /// <summary>An opaque decorator value.</summary>
    Decorator = 1 << 23,
    /// <summary>An opaque filter value.</summary>
    Filter = 1 << 24,
    /// <summary>An opaque font-effect value.</summary>
    FontEffect = 1 << 25,
    /// <summary>A color-stop list.</summary>
    ColorStopList = 1 << 26,
    /// <summary>A box-shadow list.</summary>
    BoxShadowList = 1 << 27,
    /// <summary>A custom-property expression resolved during style computation.</summary>
    VarExpression = 1 << 28,
    /// <summary>A placeholder for a shorthand resolved during style computation.</summary>
    ShorthandPlaceholder = 1 << 29,
    /// <summary>Physical lengths in inches, centimeters, millimeters, points, or picas.</summary>
    PhysicalLength = Inch | Cm | Mm | Pt | Pc,
    /// <summary>Physical, pixel, viewport, or font-relative lengths.</summary>
    Length = Px | Dp | Vw | Vh | Em | Rem | PhysicalLength,
    /// <summary>Lengths and percentages.</summary>
    LengthOrPercent = Length | Percent,
    /// <summary>Unitless numbers and percentages.</summary>
    NumberOrPercent = Number | Percent,
    /// <summary>Unitless numbers, lengths, and percentages.</summary>
    NumberOrLengthOrPercent = Number | LengthOrPercent,
    /// <summary>Density-independent pixels and physical lengths.</summary>
    DensityScalableLength = Dp | PhysicalLength,
    /// <summary>Angles in degrees or radians.</summary>
    Angle = Deg | Rad,
    /// <summary>All RCSS numeric units, including dots per pixel.</summary>
    Numeric = NumberOrLengthOrPercent | Angle | X
}

/// <summary>Tests the result of combining or intersecting RmlUi unit masks.</summary>
public static class RmlUnitExtensions
{
    /// <summary>Returns whether the mask contains at least one set bit.</summary>
    public static bool Any(this RmlUnit units) => units != RmlUnit.Unknown;
}

/// <summary>RmlUi's computed positioning mode.</summary>
public enum RmlPosition
{
    /// <summary>Normal flow.</summary>
    Static,
    /// <summary>Positioned relative to normal flow.</summary>
    Relative,
    /// <summary>Positioned relative to a containing block.</summary>
    Absolute,
    /// <summary>Fixed positioning.</summary>
    Fixed
}

/// <summary>RmlUi's computed display mode.</summary>
public enum RmlDisplay
{
    /// <summary>Not displayed.</summary>
    None,
    /// <summary>A block box.</summary>
    Block,
    /// <summary>An inline box.</summary>
    Inline,
    /// <summary>An inline block box.</summary>
    InlineBlock,
    /// <summary>A flow root.</summary>
    FlowRoot,
    /// <summary>A flex container.</summary>
    Flex,
    /// <summary>An inline flex container.</summary>
    InlineFlex,
    /// <summary>A table.</summary>
    Table,
    /// <summary>An inline table.</summary>
    InlineTable,
    /// <summary>A table row.</summary>
    TableRow,
    /// <summary>A table row group.</summary>
    TableRowGroup,
    /// <summary>A table column.</summary>
    TableColumn,
    /// <summary>A table column group.</summary>
    TableColumnGroup,
    /// <summary>A table cell.</summary>
    TableCell
}

/// <summary>RmlUi's computed float mode.</summary>
public enum RmlFloat
{
    /// <summary>No float.</summary>
    None,
    /// <summary>Float left.</summary>
    Left,
    /// <summary>Float right.</summary>
    Right
}

/// <summary>A finite number and one numeric unit understood by RmlUi.</summary>
/// <param name="Number">The numeric component.</param>
/// <param name="Unit">A single numeric unit, or <see cref="RmlUnit.Unknown"/>.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlNumericValue(float Number, RmlUnit Unit)
{
    internal void Validate()
    {
        if (!float.IsFinite(Number)) throw new ArgumentOutOfRangeException(nameof(Number));
        if (Unit is not (RmlUnit.Unknown or RmlUnit.Number or RmlUnit.Percent or RmlUnit.Px or RmlUnit.Dp or
            RmlUnit.Vw or RmlUnit.Vh or RmlUnit.X or RmlUnit.Em or RmlUnit.Rem or RmlUnit.Inch or RmlUnit.Cm or
            RmlUnit.Mm or RmlUnit.Pt or RmlUnit.Pc or RmlUnit.Deg or RmlUnit.Rad))
            throw new ArgumentOutOfRangeException(nameof(Unit));
    }
}

/// <summary>Identifies the stylesheet source of a property, when one is available.</summary>
/// <param name="Path">Source path.</param>
/// <param name="LineNumber">Source line number.</param>
/// <param name="RuleName">Name of the source rule.</param>
public sealed record RmlPropertySource(string Path, int LineNumber, string RuleName);

/// <summary>A snapshot of an RmlUi style property and its source metadata.</summary>
/// <param name="Name">Property name.</param>
/// <param name="Text">RmlUi's formatted property value.</param>
/// <param name="Unit">The property's single unit or value type.</param>
/// <param name="Value">An owned scalar, vector, color, transition, animation, or decoration-list snapshot, or null for an opaque value such as a transform.
/// Parsed decorators and filters return ordered read-only lists of <see cref="RmlDecoratorDeclaration"/> or <see cref="RmlFilterDeclaration"/>.</param>
/// <param name="NumericValue">The native numeric value, or the default zero/unknown value for a nonnumeric property.</param>
/// <param name="Specificity">RmlUi's property specificity.</param>
/// <param name="ParserIndex">The property parser index.</param>
/// <param name="Source">Stylesheet source information, or null when unavailable.</param>
public sealed record RmlStyleProperty(string Name, string Text, RmlUnit Unit, object? Value, RmlNumericValue NumericValue,
    int Specificity, int ParserIndex, RmlPropertySource? Source)
{
    /// <summary>Returns the formatted property value.</summary>
    public override string ToString() => Text;
}
