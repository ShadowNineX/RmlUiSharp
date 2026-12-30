using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>One registered parser and its arguments in an RCSS property's parser chain.</summary>
/// <param name="Name">The registered native or managed parser name.</param>
/// <param name="Parameters">Parser-specific comma-separated arguments.</param>
public sealed record RmlStyleParserBinding(string Name, string Parameters = "");

public sealed partial class RmlUi
{
    /// <summary>Checks whether the session has a parser registered under this name.</summary>
    public bool HasPropertyParser(string name)
    {
        Guard();
        return Check(Native.HasPropertyParser(Name(name))) != 0;
    }

    /// <summary>Registers a custom RCSS longhand using a registered native property parser.</summary>
    /// <param name="name">Unique lower-case RCSS identifier, not a CSS variable beginning with two hyphens.</param>
    /// <param name="defaultValue">Default value in the parser's syntax.</param>
    /// <param name="parser">Registered parser name, for example <c>length</c>, <c>number</c>, <c>keyword</c> or <c>color</c>.</param>
    /// <param name="parameters">Parser-specific comma-separated parameters.</param>
    /// <param name="inherited">Whether descendants inherit the property.</param>
    /// <param name="forcesLayout">Whether changes can invalidate layout.</param>
    /// <param name="relativeTarget">Reference used for relative values.</param>
    /// <returns>The session-scoped property identifier.</returns>
    /// <remarks>Register before loading stylesheets or documents that use the property. Native property IDs are
    /// limited, are never removed individually, and may differ between sessions. A custom property provides style
    /// data; it does not automatically implement a new layout or rendering behavior.</remarks>
    public RmlPropertyId RegisterStyleProperty(string name, string defaultValue, string parser, string parameters = "",
        bool inherited = false, bool forcesLayout = false, RmlRelativeTarget relativeTarget = RmlRelativeTarget.None)
    {
        Guard();
        RequireStyleName(name);
        if (!Enum.IsDefined(relativeTarget)) throw new ArgumentOutOfRangeException(nameof(relativeTarget));
        return (RmlPropertyId)Check(Native.RegisterStyleProperty(name, Text(defaultValue), Name(parser), Text(parameters),
            inherited, forcesLayout, relativeTarget));
    }

    /// <summary>Registers a custom RCSS longhand with parsers tried in declaration order.</summary>
    /// <param name="name">Unique lower-case RCSS identifier, excluding CSS variables.</param>
    /// <param name="defaultValue">Value accepted by at least one parser. The first accepting parser supplies the default.</param>
    /// <param name="parsers">Nonempty chain of registered native or managed parsers with their arguments.</param>
    /// <param name="inherited">Whether descendants inherit the property.</param>
    /// <param name="forcesLayout">Whether changes can invalidate layout.</param>
    /// <param name="relativeTarget">Reference used for relative values.</param>
    /// <returns>The session-scoped property identifier.</returns>
    /// <remarks>Each declaration uses the first accepting parser. Register before loading stylesheets that use the property.
    /// Missing parsers, invalid parameters, and a rejected default fail before RmlUi reserves the identifier.</remarks>
    public RmlPropertyId RegisterStylePropertyWithParsers(string name, string defaultValue,
        IReadOnlyList<RmlStyleParserBinding> parsers, bool inherited = false, bool forcesLayout = false,
        RmlRelativeTarget relativeTarget = RmlRelativeTarget.None) =>
        (RmlPropertyId)RegisterPropertyWithParserChain(null, name, defaultValue, parsers, inherited, forcesLayout, relativeTarget);

    // The UTF-8 allocations and pinned descriptor array are borrowed only during synchronous native registration.
    internal unsafe long RegisterPropertyWithParserChain(string? specification, string name, string defaultValue, // sonda-ignore: cs/unsafe-code
        IReadOnlyList<RmlStyleParserBinding> parsers, bool inherited, bool forcesLayout, RmlRelativeTarget relativeTarget, byte? id = null)
    {
        Guard();
        RequireStyleName(name);
        Text(defaultValue);
        ArgumentNullException.ThrowIfNull(parsers);
        if (parsers.Count == 0) throw new ArgumentException("Supply at least one parser.", nameof(parsers));
        if (!Enum.IsDefined(relativeTarget)) throw new ArgumentOutOfRangeException(nameof(relativeTarget));

        var descriptors = new Native.StyleParserDescriptor[parsers.Count];
        try
        {
            for (int i = 0; i < descriptors.Length; i++)
            {
                var parser = parsers[i];
                ArgumentNullException.ThrowIfNull(parser);
                descriptors[i] = new(Marshal.StringToCoTaskMemUTF8(Name(parser.Name)), 0);
                descriptors[i] = descriptors[i] with { Parameters = Marshal.StringToCoTaskMemUTF8(Text(parser.Parameters)) };
            }
            fixed (Native.StyleParserDescriptor* pointer = descriptors)
            {
                var address = (nuint)pointer;
                var count = (nuint)descriptors.Length;
                if (specification is null)
                    return Check(Native.RegisterStylePropertyWithParsers(name, defaultValue, address, count, inherited, forcesLayout, relativeTarget));
                return Check(id is { } explicitId
                    ? Native.RegisterLocalPropertyWithId(specification, name, defaultValue, address, count, inherited, forcesLayout, relativeTarget, explicitId)
                    : Native.RegisterLocalProperty(specification, name, defaultValue, address, count, inherited, forcesLayout, relativeTarget));
            }
        }
        finally
        {
            foreach (var descriptor in descriptors)
            {
                Marshal.FreeCoTaskMem(descriptor.Name);
                Marshal.FreeCoTaskMem(descriptor.Parameters);
            }
        }
    }

    /// <summary>Appends a fallback parser to a custom RCSS longhand registered through this session.</summary>
    /// <param name="id">A custom longhand ID returned by this session's registration methods.</param>
    /// <param name="parser">Registered native or managed parser name.</param>
    /// <param name="parameters">Parser-specific comma-separated arguments.</param>
    /// <returns>This session.</returns>
    /// <remarks>The existing parser order and parsed default are preserved. Concrete declarations in loaded documents
    /// retain their values. Future parses, including variable substitutions when RmlUi resolves them, use the extended chain.</remarks>
    /// <exception cref="RmlException">The property, parser or parameters are invalid, or the default is unparsed.</exception>
    public RmlUi AddStylePropertyParser(RmlPropertyId id, string parser, string parameters = "")
    {
        Guard();
        Check(Native.AddStylePropertyParser((int)id, Utf8Text(Name(parser)), Utf8Text(parameters)));
        return this;
    }

    /// <summary>Changes the reference used to resolve relative values for a custom RCSS longhand.</summary>
    /// <param name="id">A custom longhand ID returned by this session's registration methods.</param>
    /// <param name="target">The new reference target.</param>
    /// <returns>This session.</returns>
    /// <remarks>Live relative length resolution uses the new target immediately. Previously copied definitions
    /// and parsed values retain their data.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="target"/> is invalid.</exception>
    /// <exception cref="RmlException">The ID does not identify a custom longhand registered through this session.</exception>
    public RmlUi SetStylePropertyRelativeTarget(RmlPropertyId id, RmlRelativeTarget target)
    {
        Guard();
        if (!Enum.IsDefined(target)) throw new ArgumentOutOfRangeException(nameof(target));
        Check(Native.SetStylePropertyRelativeTarget((int)id, target));
        return this;
    }

    /// <summary>Registers a custom RCSS shorthand over existing property or shorthand names.</summary>
    /// <param name="name">Unique lower-case RCSS identifier.</param>
    /// <param name="properties">Ordered members. Recursive modes accept existing shorthand names; append
    /// <c>?</c> or <c>#</c> for native optional or repeating members.</param>
    /// <param name="type">Parsing mode. Flex requires three distinct longhands that accept its native defaults.</param>
    /// <returns>The session-scoped shorthand identifier.</returns>
    public RmlShorthandId RegisterStyleShorthand(string name, IReadOnlyList<string> properties, RmlShorthandType type) =>
        (RmlShorthandId)RegisterShorthand(null, name, properties, type);

    internal long RegisterShorthand(string? specification, string name, IReadOnlyList<string> properties, RmlShorthandType type, byte? id = null)
    {
        Guard();
        RequireStyleName(name);
        ArgumentNullException.ThrowIfNull(properties);
        if (!Enum.IsDefined(type)) throw new ArgumentOutOfRangeException(nameof(type));
        if (type == RmlShorthandType.Flex && properties.Count != 3)
            throw new ArgumentException("A Flex shorthand requires exactly three longhands.", nameof(properties));
        if (properties.Count == 0 || (type == RmlShorthandType.Box && properties.Count != 4))
            throw new ArgumentException("A box shorthand requires exactly four properties; other modes require at least one.", nameof(properties));
        foreach (var member in properties)
        {
            Name(member);
            var modified = type != RmlShorthandType.Flex && (member.EndsWith('?') || member.EndsWith('#'));
            RequireStyleName(modified ? member[..^1] : member);
        }
        var members = string.Join(",", properties);
        if (specification is null)
            return Check(Native.RegisterStyleShorthand(name, members, type));
        return Check(id is { } explicitId
            ? Native.RegisterLocalShorthandWithId(specification, name, members, type, explicitId)
            : Native.RegisterLocalShorthand(specification, name, members, type));
    }

    /// <summary>Creates an independent RCSS specification for defining and parsing application-specific declarations.</summary>
    /// <param name="name">A unique lower-case identifier for the specification in this session.</param>
    /// <returns>The session-owned specification.</returns>
    /// <exception cref="RmlException">A local specification with this name already exists.</exception>
    public RmlPropertySpecification CreatePropertySpecification(string name)
    {
        Guard();
        RequireStyleName(name);
        var specification = new RmlPropertySpecification(this, name);
        Check(Native.CreateLocalSpecification(name));
        return specification;
    }

    private static void RequireStyleName(string name)
    {
        Name(name);
        if (name == "invalid" || name.StartsWith("--", StringComparison.Ordinal) ||
            !(char.IsAsciiLetterLower(name[0]) || name[0] == '-') ||
            !name.Any(char.IsAsciiLetterLower) ||
            name.Any(c => !(char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')))
            throw new ArgumentException("Expected a lower-case RCSS property identifier.", nameof(name));
    }
}
