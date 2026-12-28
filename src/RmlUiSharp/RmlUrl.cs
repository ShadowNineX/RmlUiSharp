using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Owned snapshot of the components parsed from an RmlUi resource URL.</summary>
public sealed class RmlUrl
{
    internal static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal RmlUrl(string original, RmlUrlParts parts, Dictionary<string, string> parameters)
    {
        Original = original;
        Protocol = parts.Protocol;
        Login = parts.Login;
        Password = parts.Password;
        Host = parts.Host;
        Path = parts.Path;
        FileName = parts.FileName;
        Extension = parts.Extension;
        PathedFileName = parts.PathedFileName;
        Port = parts.Port;
        Parameters = new ReadOnlyDictionary<string, string>(parameters);
        QueryString = EncodeQuery(parameters);
    }

    /// <summary>Gets the input text, including its original spelling and query.</summary>
    public string Original { get; }
    /// <summary>Gets the parsed protocol. A nonempty relative path uses RmlUi's implicit <c>file</c> protocol.</summary>
    public string Protocol { get; }
    /// <summary>Gets the login or an empty string.</summary>
    public string Login { get; }
    /// <summary>Gets the password or an empty string.</summary>
    public string Password { get; }
    /// <summary>Gets the host or an empty string for a relative resource.</summary>
    public string Host { get; }
    /// <summary>Gets the native port value. An authority with no explicit port uses -1, and a relative URL uses 0.</summary>
    public int Port { get; }
    /// <summary>Gets the normalized directory path, including its trailing slash when present.</summary>
    public string Path { get; }
    /// <summary>Gets the file name without its final extension.</summary>
    public string FileName { get; }
    /// <summary>Gets the final file extension without its leading dot.</summary>
    public string Extension { get; }
    /// <summary>Gets the normalized path, file name, and extension without authority or query components.</summary>
    public string PathedFileName { get; }
    /// <summary>Gets the decoded, case-sensitive query parameters. For repeated keys, RmlUi keeps the last value.</summary>
    public IReadOnlyDictionary<string, string> Parameters { get; }
    /// <summary>Gets a UTF-8 percent-encoded query without the leading question mark, sorted by ordinal key.</summary>
    public string QueryString { get; }

    /// <summary>Copies the components and query parameters into a builder that can outlive the session.</summary>
    /// <returns>A new builder with independent state.</returns>
    public RmlUrlBuilder ToBuilder() => new(this);

    internal static string EncodeQuery(IEnumerable<KeyValuePair<string, string>> parameters) =>
        string.Join("&", parameters.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => $"{EncodeQueryComponent(pair.Key)}={EncodeQueryComponent(pair.Value)}"));

    /// <summary>Percent-encodes a query key or value as UTF-8.</summary>
    /// <param name="value">One unencoded query component.</param>
    /// <returns>Encoded text with spaces represented by <c>%20</c>.</returns>
    /// <exception cref="EncoderFallbackException"><paramref name="value"/> contains invalid UTF-16.</exception>
    public static string EncodeQueryComponent(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        const string hex = "0123456789ABCDEF";
        var encoded = new StringBuilder(value.Length);
        foreach (byte octet in StrictUtf8.GetBytes(value))
        {
            if (IsUnreserved(octet)) encoded.Append((char)octet);
            else encoded.Append('%').Append(hex[octet >> 4]).Append(hex[octet & 15]);
        }
        return encoded.ToString();
    }

    /// <summary>Decodes a query key or value from UTF-8, treating plus signs as spaces.</summary>
    /// <param name="value">One percent-encoded query component.</param>
    /// <param name="decoded">The decoded text, or null if an escape or Unicode sequence is malformed.</param>
    /// <returns>Whether decoding succeeded.</returns>
    public static bool TryDecodeQueryComponent(string value, [NotNullWhen(true)] out string? decoded)
    {
        ArgumentNullException.ThrowIfNull(value);
        decoded = null;
        try
        {
            var bytes = StrictUtf8.GetBytes(value);
            int written = 0;
            for (int read = 0; read < bytes.Length; read++)
            {
                byte octet = bytes[read];
                if (octet == '%')
                {
                    if (bytes.Length - read < 3) return false;
                    int high = HexValue(bytes[read + 1]);
                    int low = HexValue(bytes[read + 2]);
                    if (high < 0 || low < 0) return false;
                    octet = (byte)((high << 4) | low);
                    read += 2;
                }
                else if (octet == '+') octet = (byte)' ';
                bytes[written++] = octet;
            }
            decoded = StrictUtf8.GetString(bytes.AsSpan(0, written));
            return true;
        }
        catch (EncoderFallbackException) { return false; }
        catch (DecoderFallbackException) { return false; }
    }

    private static bool IsUnreserved(byte value) => value is
        >= (byte)'A' and <= (byte)'Z' or >= (byte)'a' and <= (byte)'z' or
        >= (byte)'0' and <= (byte)'9' or (byte)'-' or (byte)'.' or (byte)'_' or (byte)'~';

    private static int HexValue(byte value) => value switch
    {
        >= (byte)'0' and <= (byte)'9' => value - '0',
        >= (byte)'A' and <= (byte)'F' => value - 'A' + 10,
        >= (byte)'a' and <= (byte)'f' => value - 'a' + 10,
        _ => -1
    };
}

internal sealed record RmlUrlParts(string Protocol, string Login, string Password, string Host, string Path,
    string FileName, string Extension, string PathedFileName, int Port);

public sealed partial class RmlUi
{
    /// <summary>Parses an RmlUi resource URL or relative asset path into a snapshot that can outlive the session.</summary>
    /// <param name="value">An RmlUi URL or a slash-separated asset path.</param>
    /// <param name="url">The parsed components, or null when the input is malformed or unsupported.</param>
    /// <returns>Whether RmlUi parsed the input successfully.</returns>
    /// <remarks>Absolute URLs use an authority and may include a nonnegative decimal port. Escape an at sign that appears outside the authority.</remarks>
    public bool TryParseUrl(string value, [NotNullWhen(true)] out RmlUrl? url)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(value);
        url = null;
        if (value.Contains('\0')) return false;
        try { _ = RmlUrl.StrictUtf8.GetByteCount(value); }
        catch (EncoderFallbackException) { return false; }
        url = Callbacks.SnapshotUrl(this, value);
        return url is not null;
    }
}
