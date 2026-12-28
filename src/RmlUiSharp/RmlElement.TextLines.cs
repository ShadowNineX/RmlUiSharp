using System.Numerics;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>One line generated from the source text using RmlUi's native wrapping and font measurement.</summary>
/// <param name="Text">The text to display after native whitespace, escape, and transformation rules.</param>
/// <param name="ConsumedUtf8Bytes">The number of bytes consumed from the source text, including discarded markup or whitespace.</param>
/// <param name="Width">The measured line width in pixels.</param>
/// <param name="ReachedEnd">The completion flag returned by RmlUi. A forced break can be reported even at the last source byte.</param>
public readonly record struct RmlGeneratedTextLine(string Text, int ConsumedUtf8Bytes, float Width, bool ReachedEnd);

/// <summary>An owned snapshot of one line stored on a native text node.</summary>
/// <param name="Text">The contents of the line.</param>
/// <param name="Position">The baseline offset from the first line's origin, in pixels.</param>
/// <param name="Width">The native cached width in pixels, initially zero until rendering generates text geometry.</param>
public readonly record struct RmlTextLine(string Text, Vector2 Position, int Width);

public sealed partial class RmlElement
{
    /// <summary>Gets whether this element is a native text node.</summary>
    public bool IsTextNode => Ui.Check(Native.IsTextNode(Id)) != 0;

    /// <summary>Copies the raw text stored on this text node.</summary>
    /// <returns>The node's own text, before line generation, escape decoding, or whitespace processing.</returns>
    /// <exception cref="RmlException">The node was released or the receiver is a different kind of element.</exception>
    /// <exception cref="ObjectDisposedException">The originating document, context, or session was disposed.</exception>
    public string GetTextNodeText() => Ui.Read(Native.GetTextNodeText(Id));

    /// <summary>Updates the raw text stored on this text node in place.</summary>
    /// <param name="text">The new raw text.</param>
    /// <returns>This text node.</returns>
    /// <exception cref="RmlException">The node was released or the receiver is a different kind of element.</exception>
    /// <exception cref="ObjectDisposedException">The originating document, context, or session was disposed.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="text"/> contains an embedded NUL character.</exception>
    /// <remarks>A change invalidates layout unless <see cref="SuppressTextAutoLayout"/> was called.
    /// Assigning the same text leaves layout alone.</remarks>
    public RmlElement SetTextNodeText(string text)
    {
        if (!IsTextNode) throw new RmlException("The element is not a text node.");
        return SetText(text);
    }

    /// <summary>Generates and measures one line on a text node without changing its stored lines.</summary>
    /// <param name="utf8Offset">The UTF-8 byte offset into the text returned by <see cref="GetTextNodeText"/>, at a Unicode scalar boundary.</param>
    /// <param name="maximumWidth">The maximum available width in pixels, or positive infinity for an unlimited line.</param>
    /// <param name="rightSpacing">Extra width reserved on the last line, in pixels.</param>
    /// <param name="trimLeadingWhitespace">Whether to discard leading whitespace when the node collapses whitespace.</param>
    /// <param name="decodeEscapes">Whether to decode recognized RML escapes such as <c>&amp;amp;</c>.</param>
    /// <param name="allowEmpty">Whether RmlUi can return an empty line if no token fits.</param>
    /// <returns>The generated text, byte consumption, native pixel width, and native completion flag.</returns>
    /// <remarks>Update the context before measuring text to resolve its font and computed style. Add
    /// <see cref="RmlGeneratedTextLine.ConsumedUtf8Bytes"/> to the starting offset to continue from the next source byte.</remarks>
    public RmlGeneratedTextLine GenerateTextLine(int utf8Offset = 0, float maximumWidth = float.PositiveInfinity,
        float rightSpacing = 0, bool trimLeadingWhitespace = true, bool decodeEscapes = true, bool allowEmpty = false)
    {
        if (utf8Offset < 0) throw new ArgumentOutOfRangeException(nameof(utf8Offset));
        if (!(maximumWidth >= 0)) throw new ArgumentOutOfRangeException(nameof(maximumWidth));
        if (!float.IsFinite(rightSpacing)) throw new ArgumentOutOfRangeException(nameof(rightSpacing));
        const byte trimPrefix = 1, decode = 2, empty = 4;
        byte flags = (byte)((trimLeadingWhitespace ? trimPrefix : 0) | (decodeEscapes ? decode : 0) | (allowEmpty ? empty : 0));
        return Callbacks.GenerateElementTextLine(Ui, Id, utf8Offset, maximumWidth, rightSpacing, flags);
    }

    /// <summary>Removes the stored lines from a text node and invalidates their render geometry.</summary>
    /// <returns>This text node.</returns>
    public RmlElement ClearTextLines()
    {
        Ui.Check(Native.ClearTextLines(Id));
        return this;
    }

    /// <summary>Adds a stored line to a text node for rendering.</summary>
    /// <param name="text">The line contents.</param>
    /// <param name="position">The baseline offset from the first line's origin, in pixels. Each coordinate must be within ±16,777,216.</param>
    /// <returns>This text node.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A baseline coordinate is non-finite or outside the supported range.</exception>
    /// <remarks>Adding a line leaves the node's raw text unchanged. Automatic layout can replace stored lines.</remarks>
    public RmlElement AddTextLine(string text, Vector2 position)
    {
        // Keep whole-pixel precision for the local offset and leave room for integer render bounds.
        const float maximumOffset = 16_777_216;
        if (!(MathF.Abs(position.X) <= maximumOffset && MathF.Abs(position.Y) <= maximumOffset))
            throw new ArgumentOutOfRangeException(nameof(position), position, "Text line coordinates must be within ±16,777,216 pixels.");
        Ui.Check(Native.AddTextLine(Id, RmlUi.Text(text), position.X, position.Y));
        return this;
    }

    /// <summary>Prevents future changes to the node's raw text from invalidating document layout.</summary>
    /// <returns>This text node.</returns>
    /// <remarks>The suppression lasts for this text node's lifetime. Layout triggered by other changes can still replace stored lines.</remarks>
    public RmlElement SuppressTextAutoLayout()
    {
        Ui.Check(Native.SuppressTextAutoLayout(Id));
        return this;
    }

    /// <summary>Copies the text node's stored lines in native layout order.</summary>
    /// <returns>A read-only snapshot that remains valid after the node is changed or released.</returns>
    public IReadOnlyList<RmlTextLine> GetTextLines() => Callbacks.ElementTextLinesSnapshot(Ui, Id);
}
