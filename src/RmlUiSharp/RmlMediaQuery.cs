using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Parsed features of one media query and its status during the latest compilation.</summary>
/// <param name="Features">Native parsed feature values keyed by their RCSS names.</param>
/// <param name="IsNegated">Whether the query selects contexts that fail its conditions.</param>
/// <param name="IsActive">Whether the query matched during the latest compilation, or null before compilation.</param>
public sealed record RmlMediaQuery(IReadOnlyDictionary<string, RmlStyleProperty> Features, bool IsNegated, bool? IsActive);

/// <summary>An owned read-only snapshot of a stylesheet container's media queries.</summary>
/// <param name="IsCompiled">Whether the container has been compiled for a context.</param>
/// <param name="Queries">Blocks with parsed media features, in native cascade order.</param>
public sealed record RmlMediaQuerySnapshot(bool IsCompiled, IReadOnlyList<RmlMediaQuery> Queries)
{
    internal static RmlMediaQuerySnapshot Read(RmlUi ui, long id, bool documentOwned)
    {
        int count = checked((int)ui.Check(Native.MediaQueryBlockCount(id, documentOwned, out var compiled)));
        var queries = new List<RmlMediaQuery>();
        for (int index = 0; index < count; index++)
        {
            using var transfer = new StyleTransfer();
            if (ui.Check(Native.MediaQueryBlock(id, documentOwned, index, transfer.Destination, out var active, out var negated)) != 0)
            {
                var features = transfer.Properties.ToDictionary(feature => feature.Name, StringComparer.Ordinal).AsReadOnly();
                queries.Add(new(features, negated != 0, compiled != 0 ? active != 0 : null));
            }
        }
        return new(compiled != 0, queries.AsReadOnly());
    }
}

/// <summary>Parsed conditions of one stylesheet block in the native cascade.</summary>
/// <param name="Index">Position of the block in the container.</param>
/// <param name="Features">Recognized feature values keyed by their RCSS names. Base rules have no features.</param>
/// <param name="IsNegated">Whether the block selects contexts that fail its conditions.</param>
/// <param name="IsActive">Whether the block matched during the latest compilation, or null before compilation.</param>
public sealed record RmlMediaBlock(int Index, IReadOnlyDictionary<string, RmlStyleProperty> Features, bool IsNegated, bool? IsActive);

/// <summary>An owned snapshot of all parsed blocks, including base rules.</summary>
/// <param name="IsCompiled">Whether the container has been compiled for a context.</param>
/// <param name="Blocks">Blocks in native cascade order.</param>
public sealed record RmlMediaBlockSnapshot(bool IsCompiled, IReadOnlyList<RmlMediaBlock> Blocks)
{
    internal static RmlMediaBlockSnapshot Read(RmlUi ui, long id, bool documentOwned)
    {
        int count = checked((int)ui.Check(Native.MediaQueryBlockCount(id, documentOwned, out var compiled)));
        var blocks = new RmlMediaBlock[count];
        for (int index = 0; index < count; index++)
        {
            using var transfer = new StyleTransfer();
            ui.Check(Native.MediaStyleSheetBlock(id, documentOwned, index, transfer.Destination, out var active, out var negated));
            var features = transfer.Properties.ToDictionary(feature => feature.Name, StringComparer.Ordinal).AsReadOnly();
            blocks[index] = new(index, features, negated != 0, compiled != 0 ? active != 0 : null);
        }
        return new(compiled != 0, Array.AsReadOnly(blocks));
    }
}
