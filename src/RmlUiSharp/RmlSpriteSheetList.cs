using System.Globalization;
using System.Text;

namespace RmlUiSharp;

/// <summary>Defines one named rectangle in a sprite sheet.</summary>
/// <param name="Name">Case-sensitive sprite name.</param>
/// <param name="Rectangle">Sprite rectangle in image pixels.</param>
public readonly record struct RmlSpriteDefinition(string Name, RmlBounds Rectangle);

/// <summary>One authored sprite sheet declaration in insertion order.</summary>
/// <param name="Name">Sheet name, which can occur in more than one declaration.</param>
/// <param name="ImageSource">Image path in the declaration.</param>
/// <param name="DefinitionSource">Source URL against which the renderer resolves the image.</param>
/// <param name="DefinitionLineNumber">Positive line number reported for the declaration.</param>
/// <param name="DisplayScale">Display scale derived from the RCSS resolution.</param>
/// <param name="Sprites">Sprite definitions in declaration order, including shadowed names.</param>
public sealed record RmlSpriteSheetDeclaration(string Name, string ImageSource, string DefinitionSource,
    int DefinitionLineNumber, float DisplayScale, IReadOnlyList<RmlSpriteDefinition> Sprites);

/// <summary>Owns sprite sheet declarations and a case-sensitive lookup of their sprites.</summary>
/// <remarks>Use <see cref="BuildStyleSheet"/> to install the declarations through an ordinary RCSS container.
/// The list never holds a renderer texture or an address into a compiled stylesheet.</remarks>
public sealed class RmlSpriteSheetList
{
    private sealed record Sheet(RmlSpriteSheetDeclaration Declaration, float Resolution);

    private readonly List<Sheet> _sheets = [];
    private readonly Dictionary<string, RmlSprite> _sprites = new(StringComparer.Ordinal);

    /// <summary>Gets the number of declarations, including sheets whose sprites were superseded.</summary>
    public int SpriteSheetCount => _sheets.Count;

    /// <summary>Gets the number of distinct sprite names.</summary>
    public int SpriteCount => _sprites.Count;

    /// <summary>Reserves capacity without adding declarations.</summary>
    /// <param name="spriteSheetCount">Expected number of declarations.</param>
    /// <param name="spriteCount">Expected number of distinct sprite names.</param>
    /// <returns>This list.</returns>
    public RmlSpriteSheetList Reserve(int spriteSheetCount, int spriteCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(spriteSheetCount);
        ArgumentOutOfRangeException.ThrowIfNegative(spriteCount);
        _sheets.EnsureCapacity(spriteSheetCount);
        _sprites.EnsureCapacity(spriteCount);
        return this;
    }

    /// <summary>Adds a declaration. Its sprites replace existing sprites of the same name.</summary>
    /// <param name="name">Sheet name using ASCII letters, digits, hyphens or underscores.</param>
    /// <param name="imageSource">Image path in RCSS resource spelling. Spaces are supported.</param>
    /// <param name="definitionSource">Source URL against which the renderer resolves the image.</param>
    /// <param name="definitionLineNumber">Positive line number reported for the declaration.</param>
    /// <param name="displayScale">A scale that stays finite after conversion to an RCSS resolution between zero and 100 exclusive and back.</param>
    /// <param name="sprites">Nonempty set of sprite declarations to copy. Sprite names use the same alphabet as the sheet name and reserve <c>src</c> and <c>resolution</c>.</param>
    /// <returns>This list.</returns>
    public RmlSpriteSheetList AddSpriteSheet(string name, string imageSource, string definitionSource,
        int definitionLineNumber, float displayScale, ReadOnlySpan<RmlSpriteDefinition> sprites)
    {
        var sheet = CreateSheet(name, imageSource, definitionSource, definitionLineNumber, displayScale, sprites.ToArray());
        _sheets.Add(sheet);
        IndexSprites(sheet.Declaration);
        return this;
    }

    /// <summary>Appends a copy of a declaration. Its sprites replace existing sprites of the same name.</summary>
    /// <param name="declaration">Declaration to validate and copy.</param>
    /// <returns>This list.</returns>
    public RmlSpriteSheetList AddSpriteSheet(RmlSpriteSheetDeclaration declaration)
    {
        var sheet = CreateSheet(declaration);
        _sheets.Add(sheet);
        IndexSprites(sheet.Declaration);
        return this;
    }

    /// <summary>Returns an owned declaration snapshot, including sprite definitions hidden by later declarations.</summary>
    /// <param name="index">Zero-based index in declaration order.</param>
    public RmlSpriteSheetDeclaration GetSpriteSheet(int index) => _sheets[index].Declaration;

    /// <summary>Replaces a declaration in place and updates which sprite definitions take precedence.</summary>
    /// <param name="index">Zero-based index in declaration order.</param>
    /// <param name="declaration">Replacement declaration to validate and copy.</param>
    /// <returns>This list.</returns>
    public RmlSpriteSheetList ReplaceSpriteSheet(int index, RmlSpriteSheetDeclaration declaration)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _sheets.Count);
        _sheets[index] = CreateSheet(declaration);
        RebuildSpriteLookup();
        return this;
    }

    /// <summary>Removes a declaration. Earlier definitions of its winning sprites may become visible again.</summary>
    /// <param name="index">Zero-based index in declaration order.</param>
    /// <returns>This list.</returns>
    public RmlSpriteSheetList RemoveSpriteSheetAt(int index)
    {
        _sheets.RemoveAt(index);
        RebuildSpriteLookup();
        return this;
    }

    private static Sheet CreateSheet(RmlSpriteSheetDeclaration declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(declaration.Sprites, nameof(declaration.Sprites));
        return CreateSheet(declaration.Name, declaration.ImageSource, declaration.DefinitionSource,
            declaration.DefinitionLineNumber, declaration.DisplayScale, declaration.Sprites.ToArray());
    }

    private static Sheet CreateSheet(string name, string imageSource, string definitionSource,
        int definitionLineNumber, float displayScale, RmlSpriteDefinition[] sprites)
    {
        ValidateName(name, nameof(name));
        RmlUi.Name(imageSource);
        RmlUi.Name(definitionSource);
        _ = RmlUrl.StrictUtf8.GetByteCount(imageSource);
        _ = RmlUrl.StrictUtf8.GetByteCount(definitionSource);
        if (imageSource.AsSpan().IndexOfAny("\"}\\") >= 0 || imageSource.Any(char.IsControl) ||
            imageSource.Contains("/*", StringComparison.Ordinal))
            throw new ArgumentException("The image path contains a character sequence unsupported in RCSS strings.", nameof(imageSource));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(definitionLineNumber);
        var resolution = 1f / displayScale;
        var effectiveScale = 1f / resolution;
        if (resolution is not (> 0f and < 100f) || !float.IsFinite(effectiveScale))
            throw new ArgumentOutOfRangeException(nameof(displayScale), "Expected a finite scale with resolution greater than zero and less than 100.");
        if (sprites.Length == 0) throw new ArgumentException("A sprite sheet must define at least one sprite.", nameof(sprites));

        foreach (var sprite in sprites)
        {
            ValidateName(sprite.Name, nameof(sprites));
            if (sprite.Name is "src" or "resolution")
                throw new ArgumentException("The sprite name is reserved in RCSS.", nameof(sprites));
            var rectangle = sprite.Rectangle;
            if (!float.IsFinite(rectangle.X) || !float.IsFinite(rectangle.Y) ||
                !float.IsFinite(rectangle.Width) || !float.IsFinite(rectangle.Height) ||
                !float.IsFinite(rectangle.X + rectangle.Width) || !float.IsFinite(rectangle.Y + rectangle.Height))
                throw new ArgumentException("Sprite rectangles must have finite corners.", nameof(sprites));
        }

        return new(new(name, imageSource, definitionSource, definitionLineNumber, effectiveScale, Array.AsReadOnly(sprites)),
            resolution);
    }

    private void RebuildSpriteLookup()
    {
        _sprites.Clear();
        foreach (var sheet in _sheets)
            IndexSprites(sheet.Declaration);
    }

    private void IndexSprites(RmlSpriteSheetDeclaration sheet)
    {
        foreach (var sprite in sheet.Sprites)
            _sprites[sprite.Name] = new(sheet.Name, sheet.ImageSource, sheet.DefinitionSource,
                sheet.DefinitionLineNumber, sheet.DisplayScale, sprite.Rectangle);
    }

    /// <summary>Finds the latest definition of a sprite, or null if its name is absent.</summary>
    /// <param name="name">Case-sensitive sprite name.</param>
    /// <returns>Owned metadata which can outlive the list.</returns>
    public RmlSprite? GetSprite(string name) => _sprites.GetValueOrDefault(RmlUi.Name(name));

    /// <summary>Appends another list. Its sprites replace local sprites of the same name.</summary>
    /// <param name="other">Source list. Merging a list with itself has no effect.</param>
    /// <returns>This list.</returns>
    public RmlSpriteSheetList Merge(RmlSpriteSheetList other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (ReferenceEquals(this, other)) return this;
        _sheets.AddRange(other._sheets);
        foreach (var (name, sprite) in other._sprites)
            _sprites[name] = sprite;
        return this;
    }

    /// <summary>Creates a fresh stylesheet container with the current declarations in insertion order.</summary>
    /// <param name="ui">The active session on the calling thread.</param>
    /// <returns>An uncompiled stylesheet container to combine or install with document style rules.</returns>
    /// <exception cref="InvalidOperationException">The list contains no declarations.</exception>
    public RmlStyleSheetContainer BuildStyleSheet(RmlUi ui)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ui.Guard();
        if (_sheets.Count == 0) throw new InvalidOperationException("The sprite sheet list is empty.");
        RmlStyleSheetContainer? result = null;
        try
        {
            foreach (var sheet in _sheets)
            {
                var part = ui.LoadStyleSheetFromMemory(ToRcss(sheet), sheet.Declaration.DefinitionSource,
                    sheet.Declaration.DefinitionLineNumber);
                if (result is null)
                {
                    result = part;
                    continue;
                }
                using (part) result.Merge(part);
            }
            return result!;
        }
        catch
        {
            result?.Dispose();
            throw;
        }
    }

    private static void ValidateName(string value, string parameter)
    {
        RmlUi.Name(value, parameter);
        if (value.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('_' or '-')))
            throw new ArgumentException("Use only ASCII letters, digits, hyphens, and underscores for sprite sheet and sprite names.", parameter);
    }

    private static string ToRcss(Sheet sheet)
    {
        // Keep the entire declaration on the supplied definition line.
        var declaration = sheet.Declaration;
        var body = new StringBuilder();
        body.Append(CultureInfo.InvariantCulture,
            $"@spritesheet {declaration.Name} {{ src: \"{declaration.ImageSource}\"; resolution: {sheet.Resolution:R}x; ");
        foreach (var sprite in declaration.Sprites)
        {
            var (x, y, width, height) = sprite.Rectangle;
            body.Append(CultureInfo.InvariantCulture, $"{sprite.Name}: {x:R}px {y:R}px {width:R}px {height:R}px; ");
        }
        return body.Append('}').ToString();
    }
}
