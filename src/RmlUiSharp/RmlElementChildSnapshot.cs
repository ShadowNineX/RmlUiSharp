namespace RmlUiSharp;

/// <summary>Copies the identity and DOM membership of a child at the time of inspection.</summary>
/// <param name="TagName">The child's native tag name.</param>
/// <param name="ElementId">The child's ID attribute, or an empty string.</param>
/// <param name="IsDomChild">Whether the child is in its parent's DOM child list.</param>
public readonly record struct RmlElementChildSnapshot(string TagName, string ElementId, bool IsDomChild);
