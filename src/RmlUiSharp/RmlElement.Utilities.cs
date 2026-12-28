using System.Text;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlElement
{
    /// <summary>Measures text in pixels using this element's current font and shaping settings.</summary>
    /// <param name="text">The text to measure.</param>
    /// <param name="previousCharacter">An optional preceding Unicode character for kerning.</param>
    /// <returns>The font engine's width, or zero when no font face is resolved.</returns>
    public int MeasureText(string text, Rune? previousCharacter = null)
    {
        Ui.Check(Native.ElementMeasureText(Id, RmlUi.Text(text), (uint)(previousCharacter?.Value ?? 0), out var width));
        return width;
    }

    /// <summary>Tries to find the native projected border bounds, including box-shadow ink overflow.</summary>
    /// <param name="bounds">The window-space rectangle in pixels, or zero on failure.</param>
    /// <returns>Whether native RmlUi could project the bounds.</returns>
    /// <remarks>Filter overflow and descendant ink are excluded. Render after an update to prepare changed transforms.</remarks>
    public bool TryGetWindowBounds(out RmlBounds bounds) => ReadWindowBounds(-1, out bounds);

    /// <summary>Tries to find the window-space bounds of a specific layout area after projection.</summary>
    /// <param name="area">The layout area of the main box to project.</param>
    /// <param name="bounds">The window-space rectangle in pixels, or zero on failure.</param>
    /// <returns>Whether native RmlUi could project the bounds.</returns>
    /// <remarks>Render after an update to prepare changed transforms.</remarks>
    public bool TryGetWindowBounds(RmlBoxArea area, out RmlBounds bounds) => ReadWindowBounds((int)CheckedArea(area), out bounds);

    /// <summary>Gets the rectangular region reported by RmlUi's rectangle-only clipping query.</summary>
    /// <param name="forceClipSelf">Include this element's border area even if its content does not normally clip.</param>
    /// <returns>The native rectangle in layout coordinates, or null when no rectangle applies.</returns>
    /// <remarks>Transforms and clip masks are excluded. This query does not change rendering state.</remarks>
    public RmlClip? GetScissorRegion(bool forceClipSelf = false) =>
        Ui.Check(Native.ElementScissorRegion(Id, forceClipSelf, out var region)) != 0 ? region : null;

    private bool ReadWindowBounds(int area, out RmlBounds bounds) => Ui.Check(Native.ElementWindowBounds(Id, area, out bounds)) != 0;
}
