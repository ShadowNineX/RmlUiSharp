using System.Text;

namespace RmlUiSharp.Tests;

public sealed class StringUtilitiesTests
{
    [Fact]
    public void EntityTransformsUseRmlRulesWithoutAnEngine()
    {
        const string text = "é 🚀 <tag key=\"'\">&";
        const string encoded = "é 🚀 &lt;tag key=&quot;'&quot;&gt;&amp;";
        Assert.Equal(encoded, RmlStringUtilities.EncodeRml(text));
        Assert.Equal(text, RmlStringUtilities.DecodeRml(encoded));
        Assert.Equal("🚀 🚀 &lt; &nbsp; &#0; &unknown; &#x &&",
            RmlStringUtilities.DecodeRml("&#128640; &#x1F680; &amp;lt; &nbsp; &#0; &unknown; &#x &&"));
        Assert.Equal("&l", RmlStringUtilities.DecodeRml("&l"));
        Assert.Equal(string.Empty, RmlStringUtilities.DecodeRml(string.Empty));
        Assert.Throws<RmlException>(() => RmlStringUtilities.DecodeRml("&#xD800;"));
        Assert.Throws<RmlException>(() => RmlStringUtilities.DecodeRml("&#1114112;"));
        Assert.Throws<ArgumentException>(() => RmlStringUtilities.EncodeRml("a\0b"));
    }

    [Fact]
    public void ExpandAppliesNativeDefaultAndNestedQuoting()
    {
        const string normal = """ a, "b,c",,'é,🚀', "escaped\"quote", """;
        Assert.Equal(["a", "b,c", "", "é,🚀", """escaped\"quote"""], RmlStringUtilities.ExpandString(normal));
        Assert.Equal(["a", "b,c", "é,🚀", """escaped\"quote"""], RmlStringUtilities.ExpandString(normal, ignoreRepeatedDelimiters: true));
        Assert.Equal(["x(a,(b,c))", "", """y\,z""", "end"],
            RmlStringUtilities.ExpandString(""" x(a,(b,c)),,y\,z,end, """, ',', '(', ')'));
        Assert.Empty(RmlStringUtilities.ExpandString(" \t\r\n "));
        Assert.Equal(["\u00a0value\u00a0"], RmlStringUtilities.ExpandString("\u00a0value\u00a0"));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlStringUtilities.ExpandString("a,b", 'é'));
        Assert.Throws<ArgumentException>(() => RmlStringUtilities.ExpandString("a\0b"));
    }

    [Fact]
    public void JoinUsesASeparateValueForEachItemAndSupportsConcatenation()
    {
        string?[] values = ["one", "", null, "🚀"];
        Assert.Equal("one|||🚀", RmlStringUtilities.JoinString(values, '|'));
        Assert.Equal("one🚀", RmlStringUtilities.JoinString(values, '\0'));
        Assert.Equal(string.Empty, RmlStringUtilities.JoinString([]));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlStringUtilities.JoinString(values, 'é'));
    }

    [Fact]
    public void WhitespaceUsesOnlyTheFourRmlUiAsciiCharacters()
    {
        foreach (char character in " \t\r\n")
            Assert.True(RmlStringUtilities.IsWhitespace(character));
        foreach (char character in "\0\v\f\u00a0\u2003x")
            Assert.False(RmlStringUtilities.IsWhitespace(character));
    }

    [Fact]
    public void StripWhitespacePreservesUnicodeInteriorWhitespaceAndEmbeddedNul()
    {
        const string text = " \t\r\n\u00a0\v\0é 🚀\t\0\f\u2003\n\r\t ";
        const string expected = "\u00a0\v\0é 🚀\t\0\f\u2003";
        string surrounded = "[" + text + "]";

        Assert.Equal(expected, RmlStringUtilities.StripWhitespace(text));
        Assert.Equal(expected, RmlStringUtilities.StripWhitespace(surrounded.AsSpan(1, text.Length)));
        Assert.Equal("\0\tx\0", RmlStringUtilities.StripWhitespace(" \0\tx\0 ".AsSpan()));
    }

    [Fact]
    public void StripWhitespaceHandlesEmptyAndAllWhitespaceInputs()
    {
        Assert.Empty(RmlStringUtilities.StripWhitespace(string.Empty));
        Assert.Empty(RmlStringUtilities.StripWhitespace(ReadOnlySpan<char>.Empty));
        Assert.Empty(RmlStringUtilities.StripWhitespace(" \t\r\n"));
        Assert.Empty(RmlStringUtilities.StripWhitespace(" \t\r\n".AsSpan()));
        Assert.Equal("payload", RmlStringUtilities.StripWhitespace("payload"));
        Assert.Throws<ArgumentNullException>("text", () => RmlStringUtilities.StripWhitespace((string)null!));
    }

    [Fact]
    public void Utf8ScalarCountMatchesNativeOffsetsAcrossEveryEncodingWidth()
    {
        const string text = "\0\u007f\u0080\u07ff\u0800\ud7ff\ue000\uffff\U00010000\U0010ffffe\u0301👩‍🚀";
        int[] boundaries = [0, 1, 2, 4, 6, 9, 12, 15, 18, 22, 26, 27, 29, 33, 36, 40];
        byte[] buffer = new byte[boundaries[^1] + 2];
        buffer[0] = 0xff;
        buffer[^1] = 0x80;
        Assert.Equal(boundaries[^1], Encoding.UTF8.GetBytes(text, buffer.AsSpan(1, boundaries[^1])));

        for (int scalar = 0; scalar < boundaries.Length; scalar++)
        {
            int byteLength = boundaries[scalar];
            Assert.True(RmlStringUtilities.TryGetUtf8ScalarCount(buffer.AsSpan(1, byteLength), out int count));
            Assert.Equal(scalar, count);
            Assert.Equal(RmlStringUtilities.GetUnicodeScalarOffset(text, byteLength), count);
        }
    }

    [Fact]
    public void Utf8ScalarCountRejectsInvalidSequencesAndClearsPartialCounts()
    {
        byte[][] invalid =
        [
            [0x80],                         // Stray continuation.
            [0xc2, 0x41],                   // Invalid continuation after a lead byte.
            [0xc0, 0x80],                   // Overlong encoding of U+0000.
            [0xed, 0xa0, 0x80],             // UTF-16 surrogate.
            [0xf4, 0x90, 0x80, 0x80],       // Above U+10FFFF.
            [0x61, 0xf0, 0x9f, 0x9a]        // Valid ASCII followed by a truncated scalar.
        ];
        foreach (byte[] bytes in invalid)
        {
            Assert.False(RmlStringUtilities.TryGetUtf8ScalarCount(bytes, out int count));
            Assert.Equal(0, count);
        }
    }

    [Fact]
    public void OffsetConversionsUseUnicodeScalarsAndRejectPartialCodePoints()
    {
        const string text = "aé🚀e\u0301\0";
        int[] boundaries = [0, 1, 3, 7, 8, 10, 11];
        for (int scalar = 0; scalar < boundaries.Length; scalar++)
        {
            Assert.Equal(boundaries[scalar], RmlStringUtilities.GetUtf8ByteOffset(text, scalar));
            Assert.Equal(scalar, RmlStringUtilities.GetUnicodeScalarOffset(text, boundaries[scalar]));
        }

        Assert.Equal(0, RmlStringUtilities.GetUtf8ByteOffset("", 0));
        Assert.Equal(0, RmlStringUtilities.GetUnicodeScalarOffset("", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlStringUtilities.GetUnicodeScalarOffset(text, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlStringUtilities.GetUnicodeScalarOffset(text, 6));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlStringUtilities.GetUnicodeScalarOffset(text, 12));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlStringUtilities.GetUtf8ByteOffset(text, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlStringUtilities.GetUtf8ByteOffset(text, 7));
        Assert.Throws<EncoderFallbackException>(() => RmlStringUtilities.GetUtf8ByteOffset("\ud800", 0));
        Assert.Throws<EncoderFallbackException>(() => RmlStringUtilities.GetUnicodeScalarOffset("\udc00", 0));
    }

    [Fact]
    public void AsciiCaseAndComparisonMatchNativeByteRules()
    {
        const string input = "AZaz_éÉ Kİß 🚀\0x";
        const string upper = "AZAZ_éÉ Kİß 🚀\0X";
        const string lower = "azaz_éÉ Kİß 🚀\0x";
        Assert.Equal(upper, RmlStringUtilities.ToUpperAscii(input));
        Assert.Equal(lower, RmlStringUtilities.ToLowerAscii(input));
        Assert.Equal("", RmlStringUtilities.ToUpperAscii(""));
        Assert.Equal("", RmlStringUtilities.ToLowerAscii(""));
        Assert.True(RmlStringUtilities.EqualsAsciiIgnoreCase(upper, lower));
        Assert.True(RmlStringUtilities.EqualsAsciiIgnoreCase("", ""));
        Assert.False(RmlStringUtilities.EqualsAsciiIgnoreCase("x\0", "x"));
        Assert.False(RmlStringUtilities.EqualsAsciiIgnoreCase("é", "É"));
        Assert.False(RmlStringUtilities.EqualsAsciiIgnoreCase("ß", "SS"));
        Assert.False(RmlStringUtilities.EqualsAsciiIgnoreCase("é", "e\u0301"));
    }

    [Theory]
    [InlineData("100.000", "100")]
    [InlineData("1.02000", "1.02")]
    [InlineData("10.", "10")]
    [InlineData("+0.00", "+0")]
    [InlineData("-.000", "-")]
    [InlineData(".000", "")]
    [InlineData(".500", ".5")]
    [InlineData("-0.01", "-0.01")]
    public void DecimalTrimmingPreservesTheNativeSuffixRules(string input, string expected) =>
        Assert.Equal(expected, RmlStringUtilities.TrimTrailingDotZeros(input));

    [Theory]
    [InlineData("")]
    [InlineData("10")]
    [InlineData("-.*")]
    [InlineData(".")]
    [InlineData("1.2.0")]
    [InlineData("1.000e2")]
    [InlineData(" 1.0")]
    [InlineData("１２.０")]
    [InlineData("1.0\0")]
    public void DecimalTrimmingRejectsInputOutsideTheNativeContract(string input) =>
        Assert.Throws<ArgumentException>("text", () => RmlStringUtilities.TrimTrailingDotZeros(input));

    [Fact]
    public void Utf8SeekSnapsInteriorOffsetsAndPreservesBothEnds()
    {
        const string text = "aé🚀\0e\u0301";
        int[] backward = [0, 1, 1, 3, 3, 3, 3, 7, 8, 9, 9, 11];
        int[] forward = [0, 1, 3, 3, 7, 7, 7, 7, 8, 9, 11, 11];
        for (int offset = 0; offset < forward.Length; offset++)
        {
            Assert.Equal(backward[offset], RmlStringUtilities.SeekBackwardUtf8(text, offset));
            Assert.Equal(forward[offset], RmlStringUtilities.SeekForwardUtf8(text, offset));
        }

        Assert.Equal(0, RmlStringUtilities.SeekBackwardUtf8("", 0));
        Assert.Equal(0, RmlStringUtilities.SeekForwardUtf8("", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlStringUtilities.SeekBackwardUtf8(text, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlStringUtilities.SeekForwardUtf8(text, 12));
        Assert.Throws<EncoderFallbackException>(() => RmlStringUtilities.SeekBackwardUtf8("\ud800", 0));
        Assert.Throws<EncoderFallbackException>(() => RmlStringUtilities.SeekForwardUtf8("\udc00", 0));
    }
}
