using System.Numerics;
using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Builds a reusable transform property from an ordered list of native transform primitives.</summary>
/// <remarks>Each build captures the current list. Use the resulting property with
/// <see cref="RmlElement.SetStyle(RmlParsedProperty)"/> or as an animation endpoint in the same session.</remarks>
public sealed class RmlTransformBuilder
{
    private readonly List<Native.TransformPrimitiveData> _primitives = [];

    /// <summary>Gets the number of primitives in the builder.</summary>
    public int Count => _primitives.Count;

    /// <summary>Creates a builder containing a copy of the snapshot's local transform.</summary>
    /// <param name="style">The computed style to copy from.</param>
    /// <exception cref="NotSupportedException">The transform contains an animation-only decomposed matrix.</exception>
    public static RmlTransformBuilder FromComputedStyle(RmlComputedStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        var builder = new RmlTransformBuilder();
        foreach (var primitive in style.Transform)
            builder.Add(primitive);
        return builder;
    }

    /// <summary>Appends a primitive from typed operands and returns this builder.</summary>
    /// <param name="kind">An authored transform primitive kind.</param>
    /// <param name="operands">Operands in the corresponding RCSS function order, with explicit units.</param>
    /// <exception cref="ArgumentOutOfRangeException">The kind is unknown or an operand cannot be represented.</exception>
    /// <exception cref="NotSupportedException">The kind is an animation-only decomposed matrix.</exception>
    /// <remarks>For example, use a length or percent for X and Y translation, a length for Z translation,
    /// degrees or radians for angles, and unitless numbers for scales and matrix entries.</remarks>
    public RmlTransformBuilder Add(RmlTransformPrimitiveKind kind, params ReadOnlySpan<RmlNumericValue> operands)
    {
        _primitives.Add(PreparePrimitive(kind, operands));
        return this;
    }

    /// <summary>Appends a managed matrix as a native <c>matrix3d</c> primitive and returns this builder.</summary>
    /// <param name="matrix">A matrix in the same row-vector layout used by <see cref="RmlMatrix"/> and managed renderers.</param>
    /// <exception cref="ArgumentOutOfRangeException">The matrix contains a nonfinite coefficient.</exception>
    public RmlTransformBuilder AddMatrix(Matrix4x4 matrix)
    {
        Span<float> components = stackalloc float[16];
        RmlMatrix.CopyToColumnMajor(matrix, components);
        Span<RmlNumericValue> operands = stackalloc RmlNumericValue[components.Length];
        for (int i = 0; i < operands.Length; i++)
        {
            if (!float.IsFinite(components[i]))
                throw new ArgumentOutOfRangeException(nameof(matrix), "Matrix coefficients must be finite.");
            operands[i] = new(components[i], RmlUnit.Number);
        }
        return Add(RmlTransformPrimitiveKind.Matrix3D, operands);
    }

    /// <summary>Inserts a typed primitive at the specified index and returns this builder.</summary>
    /// <param name="index">Zero-based index. Use <see cref="Count"/> to append.</param>
    /// <param name="kind">An authored transform primitive kind.</param>
    /// <param name="operands">Operands in the corresponding RCSS function order, with explicit units.</param>
    public RmlTransformBuilder Insert(int index, RmlTransformPrimitiveKind kind, params ReadOnlySpan<RmlNumericValue> operands)
    {
        _primitives.Insert(index, PreparePrimitive(kind, operands));
        return this;
    }

    /// <summary>Replaces an existing primitive at the specified index and returns this builder.</summary>
    /// <param name="index">Zero-based index of the primitive to replace.</param>
    /// <param name="kind">An authored transform primitive kind.</param>
    /// <param name="operands">Operands in the corresponding RCSS function order, with explicit units.</param>
    public RmlTransformBuilder ReplaceAt(int index, RmlTransformPrimitiveKind kind, params ReadOnlySpan<RmlNumericValue> operands)
    {
        _primitives[index] = PreparePrimitive(kind, operands);
        return this;
    }

    /// <summary>Removes the primitive at the specified zero-based index and returns this builder.</summary>
    public RmlTransformBuilder RemoveAt(int index)
    {
        _primitives.RemoveAt(index);
        return this;
    }

    private static Native.TransformPrimitiveData PreparePrimitive(RmlTransformPrimitiveKind kind, ReadOnlySpan<RmlNumericValue> operands)
    {
        if (kind == RmlTransformPrimitiveKind.DecomposedMatrix4)
            throw new NotSupportedException("Decomposed transform matrices are animation snapshots.");
        if ((uint)kind > (uint)RmlTransformPrimitiveKind.Perspective)
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (operands.Length > Native.MaximumTransformOperands)
            throw new ArgumentOutOfRangeException(nameof(operands));

        var primitive = new Native.TransformPrimitiveData { Kind = kind, Count = operands.Length };
        for (int i = 0; i < operands.Length; i++)
        {
            operands[i].Validate();
            primitive.Operands[i] = operands[i];
        }
        return primitive;
    }

    /// <summary>Appends a computed primitive snapshot and returns this builder.</summary>
    /// <param name="primitive">An authored primitive observed in a computed style.</param>
    /// <exception cref="NotSupportedException">The snapshot is an animation-only decomposed matrix.</exception>
    public RmlTransformBuilder Add(RmlComputedTransformPrimitive primitive)
    {
        ArgumentNullException.ThrowIfNull(primitive);
        Span<RmlNumericValue> operands = stackalloc RmlNumericValue[primitive.Operands.Count];
        for (int i = 0; i < operands.Length; i++) operands[i] = primitive.Operands[i];
        return Add(primitive.Kind, operands);
    }

    /// <summary>Clears the builder and returns it for reuse.</summary>
    public RmlTransformBuilder Clear()
    {
        _primitives.Clear();
        return this;
    }

    /// <summary>Creates a native transform property for the supplied session.</summary>
    /// <param name="ui">The RmlUi session that will own the property.</param>
    /// <returns>A reusable property that the caller disposes on the UI thread.</returns>
    /// <exception cref="RmlException">A primitive has incompatible operands, or an authored perspective depth is zero or too small in pixels.</exception>
    public RmlParsedProperty Build(RmlUi ui)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ui.Guard();
        using var transfer = new StyleTransfer();
        var primitives = CollectionsMarshal.AsSpan(_primitives);
        var handle = Native.CreateTransformProperty(primitives, (nuint)primitives.Length, transfer.Destination);
        try
        {
            ui.Check(handle);
            return new(ui, handle, RmlPropertyId.Transform, transfer.Properties.Single());
        }
        catch
        {
            if (handle > 0) Native.ReleaseProperty(handle);
            throw;
        }
    }
}
