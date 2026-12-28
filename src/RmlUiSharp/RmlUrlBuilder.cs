using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace RmlUiSharp;

/// <summary>Edits and serializes RmlUi resource URLs with owned managed data.</summary>
/// <remarks>Path and authority components use RmlUi's spelling, including vertical bars for Windows drive separators.
/// Query keys and values are supplied as decoded text and encoded during serialization.</remarks>
public sealed class RmlUrlBuilder
{
    private string? _protocol;
    private string _host = "";
    private int? _port;
    private string _login = "";
    private string _password = "";
    private string _path = "";
    private string _fileName = "";
    private string _extension = "";
    private Dictionary<string, string> _parameters = new(StringComparer.Ordinal);

    /// <summary>Creates a builder for a relative resource with no components.</summary>
    public RmlUrlBuilder() { }

    internal RmlUrlBuilder(RmlUrl url)
    {
        // The native snapshot gives a relative path the same protocol as a hostless file URL.
        bool absolute = url.Original.IndexOf(':') >= 0;
        _protocol = absolute ? url.Protocol : null;
        _host = url.Host;
        _port = absolute && url.Port >= 0 ? url.Port : null;
        _login = url.Login;
        _password = url.Password;
        _path = url.Path;
        _fileName = url.FileName;
        _extension = url.Extension;
        _parameters = new(url.Parameters, StringComparer.Ordinal);
    }

    /// <summary>Sets the protocol and switches the builder to an absolute URL.</summary>
    /// <param name="protocol">ASCII scheme name without the colon or slashes.</param>
    /// <returns>This builder.</returns>
    public RmlUrlBuilder WithProtocol(string protocol)
    {
        ArgumentNullException.ThrowIfNull(protocol);
        if (protocol.Length == 0 || !char.IsAsciiLetter(protocol[0]) ||
            protocol.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('+' or '-' or '.')))
            throw new ArgumentException("Expected an ASCII URL protocol name.", nameof(protocol));
        _protocol = protocol;
        return this;
    }

    /// <summary>Sets the host, using the file protocol if the builder was relative.</summary>
    /// <param name="host">Host without a port, or an empty string for a hostless authority.</param>
    /// <returns>This builder.</returns>
    public RmlUrlBuilder WithHost(string host)
    {
        ValidateComponent(host, ":/@?#\\");
        if (host.Any(char.IsWhiteSpace)) throw new ArgumentException("A host cannot contain whitespace.", nameof(host));
        _host = host;
        _protocol ??= "file";
        return this;
    }

    /// <summary>Sets or clears the port on an absolute URL with a host.</summary>
    /// <param name="port">A nonnegative port in RmlUi's integer range, or null to omit it.</param>
    /// <returns>This builder.</returns>
    public RmlUrlBuilder WithPort(int? port)
    {
        if (port < 0) throw new ArgumentOutOfRangeException(nameof(port));
        _port = port;
        return this;
    }

    /// <summary>Sets or clears the authority credentials.</summary>
    /// <param name="login">Login without authority delimiters, or null to clear it.</param>
    /// <param name="password">Optional password without authority delimiters.</param>
    /// <returns>This builder.</returns>
    public RmlUrlBuilder WithCredentials(string? login, string? password = null)
    {
        login ??= "";
        password ??= "";
        ValidateComponent(login, ":/@?#\\");
        ValidateComponent(password, "/@?#\\");
        if (login.Length == 0 && password.Length != 0)
            throw new ArgumentException("A password requires a login.", nameof(password));
        _login = login;
        _password = password;
        return this;
    }

    /// <summary>Switches to a relative resource by clearing the protocol and authority components.</summary>
    /// <returns>This builder.</returns>
    public RmlUrlBuilder AsRelative()
    {
        _protocol = null;
        _host = _login = _password = "";
        _port = null;
        return this;
    }

    /// <summary>Replaces the directory portion, inserting a trailing slash if needed.</summary>
    /// <param name="path">Slash-separated directory path, or an empty string.</param>
    /// <returns>This builder.</returns>
    public RmlUrlBuilder WithPath(string path)
    {
        ValidateComponent(path, "?#\\");
        _path = EndDirectory(path);
        return this;
    }

    /// <summary>Prefixes the existing path, inserting a slash after a nonempty prefix if needed.</summary>
    /// <param name="prefix">Slash-separated directory prefix.</param>
    /// <returns>This builder.</returns>
    public RmlUrlBuilder PrefixPath(string prefix)
    {
        ValidateComponent(prefix, "?#\\");
        _path = EndDirectory(prefix) + _path;
        return this;
    }

    /// <summary>Replaces the file name portion before the extension.</summary>
    /// <param name="fileName">File name or empty string. The native parser splits a complete name at its final dot.</param>
    /// <returns>This builder.</returns>
    public RmlUrlBuilder WithFileName(string fileName)
    {
        ValidateComponent(fileName, "/?#\\");
        _fileName = fileName;
        return this;
    }

    /// <summary>Replaces or clears the extension.</summary>
    /// <param name="extension">Final extension without a dot, or an empty string to clear it.</param>
    /// <returns>This builder.</returns>
    public RmlUrlBuilder WithExtension(string extension)
    {
        ValidateComponent(extension, "./?#\\");
        _extension = extension;
        return this;
    }

    /// <summary>Sets one query parameter, replacing any value for the same ordinal key.</summary>
    /// <param name="name">Decoded parameter name.</param>
    /// <param name="value">Decoded parameter value.</param>
    /// <returns>This builder.</returns>
    public RmlUrlBuilder WithParameter(string name, string value)
    {
        ValidateParameter(name, value);
        _parameters[name] = value;
        return this;
    }

    /// <summary>Replaces all parameters with a copy of the supplied pairs.</summary>
    /// <param name="parameters">Decoded keys and values. The last occurrence of a key wins.</param>
    /// <returns>This builder.</returns>
    public RmlUrlBuilder WithParameters(IEnumerable<KeyValuePair<string, string>> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var replacement = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, value) in parameters)
        {
            ValidateParameter(name, value);
            replacement[name] = value;
        }
        _parameters = replacement;
        return this;
    }

    /// <summary>Clears the query parameters.</summary>
    /// <returns>This builder.</returns>
    public RmlUrlBuilder ClearParameters()
    {
        _parameters.Clear();
        return this;
    }

    /// <summary>Serializes the current components using RmlUi resource URL spelling.</summary>
    /// <returns>A fresh string including any current query, ordered by ordinal key.</returns>
    /// <exception cref="InvalidOperationException">Credentials or a port lack a host, or a delimiter would change the interpretation of the path.</exception>
    public string ToUrlString()
    {
        var path = _path + _fileName + (_extension.Length == 0 ? "" : "." + _extension);
        var query = RmlUrl.EncodeQuery(_parameters);
        if (_protocol is null)
        {
            if (_login.Length != 0 || _port.HasValue || path.Contains(':'))
                throw new InvalidOperationException("A relative URL cannot have credentials, a port, or a colon in its path.");
            return query.Length == 0 ? path : path + "?" + query;
        }

        if (_host.Length == 0 && (_login.Length != 0 || _port.HasValue))
            throw new InvalidOperationException("Credentials and ports require a host.");
        if (path.Contains('@'))
            throw new InvalidOperationException("Escape at signs in an absolute RmlUi resource path as %40.");

        var result = new StringBuilder(_protocol).Append("://");
        if (_login.Length != 0)
        {
            result.Append(_login);
            if (_password.Length != 0) result.Append(':').Append(_password);
            result.Append('@');
        }
        result.Append(_host);
        if (_port is { } port) result.Append(':').Append(port.ToString(CultureInfo.InvariantCulture));
        result.Append('/').Append(path);
        if (query.Length != 0) result.Append('?').Append(query);
        return result.ToString();
    }

    /// <summary>Serializes the current URL and obtains a normalized snapshot from RmlUi's parser.</summary>
    /// <param name="ui">The active RmlUi session on the calling thread.</param>
    /// <returns>An independent snapshot that can outlive the builder and session.</returns>
    /// <exception cref="RmlException">RmlUi rejected the serialized URL.</exception>
    public RmlUrl Build(RmlUi ui)
    {
        ArgumentNullException.ThrowIfNull(ui);
        if (ui.TryParseUrl(ToUrlString(), out var url)) return url;
        throw new RmlException("RmlUi could not parse the serialized resource URL.");
    }

    private static string EndDirectory(string path) => path.Length == 0 || path.EndsWith('/') ? path : path + "/";

    private static void ValidateComponent(string value, ReadOnlySpan<char> delimiters,
        [CallerArgumentExpression(nameof(value))] string? parameter = null)
    {
        ArgumentNullException.ThrowIfNull(value, parameter);
        if (value.AsSpan().IndexOfAny(delimiters) >= 0 || value.Any(char.IsControl))
            throw new ArgumentException("The URL component contains a delimiter or control character.", parameter);
        _ = RmlUrl.StrictUtf8.GetByteCount(value);
    }

    private static void ValidateParameter(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);
        _ = RmlUrl.StrictUtf8.GetByteCount(name);
        _ = RmlUrl.StrictUtf8.GetByteCount(value);
    }
}
