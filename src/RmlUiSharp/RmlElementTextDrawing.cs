using System.Numerics;
using System.Text;

namespace RmlUiSharp;

public readonly unsafe ref partial struct RmlElementRenderContext // sonda-ignore: cs/unsafe-code
{
    /// <summary>Generates and draws one text run with the session's active font engine and this element's render manager.</summary>
    /// <param name="text">A single run, passed to the engine without wrapping or whitespace processing.</param>
    /// <param name="family">Requested font family, with ASCII letters lowercased before lookup.</param>
    /// <param name="size">Positive font size in pixels, up to 4096 with the bundled engine.</param>
    /// <param name="baseline">Position of the first character's baseline relative to the element's content box.</param>
    /// <param name="color">Straight-alpha text color.</param>
    /// <param name="advance">The generated run's advance in pixels, or zero when the operation returns false.</param>
    /// <param name="style">Requested font slant.</param>
    /// <param name="weight">Requested font weight from 1 through 1000, or <see cref="RmlFontWeight.Auto"/>.</param>
    /// <param name="shaping">Language, direction, kerning and spacing for this run.</param>
    /// <param name="opacity">Opacity from zero through one, applied to the text color and supplied separately to font effects.</param>
    /// <param name="useElementFontEffects">Whether to apply this element's computed font-effect list.</param>
    /// <returns>True when the font resolved and the run was generated, including an empty run.</returns>
    /// <remarks>The meshes are drawn in the current transform, clip and layer, then released before the call returns.
    /// Callback exceptions propagate from the enclosing render call.</remarks>
    public bool TryDrawText(string text, string family, int size, Vector2 baseline, RmlColor color, out int advance,
        RmlFontStyle style = RmlFontStyle.Normal, RmlFontWeight weight = RmlFontWeight.Normal,
        RmlTextShapingContext shaping = default, float opacity = 1, bool useElementFontEffects = true)
    {
        Guard();
        RmlUi.Text(text);
        string language = _owner.ValidateFontQuery(family, size, style, weight, shaping);
        if (!float.IsFinite(baseline.X) || !float.IsFinite(baseline.Y))
            throw new ArgumentOutOfRangeException(nameof(baseline));
        if (!(opacity >= 0 && opacity <= 1)) throw new ArgumentOutOfRangeException(nameof(opacity));

        byte[] textBytes = Encoding.UTF8.GetBytes(text);
        byte[] familyBytes = Encoding.UTF8.GetBytes(family);
        byte[] languageBytes = Encoding.UTF8.GetBytes(language);
        uint initialFailure = _owner.CallbackFailureVersion;
        int width = 0;
        int status;
        fixed (byte* run = textBytes, familyName = familyBytes, languageTag = languageBytes)
            status = _operations->DrawText(_writer, run, (nuint)textBytes.Length, familyName, (nuint)familyBytes.Length,
                size, (int)style, (int)weight, languageTag, (nuint)languageBytes.Length, (int)shaping.Direction,
                (int)shaping.Kerning, shaping.LetterSpacing, baseline.X, baseline.Y, &color, opacity,
                useElementFontEffects ? 1 : 0, &width);
        if (status < 0 && initialFailure == _owner.CallbackFailureVersion)
            throw new RmlException("RmlUi could not draw the text run.");
        bool generated = status > 0 && initialFailure == _owner.CallbackFailureVersion;
        advance = generated ? width : 0;
        return generated;
    }
}
