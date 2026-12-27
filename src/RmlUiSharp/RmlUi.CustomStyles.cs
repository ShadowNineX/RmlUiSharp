using RmlUiSharp.Interop;

namespace RmlUiSharp;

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
    /// <param name="parser">Registered parser name, for example <c>length</c>, <c>number</c>, <c>keyword</c> or <c>colour</c>.</param>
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

    /// <summary>Registers a custom RCSS shorthand over existing property or shorthand names.</summary>
    /// <param name="name">Unique lower-case RCSS identifier.</param>
    /// <param name="properties">Ordered members. Recursive modes accept existing shorthand names; append
    /// <c>?</c> or <c>#</c> for native optional or repeating members.</param>
    /// <param name="type">Parsing mode. The built-in flex special case is not supported for custom shorthands.</param>
    /// <returns>The session-scoped shorthand identifier.</returns>
    public RmlShorthandId RegisterStyleShorthand(string name, IReadOnlyList<string> properties, RmlShorthandType type)
    {
        Guard();
        RequireStyleName(name);
        ArgumentNullException.ThrowIfNull(properties);
        if (!Enum.IsDefined(type) || type == RmlShorthandType.Flex) throw new ArgumentOutOfRangeException(nameof(type));
        if (properties.Count == 0 || (type == RmlShorthandType.Box && properties.Count != 4))
            throw new ArgumentException("A box shorthand requires exactly four properties; other modes require at least one.", nameof(properties));
        foreach (var member in properties)
        {
            Name(member);
            RequireStyleName(member.EndsWith('?') || member.EndsWith('#') ? member[..^1] : member);
        }
        return (RmlShorthandId)Check(Native.RegisterStyleShorthand(name, string.Join(",", properties), type));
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
