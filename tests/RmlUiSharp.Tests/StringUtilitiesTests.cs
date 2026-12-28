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
}
