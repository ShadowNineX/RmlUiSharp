using System.Text;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Works with RmlUi's markup entities, quoted lists, and UTF-8 scalar positions.</summary>
/// <remarks>These operations can be used without opening a UI session.</remarks>
public static class RmlStringUtilities
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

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

    private static byte Ascii(char value, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(value))] string? parameter = null) =>
        value is > '\0' and <= '\x7f' ? (byte)value : throw new ArgumentOutOfRangeException(parameter, value, "Use a nonzero ASCII character.");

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
}
