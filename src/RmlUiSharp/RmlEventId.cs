namespace RmlUiSharp;

/// <summary>Built-in RmlUi event identifiers for dispatch and subscriptions.</summary>
/// <seealso cref="RmlUi.RegisterEventType"/>
public static class RmlEventId
{
    // Keep these values aligned with Rml::EventId in upstream Include/RmlUi/Core/ID.h.
    /// <summary>The <c>mousedown</c> event.</summary>
    public const int MouseDown = 1;
    /// <summary>The <c>mousescroll</c> event.</summary>
    public const int MouseScroll = 2;
    /// <summary>The <c>mouseover</c> event.</summary>
    public const int MouseOver = 3;
    /// <summary>The <c>mouseout</c> event.</summary>
    public const int MouseOut = 4;
    /// <summary>The <c>focus</c> event.</summary>
    public const int Focus = 5;
    /// <summary>The <c>blur</c> event.</summary>
    public const int Blur = 6;
    /// <summary>The <c>keydown</c> event.</summary>
    public const int KeyDown = 7;
    /// <summary>The <c>keyup</c> event.</summary>
    public const int KeyUp = 8;
    /// <summary>The <c>textinput</c> event.</summary>
    public const int TextInput = 9;
    /// <summary>The <c>mouseup</c> event.</summary>
    public const int MouseUp = 10;
    /// <summary>The <c>click</c> event.</summary>
    public const int Click = 11;
    /// <summary>The <c>dblclick</c> event.</summary>
    public const int DoubleClick = 12;
    /// <summary>The <c>load</c> event.</summary>
    public const int Load = 13;
    /// <summary>The <c>unload</c> event.</summary>
    public const int Unload = 14;
    /// <summary>The <c>show</c> event.</summary>
    public const int Show = 15;
    /// <summary>The <c>hide</c> event.</summary>
    public const int Hide = 16;
    /// <summary>The <c>mousemove</c> event.</summary>
    public const int MouseMove = 17;
    /// <summary>The <c>dragmove</c> event.</summary>
    public const int DragMove = 18;
    /// <summary>The <c>drag</c> event.</summary>
    public const int Drag = 19;
    /// <summary>The <c>dragstart</c> event.</summary>
    public const int DragStart = 20;
    /// <summary>The <c>dragover</c> event.</summary>
    public const int DragOver = 21;
    /// <summary>The <c>dragdrop</c> event.</summary>
    public const int DragDrop = 22;
    /// <summary>The <c>dragout</c> event.</summary>
    public const int DragOut = 23;
    /// <summary>The <c>dragend</c> event.</summary>
    public const int DragEnd = 24;
    /// <summary>The <c>handledrag</c> event.</summary>
    public const int HandleDrag = 25;
    /// <summary>The <c>resize</c> event.</summary>
    public const int Resize = 26;
    /// <summary>The <c>scroll</c> event.</summary>
    public const int Scroll = 27;
    /// <summary>The <c>animationend</c> event.</summary>
    public const int AnimationEnd = 28;
    /// <summary>The <c>transitionend</c> event.</summary>
    public const int TransitionEnd = 29;
    /// <summary>The <c>change</c> event.</summary>
    public const int Change = 30;
    /// <summary>The <c>submit</c> event.</summary>
    public const int Submit = 31;
    /// <summary>The <c>tabchange</c> event.</summary>
    public const int TabChange = 32;
}
