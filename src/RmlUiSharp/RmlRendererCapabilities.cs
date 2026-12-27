namespace RmlUiSharp;

/// <summary>Features implemented by the renderer. Drawing untextured triangles is always required.</summary>
[Flags]
public enum RmlRendererCapabilities
{
    /// <summary>Only the basic drawing contract is guaranteed.</summary>
    None = 0,
    /// <summary>Sample textures, including generated glyph atlases.</summary>
    Textures = 1,
    /// <summary>Clip to a rectangle in window coordinates.</summary>
    Scissor = 2,
    /// <summary>Transform geometry with the supplied matrix.</summary>
    Transform = 4,
    /// <summary>Clip to arbitrary geometry.</summary>
    ClipMask = 8,
    /// <summary>Render into intermediate layers and composite them.</summary>
    Layers = 16,
    /// <summary>Apply filters to layers.</summary>
    Filters = 32,
    /// <summary>Render RmlUi shader effects.</summary>
    Shaders = 64
}
