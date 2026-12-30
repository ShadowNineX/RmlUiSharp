using System.Buffers;
using System.Text;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Works with RmlUi's markup entities, quoted lists, ASCII text rules, and UTF-8 scalar positions.</summary>
/// <remarks>These operations can be used without opening a UI session.</remarks>
public static class RmlStringUtilities
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    // Native operation tags shared with StringTransform in string_utilities.hpp.
    private enum TextTransform : byte { LowerAscii, UpperAscii, TrimTrailingDotZeros }

    /// <summary>Escapes less-than, greater-than, ampersand, and double quote for RML.</summary>
    /// <param name="text">Unicode text without embedded NUL characters.</param>
    /// <returns>The escaped RML text.</returns>
    public static string EncodeRml(string text) => TransformEntities(text, false);

    /// <summary>Decodes RmlUi's named entities and numeric Unicode entities in one pass.</summary>
    /// <param name="text">RML text without embedded NUL characters.</param>
    /// <returns>The decoded text. Unrecognized or incomplete entities remain literal.</returns>
    /// <exception cref="RmlException">A recognized numeric entity lies outside the Unicode scalar range.</exception>
    public static string DecodeRml(string text) => TransformEntities(text, true);

    /// <summary>Splits and trims a list using RmlUi's single- and double-quote rules.</summary>
    /// <param name="text">Unicode text without embedded NUL characters.</param>
    /// <param name="delimiter">A nonzero ASCII delimiter.</param>
    /// <param name="ignoreRepeatedDelimiters">Whether to omit empty values between delimiters.</param>
    /// <returns>Read-only tokens in source order. A trailing delimiter does not add a final token.</returns>
    public static IReadOnlyList<string> ExpandString(string text, char delimiter = ',', bool ignoreRepeatedDelimiters = false) =>
        Callbacks.ExpandString(StrictUtf8.GetBytes(RmlUi.Text(text)), Ascii(delimiter), 0, 0, ignoreRepeatedDelimiters);

    /// <summary>Splits and trims a list with RmlUi's nested quote rules, preserving the quote characters.</summary>
    /// <param name="text">Unicode text without embedded NUL characters.</param>
    /// <param name="delimiter">A nonzero ASCII delimiter.</param>
    /// <param name="quote">A nonzero ASCII opening quote.</param>
    /// <param name="unquote">A nonzero ASCII closing quote.</param>
    /// <param name="ignoreRepeatedDelimiters">Whether to omit empty values between delimiters.</param>
    /// <returns>Read-only tokens in source order. A trailing delimiter does not add a final token.</returns>
    public static IReadOnlyList<string> ExpandString(string text, char delimiter, char quote, char unquote, bool ignoreRepeatedDelimiters = false) =>
        Callbacks.ExpandString(StrictUtf8.GetBytes(RmlUi.Text(text)), Ascii(delimiter), Ascii(quote), Ascii(unquote), ignoreRepeatedDelimiters);

    /// <summary>Joins values with RmlUi's delimiter rules. A NUL delimiter concatenates directly.</summary>
    /// <param name="values">The values in output order. Null items count as empty values.</param>
    /// <param name="delimiter">An ASCII delimiter, or NUL for no separator.</param>
    /// <returns>The joined values without quoting or escaping.</returns>
    public static string JoinString(IEnumerable<string?> values, char delimiter = ',')
    {
        ArgumentNullException.ThrowIfNull(values);
        if (delimiter == '\0') return string.Concat(values);
        return string.Join((char)Ascii(delimiter), values);
    }

    /// <summary>Checks whether a character is a space, tab, carriage return, or line feed.</summary>
    public static bool IsWhitespace(char value) => value is ' ' or '\t' or '\r' or '\n';

    /// <summary>Removes leading and trailing RmlUi whitespace from a string.</summary>
    /// <remarks>Only the characters recognized by <see cref="IsWhitespace"/> are removed.</remarks>
    public static string StripWhitespace(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var trimmed = TrimWhitespace(text);
        return trimmed.Length == text.Length ? text : trimmed.ToString();
    }

    /// <summary>Removes leading and trailing RmlUi whitespace from a character span.</summary>
    /// <returns>A string containing the remaining text.</returns>
    public static string StripWhitespace(ReadOnlySpan<char> text) => TrimWhitespace(text).ToString();

    /// <summary>Counts Unicode scalars in a UTF-8 byte span without decoding it to a string.</summary>
    /// <param name="utf8">The bytes to count. Embedded zero bytes are counted as U+0000.</param>
    /// <param name="scalarCount">The number of scalars on success, or zero when the bytes are invalid.</param>
    /// <returns>Whether the entire span is well-formed UTF-8.</returns>
    public static bool TryGetUtf8ScalarCount(ReadOnlySpan<byte> utf8, out int scalarCount)
    {
        int count = 0;
        while (!utf8.IsEmpty)
        {
            if (Rune.DecodeFromUtf8(utf8, out _, out int bytesConsumed) != OperationStatus.Done)
            {
                scalarCount = 0;
                return false;
            }
            utf8 = utf8[bytesConsumed..];
            count++;
        }
        scalarCount = count;
        return true;
    }

    /// <summary>Gets the UTF-8 byte offset of a Unicode scalar boundary in text.</summary>
    /// <param name="text">Well-formed Unicode text.</param>
    /// <param name="scalarOffset">The number of Unicode scalars before the desired boundary. The end boundary is valid.</param>
    /// <returns>The number of UTF-8 bytes before that boundary.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The scalar offset is negative or past the end.</exception>
    /// <exception cref="EncoderFallbackException">The text contains an unpaired UTF-16 surrogate.</exception>
    public static int GetUtf8ByteOffset(string text, int scalarOffset) =>
        ConvertOffset(text, scalarOffset, true, nameof(scalarOffset));

    /// <summary>Gets the Unicode scalar offset corresponding to a UTF-8 byte boundary in text.</summary>
    /// <param name="text">Well-formed Unicode text.</param>
    /// <param name="utf8ByteOffset">The number of UTF-8 bytes before a scalar boundary. The end boundary is valid.</param>
    /// <returns>The number of Unicode scalars before that boundary.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The byte offset is outside the text or splits a scalar.</exception>
    /// <exception cref="EncoderFallbackException">The text contains an unpaired UTF-16 surrogate.</exception>
    public static int GetUnicodeScalarOffset(string text, int utf8ByteOffset) =>
        ConvertOffset(text, utf8ByteOffset, false, nameof(utf8ByteOffset));

    /// <summary>Converts ASCII letters to lowercase, leaving other Unicode scalars unchanged.</summary>
    /// <param name="text">Well-formed Unicode text.</param>
    /// <returns>The text with its ASCII letters lowercased.</returns>
    public static string ToLowerAscii(string text) => TransformString(text, TextTransform.LowerAscii);

    /// <summary>Converts ASCII letters to uppercase, leaving other Unicode scalars unchanged.</summary>
    /// <param name="text">Well-formed Unicode text.</param>
    /// <returns>The text with its ASCII letters uppercased.</returns>
    public static string ToUpperAscii(string text) => TransformString(text, TextTransform.UpperAscii);

    /// <summary>Compares Unicode text using RmlUi's ASCII-only case folding.</summary>
    /// <param name="first">The first well-formed Unicode string.</param>
    /// <param name="second">The second well-formed Unicode string.</param>
    /// <returns>Whether both strings are equal after folding ASCII letters. Non-ASCII scalars must match exactly.</returns>
    public static bool EqualsAsciiIgnoreCase(string first, string second)
    {
        byte[] left = StrictUtf8.GetBytes(first);
        byte[] right = StrictUtf8.GetBytes(second);
        var result = Native.CompareAsciiIgnoreCase(left, (nuint)left.Length, right, (nuint)right.Length);
        if (result < 0) throw new RmlException(Native.ReadOutput());
        return result != 0;
    }

    /// <summary>Removes trailing fractional zeros and the decimal point if no fractional digits remain.</summary>
    /// <param name="text">Decimal text using ASCII digits, one dot, and an optional leading sign.</param>
    /// <returns>The remaining text. All-zero fractions with no integer digits can leave only the sign or an empty string.</returns>
    /// <exception cref="ArgumentException">The text has no dot or does not represent a fixed-point decimal.</exception>
    public static string TrimTrailingDotZeros(string text) => TransformString(text, TextTransform.TrimTrailingDotZeros);

    /// <summary>Moves a UTF-8 byte position forward to the next scalar boundary if it is inside a scalar.</summary>
    /// <param name="text">Well-formed Unicode text.</param>
    /// <param name="utf8ByteOffset">An offset between zero and the UTF-8 byte length, inclusive.</param>
    /// <returns>The original offset at a boundary, or the boundary after the containing scalar.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is outside the encoded text.</exception>
    public static int SeekForwardUtf8(string text, int utf8ByteOffset) => SeekUtf8(text, utf8ByteOffset, true);

    /// <summary>Moves a UTF-8 byte position backward to the preceding scalar boundary if it is inside a scalar.</summary>
    /// <param name="text">Well-formed Unicode text.</param>
    /// <param name="utf8ByteOffset">An offset between zero and the UTF-8 byte length, inclusive.</param>
    /// <returns>The original offset at a boundary, or the starting offset of the containing scalar.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is outside the encoded text.</exception>
    public static int SeekBackwardUtf8(string text, int utf8ByteOffset) => SeekUtf8(text, utf8ByteOffset, false);

    private static byte Ascii(char value, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(value))] string? parameter = null) =>
        value is > '\0' and <= '\x7f' ? (byte)value : throw new ArgumentOutOfRangeException(parameter, value, "Use a nonzero ASCII character.");

    private static ReadOnlySpan<char> TrimWhitespace(ReadOnlySpan<char> text)
    {
        int start = 0;
        int end = text.Length;
        while (start < end && IsWhitespace(text[start])) start++;
        while (end > start && IsWhitespace(text[end - 1])) end--;
        return text[start..end];
    }

    private static string TransformEntities(string text, bool decode)
    {
        byte[] utf8 = StrictUtf8.GetBytes(RmlUi.Text(text));
        if (Native.TransformEntities(utf8, (nuint)utf8.Length, decode ? (byte)1 : (byte)0) < 0)
            throw new RmlException(Native.ReadOutput());
        return Native.ReadOutput();
    }

    private static int ConvertOffset(string text, int offset, bool scalarToByte, string parameter)
    {
        if (offset < 0) throw new ArgumentOutOfRangeException(parameter);
        byte[] utf8 = StrictUtf8.GetBytes(text);
        var result = Native.ConvertUtf8Offset(utf8, (nuint)utf8.Length, offset, scalarToByte ? (byte)1 : (byte)0);
        if (result == -2) throw new ArgumentOutOfRangeException(parameter, offset, "The offset must be at a Unicode scalar boundary in the text.");
        if (result < 0) throw new RmlException(Native.ReadOutput());
        return checked((int)result);
    }

    private static string TransformString(string text, TextTransform operation)
    {
        byte[] utf8 = StrictUtf8.GetBytes(text);
        var length = Native.TransformString(utf8, (nuint)utf8.Length, (byte)operation);
        if (length == -2) throw new ArgumentException("Expected a fixed-point decimal with a dot.", nameof(text));
        if (length < 0) throw new RmlException(Native.ReadOutput());
        return StrictUtf8.GetString(utf8.AsSpan(0, checked((int)length)));
    }

    private static int SeekUtf8(string text, int utf8ByteOffset, bool forward)
    {
        if (utf8ByteOffset < 0) throw new ArgumentOutOfRangeException(nameof(utf8ByteOffset));
        byte[] utf8 = StrictUtf8.GetBytes(text);
        var result = Native.SeekUtf8Boundary(utf8, (nuint)utf8.Length, utf8ByteOffset, forward ? (byte)1 : (byte)0);
        if (result == -2) throw new ArgumentOutOfRangeException(nameof(utf8ByteOffset));
        if (result < 0) throw new RmlException(Native.ReadOutput());
        return checked((int)result);
    }
}
