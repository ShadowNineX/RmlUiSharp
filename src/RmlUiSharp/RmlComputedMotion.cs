using System.Numerics;

namespace RmlUiSharp;

/// <summary>Snapshot of a tween attached to a native animation or transition.</summary>
/// <param name="Name">RmlUi's canonical tween name.</param>
/// <param name="BuiltInTween">The equivalent built-in tween, or null when the native tween cannot be copied as a built-in value.</param>
public readonly record struct RmlComputedTween(string Name, RmlTween? BuiltInTween);

/// <summary>Owned parameters of one authored or computed RCSS keyframe animation.</summary>
/// <param name="Name">Name of the keyframe sequence.</param>
/// <param name="DurationSeconds">Length of a single iteration in seconds.</param>
/// <param name="DelaySeconds">Starting delay in seconds. A negative value starts the animation partway through.</param>
/// <param name="Tween">Easing applied to the animation.</param>
/// <param name="Iterations">Number of iterations, or -1 for infinite repetition.</param>
/// <param name="Alternate">Whether consecutive iterations alternate direction.</param>
/// <param name="Paused">Whether the declaration pauses the animation.</param>
public readonly record struct RmlComputedAnimation(string Name, float DurationSeconds, float DelaySeconds, RmlComputedTween Tween,
    int Iterations, bool Alternate, bool Paused);

/// <summary>Which properties a native transition applies to.</summary>
public enum RmlComputedTransitionMode
{
    /// <summary>No properties transition.</summary>
    None,
    /// <summary>All transitionable properties share the entry's settings.</summary>
    All,
    /// <summary>Each entry applies to its identified property.</summary>
    ListedProperties
}

/// <summary>Parameters of one native RCSS transition.</summary>
/// <param name="PropertyId">The target property, or <see cref="RmlPropertyId.Invalid"/> when the same transition applies to all properties.</param>
/// <param name="DurationSeconds">Transition length in seconds.</param>
/// <param name="DelaySeconds">Starting delay in seconds.</param>
/// <param name="Tween">Easing applied to the transition.</param>
/// <param name="ReverseAdjustmentFactor">RmlUi's adjustment factor for a transition that reverses direction.</param>
public readonly record struct RmlComputedTransition(RmlPropertyId PropertyId, float DurationSeconds, float DelaySeconds,
    RmlComputedTween Tween, float ReverseAdjustmentFactor);

/// <summary>Owned snapshot of a native transition list from an authored or computed property.</summary>
public sealed class RmlComputedTransitionList
{
    internal RmlComputedTransitionList(RmlComputedTransitionMode mode, IReadOnlyList<RmlComputedTransition> entries) =>
        (Mode, Entries) = (mode, entries);

    /// <summary>Which properties the transition entries apply to.</summary>
    public RmlComputedTransitionMode Mode { get; }
    /// <summary>Entries in native order, after shorthand properties expand into individual entries.</summary>
    public IReadOnlyList<RmlComputedTransition> Entries { get; }

    /// <summary>Compares the mode and ordered entries with those of another transition snapshot.</summary>
    /// <param name="other">The transition snapshot to compare.</param>
    /// <returns>Whether both snapshots contain the same mode and entry values in the same order.</returns>
    /// <remarks>Callback tweens are compared by their reported names because snapshots do not retain callbacks.</remarks>
    public bool ContentEquals(RmlComputedTransitionList? other) =>
        other is not null && Mode == other.Mode && Entries.SequenceEqual(other.Entries);
}

/// <summary>Kind of an operand in a native transform list.</summary>
public enum RmlTransformPrimitiveKind
{
    /// <summary>Two-dimensional affine matrix in RCSS operand order.</summary>
    Matrix2D,
    /// <summary>Three-dimensional matrix in native operand order.</summary>
    Matrix3D,
    /// <summary>Translation on the X axis.</summary>
    TranslateX,
    /// <summary>Translation on the Y axis.</summary>
    TranslateY,
    /// <summary>Translation on the Z axis.</summary>
    TranslateZ,
    /// <summary>Translations on the X and Y axes.</summary>
    Translate2D,
    /// <summary>Translations on the X, Y and Z axes.</summary>
    Translate3D,
    /// <summary>Scale along the X axis.</summary>
    ScaleX,
    /// <summary>Scale along the Y axis.</summary>
    ScaleY,
    /// <summary>Scale along the Z axis.</summary>
    ScaleZ,
    /// <summary>Scale along the X and Y axes.</summary>
    Scale2D,
    /// <summary>Scale along the X, Y and Z axes.</summary>
    Scale3D,
    /// <summary>Rotation about the X axis.</summary>
    RotateX,
    /// <summary>Rotation about the Y axis.</summary>
    RotateY,
    /// <summary>Rotation about the Z axis.</summary>
    RotateZ,
    /// <summary>Rotation in the X-Y plane.</summary>
    Rotate2D,
    /// <summary>Rotation about an arbitrary axis, followed by its angle.</summary>
    Rotate3D,
    /// <summary>Skew along the X axis.</summary>
    SkewX,
    /// <summary>Skew along the Y axis.</summary>
    SkewY,
    /// <summary>Skew along the X and Y axes.</summary>
    Skew2D,
    /// <summary>Perspective depth.</summary>
    Perspective,
    /// <summary>The matrix components used when RmlUi interpolates incompatible transforms.</summary>
    DecomposedMatrix4
}

/// <summary>Components of a decomposed 4×4 matrix used by RmlUi interpolation.</summary>
/// <param name="Perspective">Native perspective terms.</param>
/// <param name="Rotation">Native rotation quaternion.</param>
/// <param name="Translation">Translation components.</param>
/// <param name="Scale">Scale factors.</param>
/// <param name="Skew">Skew components.</param>
public readonly record struct RmlDecomposedTransform(Vector4 Perspective, Quaternion Rotation, Vector3 Translation, Vector3 Scale, Vector3 Skew);

/// <summary>Owned snapshot of one primitive from a parsed or computed transform.</summary>
public sealed class RmlComputedTransformPrimitive
{
    internal RmlComputedTransformPrimitive(RmlTransformPrimitiveKind kind, IReadOnlyList<RmlNumericValue> operands,
        RmlDecomposedTransform? decomposed = null) => (Kind, Operands, Decomposed) = (kind, operands, decomposed);

    /// <summary>The operation represented by this primitive.</summary>
    public RmlTransformPrimitiveKind Kind { get; }
    /// <summary>Arguments in native order. Absolute angles use radians. The list is empty for a decomposed matrix.</summary>
    public IReadOnlyList<RmlNumericValue> Operands { get; }
    /// <summary>The decomposed components when the kind is <see cref="RmlTransformPrimitiveKind.DecomposedMatrix4"/>.</summary>
    public RmlDecomposedTransform? Decomposed { get; }
}
