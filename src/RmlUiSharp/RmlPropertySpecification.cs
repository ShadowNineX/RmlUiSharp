namespace RmlUiSharp;

/// <summary>Defines properties and shorthands for an independent RCSS parser.</summary>
/// <remarks>The session owns this specification and supplies its registered parsers.
/// The definitions and their IDs are local to this specification.</remarks>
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

    /// <summary>Registers a local shorthand over the specified members.</summary>
    /// <param name="name">Unique lower-case shorthand name in this specification.</param>
    /// <param name="properties">Ordered local longhands, or nested shorthands in recursive modes.
    /// Use the native <c>?</c> and <c>#</c> suffixes for optional and repeating members.</param>
    /// <param name="type">Parsing mode. Use the built-in stylesheet specification for the flex shorthand.</param>
    /// <returns>This specification.</returns>
    public RmlPropertySpecification RegisterShorthand(string name, IReadOnlyList<string> properties, RmlShorthandType type)
    {
        _ui.RegisterShorthand(_name, name, properties, type);
        return this;
    }
}
