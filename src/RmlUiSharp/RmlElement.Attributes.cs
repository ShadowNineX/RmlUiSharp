using System.Runtime.InteropServices;
using RmlUiSharp.Interop;
using Attributes = System.Collections.Generic.IReadOnlyDictionary<string, object?>;

namespace RmlUiSharp;

// The native bridge borrows the GCHandle only for the synchronous transfer.
internal sealed class AttributeTransfer(object? value = null)
{
    internal object? Value { get; set; } = value;
    internal Attributes? Values { get; set; }
}

public sealed partial class RmlElement
{
    /// <summary>Reads an attribute using RmlUi's native conversion to the requested type.</summary>
    /// <typeparam name="T">A supported scalar, enum, string, vector, color, <see cref="RmlColorStopList"/> or <see cref="RmlBoxShadowList"/>.</typeparam>
    /// <param name="name">Name of the attribute.</param>
    /// <param name="defaultValue">The fallback for a missing attribute or a rejected conversion.</param>
    /// <returns>The converted attribute value or the supplied fallback.</returns>
    /// <remarks>Numeric conversions keep RmlUi's text prefixes and truncate finite fractions for integer reads.
    /// Out-of-range numbers and nonfinite numeric or vector components use the fallback.
    /// Enum reads use the native signed 64-bit conversion and check the enum's underlying range.</remarks>
    public T GetAttribute<T>(string name, T defaultValue) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(defaultValue);
        if (defaultValue.GetType() != typeof(T))
            throw new NotSupportedException("Specify the concrete attribute type.");
        if (typeof(T).IsEnum)
            return RmlVariant.TryConvert<T>(TransferAttribute(name, null, write: false), out var converted) ? converted : defaultValue;
        return (T)TransferAttribute(name, defaultValue, write: false)!;
    }

    /// <summary>Sets a scalar, enum, vector or color attribute without converting it to text.</summary>
    /// <typeparam name="T">A supported RmlUi value type.</typeparam>
    /// <param name="name">Name of the attribute.</param>
    /// <param name="value">Value to store in the native variant.</param>
    /// <returns>This element.</returns>
    /// <exception cref="OverflowException">An enum value exceeds the native signed 64-bit range.</exception>
    public RmlElement SetAttribute<T>(string name, T value) where T : struct
    {
        TransferAttribute(name, value is Enum enumeration ? Convert.ToInt64(enumeration) : value, write: true);
        return this;
    }

    private object? TransferAttribute(string name, object? value, bool write)
    {
        var transfer = new AttributeTransfer(value);
        using var handle = new GCHandle<AttributeTransfer>(transfer);
        Ui.Check(Native.TypedAttribute(Id, RmlUi.Utf8Name(name), (nuint)GCHandle<AttributeTransfer>.ToIntPtr(handle), write));
        return transfer.Value;
    }

    /// <summary>Gets a read-only snapshot of all attributes. Unsupported engine objects and empty variants appear as null.</summary>
    public Attributes GetAttributes()
    {
        var transfer = new AttributeTransfer();
        using var handle = new GCHandle<AttributeTransfer>(transfer);
        Ui.Check(Native.GetAttributes(Id, (nuint)GCHandle<AttributeTransfer>.ToIntPtr(handle)));
        return transfer.Values!;
    }

    /// <summary>Applies a group of named attributes together, preserving other attributes.</summary>
    /// <param name="attributes">Scalars, strings, vectors, colors, decoration lists or null for a native empty variant.</param>
    /// <returns>This element.</returns>
    public RmlElement SetAttributes(Attributes attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        using var source = new GCHandle<AttributeTransfer>(new() { Values = attributes });
        return Changed(Native.SetAttributes(Id, (nuint)GCHandle<AttributeTransfer>.ToIntPtr(source)));
    }
}
