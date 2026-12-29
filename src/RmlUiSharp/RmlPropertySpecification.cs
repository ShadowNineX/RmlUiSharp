using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Defines properties and shorthands for an independent RCSS parser.</summary>
/// <remarks>The session owns this specification and supplies its registered parsers.
/// The definitions and their IDs are local to this specification. Automatic registration chooses the
/// lowest available ID in the corresponding longhand or shorthand space.</remarks>
public sealed class RmlPropertySpecification
{
    private readonly RmlUi _ui;
    private readonly string _name;
    private readonly RmlEffectSpecification _view;

    internal RmlPropertySpecification(RmlUi ui, string name)
    {
        _ui = ui;
        _name = name;
        _view = new(ui, 3, name);
    }

    /// <summary>Gets the name of this specification within the session.</summary>
    public string Name => _view.Name;

    /// <summary>Gets the read-only view for looking up definitions, defaults and shorthand items, or for parsing declarations.</summary>
    /// <remarks>The view reflects subsequent registrations. Parsed values and definitions returned by the view are snapshots.</remarks>
    public RmlEffectSpecification View
    {
        get { _ui.Guard(); return _view; }
    }

    /// <summary>Registers a local longhand with a registered RCSS parser.</summary>
    /// <param name="name">Unique lower-case longhand name in this specification.</param>
    /// <param name="defaultValue">Default value in the parser's syntax.</param>
    /// <param name="parser">Registered native or managed parser name.</param>
    /// <param name="parameters">Parser-specific comma-separated arguments.</param>
    /// <param name="inherited">Whether the definition is marked as inherited.</param>
    /// <param name="forcesLayout">Whether the definition is marked as requiring layout.</param>
    /// <param name="relativeTarget">Reference used for relative property values.</param>
    /// <returns>This specification.</returns>
    public RmlPropertySpecification RegisterProperty(string name, string defaultValue, string parser, string parameters = "",
        bool inherited = false, bool forcesLayout = false, RmlRelativeTarget relativeTarget = RmlRelativeTarget.None) =>
        RegisterProperty(name, defaultValue, [new(parser, parameters)], inherited, forcesLayout, relativeTarget);

    /// <summary>Registers a local longhand with the supplied parsers tried in declaration order.</summary>
    /// <param name="name">Unique lower-case longhand name in this specification.</param>
    /// <param name="defaultValue">Default value accepted by at least one parser in the chain.</param>
    /// <param name="parsers">Nonempty chain of registered parsers and their arguments. The first accepting parser supplies the value.</param>
    /// <param name="inherited">Whether the definition is marked as inherited.</param>
    /// <param name="forcesLayout">Whether the definition is marked as requiring layout.</param>
    /// <param name="relativeTarget">Reference used for relative property values.</param>
    /// <returns>This specification.</returns>
    public RmlPropertySpecification RegisterProperty(string name, string defaultValue, IReadOnlyList<RmlStyleParserBinding> parsers,
        bool inherited = false, bool forcesLayout = false, RmlRelativeTarget relativeTarget = RmlRelativeTarget.None)
    {
        _ui.RegisterPropertyWithParserChain(_name, name, defaultValue, parsers, inherited, forcesLayout, relativeTarget);
        return this;
    }

    /// <summary>Registers a local longhand at a stable ID with one RCSS parser.</summary>
    /// <param name="id">An unused longhand ID from 1 to 127.</param>
    /// <param name="name">Unique lower-case longhand name in this specification.</param>
    /// <param name="defaultValue">Default value in the parser's syntax.</param>
    /// <param name="parser">Registered native or managed parser name.</param>
    /// <param name="parameters">Parser-specific comma-separated arguments.</param>
    /// <param name="inherited">Whether the definition is marked as inherited.</param>
    /// <param name="forcesLayout">Whether the definition is marked as requiring layout.</param>
    /// <param name="relativeTarget">Reference used for relative property values.</param>
    /// <returns>This specification.</returns>
    public RmlPropertySpecification RegisterProperty(byte id, string name, string defaultValue, string parser, string parameters = "",
        bool inherited = false, bool forcesLayout = false, RmlRelativeTarget relativeTarget = RmlRelativeTarget.None) =>
        RegisterProperty(id, name, defaultValue, [new(parser, parameters)], inherited, forcesLayout, relativeTarget);

    /// <summary>Registers a local longhand at a stable ID with an ordered chain of RCSS parsers.</summary>
    /// <param name="id">An unused longhand ID from 1 to 127.</param>
    /// <param name="name">Unique lower-case longhand name in this specification.</param>
    /// <param name="defaultValue">Default value accepted by at least one parser in the chain.</param>
    /// <param name="parsers">Nonempty chain of registered parsers and their arguments. The first accepting parser supplies the value.</param>
    /// <param name="inherited">Whether the definition is marked as inherited.</param>
    /// <param name="forcesLayout">Whether the definition is marked as requiring layout.</param>
    /// <param name="relativeTarget">Reference used for relative property values.</param>
    /// <returns>This specification.</returns>
    public RmlPropertySpecification RegisterProperty(byte id, string name, string defaultValue,
        IReadOnlyList<RmlStyleParserBinding> parsers, bool inherited = false, bool forcesLayout = false,
        RmlRelativeTarget relativeTarget = RmlRelativeTarget.None)
    {
        ValidatePropertyId(id);
        _ui.RegisterPropertyWithParserChain(_name, name, defaultValue, parsers, inherited, forcesLayout, relativeTarget, id);
        return this;
    }

    /// <summary>Registers a local shorthand over the specified members.</summary>
    /// <param name="name">Unique lower-case shorthand name in this specification.</param>
    /// <param name="properties">Ordered local longhands, or nested shorthands in recursive modes.
    /// Use the native <c>?</c> and <c>#</c> suffixes for optional and repeating members.</param>
    /// <param name="type">Parsing mode. Flex requires three distinct longhands that accept its native defaults.</param>
    /// <returns>This specification.</returns>
    public RmlPropertySpecification RegisterShorthand(string name, IReadOnlyList<string> properties, RmlShorthandType type)
    {
        _ui.RegisterShorthand(_name, name, properties, type);
        return this;
    }

    /// <summary>Registers a local shorthand at a stable ID.</summary>
    /// <param name="id">An unused shorthand ID from 1 to 254.</param>
    /// <param name="name">Unique lower-case shorthand name in this specification.</param>
    /// <param name="properties">Ordered local longhands, or nested shorthands in recursive modes.
    /// Use the native <c>?</c> and <c>#</c> suffixes for optional and repeating members.</param>
    /// <param name="type">Parsing mode. Flex requires three distinct longhands that accept its native defaults.</param>
    /// <returns>This specification.</returns>
    public RmlPropertySpecification RegisterShorthand(byte id, string name, IReadOnlyList<string> properties, RmlShorthandType type)
    {
        if (id is 0 or 255) throw new ArgumentOutOfRangeException(nameof(id));
        _ui.RegisterShorthand(_name, name, properties, type, id);
        return this;
    }

    /// <summary>Appends a registered parser to the end of a local longhand's parser chain.</summary>
    /// <param name="id">A registered local longhand ID.</param>
    /// <param name="parser">Registered native or managed parser name.</param>
    /// <param name="parameters">Parser-specific comma-separated arguments.</param>
    /// <returns>This specification.</returns>
    /// <remarks>The longhand must have a parsed default. The edit keeps that default and the existing parser order.
    /// The new parser is available for future parses through this specification and its dictionaries.</remarks>
    /// <exception cref="RmlException">The property, parser or parameters are invalid, or the default is unparsed.</exception>
    public RmlPropertySpecification AddParser(byte id, string parser, string parameters = "")
    {
        _ui.Guard();
        ValidatePropertyId(id);
        _ui.Check(Native.AddLocalPropertyParser(_name, id, RmlUi.Utf8Text(RmlUi.Name(parser)), RmlUi.Utf8Text(parameters)));
        return this;
    }

    /// <summary>Changes the reference used to resolve relative values for a registered local longhand.</summary>
    /// <param name="id">The local longhand ID.</param>
    /// <param name="target">The new reference target.</param>
    /// <returns>This specification.</returns>
    /// <remarks>The live view reflects the edit. Previously copied definitions and parsed values remain unchanged.</remarks>
    public RmlPropertySpecification SetRelativeTarget(byte id, RmlRelativeTarget target)
    {
        _ui.Guard();
        ValidatePropertyId(id);
        if (!Enum.IsDefined(target)) throw new ArgumentOutOfRangeException(nameof(target));
        _ui.Check(Native.SetLocalPropertyRelativeTarget(_name, id, target));
        return this;
    }

    private static void ValidatePropertyId(byte id)
    {
        if (id is 0 or > 127) throw new ArgumentOutOfRangeException(nameof(id));
    }
}
