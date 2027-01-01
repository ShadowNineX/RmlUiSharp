using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_register_font_effect_instancer", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterFontEffectInstancer(string name, long token, nuint properties, nuint count,
        RmlShorthandType shorthand, nuint create, nuint release, nuint metrics, nuint generate);

    [LibraryImport(Library, EntryPoint = "rml_parsed_property_font_effects")]
    internal static partial long ParsedPropertyFontEffects(long handle, nuint destination, nuint writer);
}
