namespace RmlUiSharp;

/// <summary>Provides streamed and whole-file reads for assets requested by RmlUi.</summary>
/// <remarks>Callbacks are synchronous on the session thread. The caller retains ownership of this provider. Callbacks cannot re-enter RmlUi.</remarks>
public interface IRmlFileInterface
{
    /// <summary>Opens a readable asset stream at the desired starting position.</summary>
    /// <param name="path">The asset path supplied by RmlUi.</param>
    /// <returns>A fresh stream owned by RmlUiSharp, or <see langword="null"/> if the asset is unavailable.</returns>
    /// <remarks>Forward-only streams are buffered to support native seeking. RmlUiSharp disposes each returned stream.</remarks>
    Stream? OpenFile(string path);

    /// <summary>Supplies the complete contents of an asset to RmlUi's whole-file loader.</summary>
    /// <param name="path">The asset path supplied by RmlUi.</param>
    /// <param name="contents">The bytes to copy on success. Empty memory represents an empty file.</param>
    /// <returns><see langword="true"/> when the asset was loaded, or <see langword="false"/> when it is unavailable.</returns>
    /// <remarks>Keep the returned memory valid until the surrounding RmlUi call completes. RmlUiSharp copies the bytes synchronously and retains no reference to the memory.</remarks>
    bool TryLoadFile(string path, out ReadOnlyMemory<byte> contents);
}
