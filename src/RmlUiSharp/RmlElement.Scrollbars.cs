using RmlUiSharp.Interop;
using ActionKind = RmlUiSharp.Interop.Native.ScrollbarActionKind;

namespace RmlUiSharp;

/// <summary>Identifies one of an element's two native scrollbar widgets.</summary>
public enum RmlScrollbarOrientation
{
    /// <summary>The bar that controls vertical scrolling.</summary>
    Vertical,
    /// <summary>The bar that controls horizontal scrolling.</summary>
    Horizontal
}

/// <summary>Layout snapshot of an existing native scrollbar, including a retained hidden widget.</summary>
/// <param name="Bounds">Absolute position and offset dimensions in pixels at the time of the query.</param>
/// <param name="Size">Width of a vertical bar or height of a horizontal bar, including margins. Zero when disabled.</param>
public readonly record struct RmlScrollbar(RmlBounds Bounds, float Size);

public sealed partial class RmlElement
{
    /// <summary>Reads the scrollbar's current layout, or returns null if the widget has never been created.</summary>
    /// <remarks>The element owns its non-DOM widgets. A snapshot remains readable after the element is released.</remarks>
    public RmlScrollbar? GetScrollbar(RmlScrollbarOrientation orientation)
    {
        ValidateOrientation(orientation);
        var exists = Ui.Check(Native.ScrollbarSnapshot(Id, orientation, true, out var bounds, out var size));
        return exists == 0 ? null : new(bounds, size);
    }

    /// <summary>Gets scrollbar thickness in pixels, or zero when absent or disabled.</summary>
    public float GetScrollbarSize(RmlScrollbarOrientation orientation)
    {
        ValidateOrientation(orientation);
        Ui.Check(Native.ScrollbarSnapshot(Id, orientation, false, out _, out var size));
        return size;
    }

    /// <summary>Creates or shows a scrollbar and sizes it using the host element's computed width.</summary>
    /// <param name="orientation">Bar to enable.</param>
    /// <param name="elementWidth">Nonnegative reference width in pixels for percentage properties.</param>
    /// <remarks>A subsequent layout can change visibility according to the element's overflow style.</remarks>
    public RmlElement EnableScrollbar(RmlScrollbarOrientation orientation, float elementWidth)
    {
        ValidateOrientation(orientation);
        if (!float.IsFinite(elementWidth) || elementWidth < 0) throw new ArgumentOutOfRangeException(nameof(elementWidth));
        return Changed(Native.ScrollbarAction(Id, ActionKind.Enable, orientation, elementWidth));
    }

    /// <summary>Hides the specified scrollbar while keeping its native widget available for reuse.</summary>
    public RmlElement DisableScrollbar(RmlScrollbarOrientation orientation)
    {
        ValidateOrientation(orientation);
        return Changed(Native.ScrollbarAction(Id, ActionKind.Disable, orientation));
    }

    /// <summary>Synchronizes one scrollbar thumb with the element's current scroll offset.</summary>
    public RmlElement UpdateScrollbar(RmlScrollbarOrientation orientation)
    {
        ValidateOrientation(orientation);
        return Changed(Native.ScrollbarAction(Id, ActionKind.Position, orientation));
    }

    /// <summary>Formats enabled scrollbars and their corner against the host's current box.</summary>
    public RmlElement FormatScrollbars() => Changed(Native.ScrollbarAction(Id, ActionKind.Format));

    /// <summary>Refreshes computed properties on the native bars and corner.</summary>
    public RmlElement UpdateScrollbarProperties() => Changed(Native.ScrollbarAction(Id, ActionKind.Properties));

    /// <summary>Advances the increment and decrement arrow repeat timers using the session clock.</summary>
    public RmlElement UpdateScrollbarArrows() => Changed(Native.ScrollbarAction(Id, ActionKind.Arrows));

    private static void ValidateOrientation(RmlScrollbarOrientation orientation)
    {
        if (!Enum.IsDefined(orientation)) throw new ArgumentOutOfRangeException(nameof(orientation));
    }
}
