namespace RmlUiSharp;

/// <summary>Identifies the parent content edges used to position a manually laid-out element.</summary>
[Flags]
public enum RmlPositionAnchor
{
    /// <summary>Use the top and left edges, the native defaults.</summary>
    None = 0,
    /// <summary>Measure the vertical offset from the top edge.</summary>
    Top = 1,
    /// <summary>Measure the vertical offset from the bottom edge.</summary>
    Bottom = 2,
    /// <summary>Measure the horizontal offset from the left edge.</summary>
    Left = 4,
    /// <summary>Measure the horizontal offset from the right edge.</summary>
    Right = 8,
    /// <summary>Measure from the top-left corner.</summary>
    TopLeft = Top | Left,
    /// <summary>Measure from the top-right corner.</summary>
    TopRight = Top | Right,
    /// <summary>Measure from the bottom-left corner.</summary>
    BottomLeft = Bottom | Left,
    /// <summary>Measure from the bottom-right corner.</summary>
    BottomRight = Bottom | Right,
}
